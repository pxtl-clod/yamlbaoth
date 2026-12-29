using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using YamlDotNet.System.Text.Json;

namespace Yamlbaoth.YbindModel;

/// <summary>
/// Parses ybind files into <see cref="Ybind"/> objects.
/// </summary>
/// <remarks>
/// This uses the <see cref="Deserializer"/> API to deserialize the
/// <see cref="Ybind"/> model directly, with the
/// <see cref="HyphenatedNamingConvention"/> mapping kebab-case YAML keys to
/// the model's PascalCase properties. The parser is strict about unknown
/// members, infers primary keys where none are declared, and validates the
/// parsed model.
/// </remarks>
public static partial class YbindParser {
    /// <summary>
    /// Parses the ybind file at <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The path to the ybind file.</param>
    /// <returns>The parsed <see cref="Ybind"/> object.</returns>
    public static Ybind ParseFile(string path) {
        var text = File.ReadAllText(path);
        return ParseText(text);
    }

    /// <summary>
    /// Parses the ybind file content from <paramref name="yaml"/>.
    /// </summary>
    /// <param name="yaml">The ybind file content.</param>
    /// <returns>The parsed <see cref="Ybind"/> object.</returns>
    public static Ybind ParseText(string yaml) {
        try {
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(HyphenatedNamingConvention.Instance)
                .WithTypeConverter(new ForeignKeyConverter())
                .AddSystemTextJson()
                .Build();

            var ybind = deserializer.Deserialize<Ybind>(new StringReader(yaml));
            if (ybind is null) {
                throw new YamlbaothException("empty ybind file");
            }
            var resolved = InferPrimaryKeys(ybind);
            Validate(resolved);
            return resolved;
        } catch (YamlException ex) {
            throw WrapYamlException(ex);
        }
    }

    private static Exception WrapYamlException(YamlException ex) {
        // YamlDotNet reports unknown members as:
        //   "Property 'X' not found on type 'Y'"
        if (ex.Message.StartsWith("Property '", StringComparison.Ordinal)) {
            var rest = ex.Message.Substring("Property '".Length);
            var end = rest.IndexOf('\'');
            if (end > 0) {
                var name = rest.Substring(0, end);
                return new YamlbaothException($"unknown member '{name}'");
            }
        }
        return new YamlbaothException(
            $"unable to parse ybind file: {InnermostMessage(ex)}", ex);
    }

    private static string InnermostMessage(Exception ex) {
        var current = ex;
        while (current.InnerException is not null) {
            current = current.InnerException;
        }
        return current.Message;
    }

    /// <summary>
    /// Infers primary keys for tables that don't declare one explicitly.
    /// </summary>
    /// <remarks>
    /// A coarse approximation of Entity Framework's key-discovery convention:
    /// prefer a column named "id" (case-insensitive), then the first column
    /// ending in "id" (case-insensitive), then the first column in declared
    /// order.
    /// </remarks>
    private static Ybind InferPrimaryKeys(Ybind ybind) {
        var layers = ybind.Layers
            .Select(layer => layer with {
                Tables = layer.Tables
                    .Select(InferTablePrimaryKey)
                    .ToList(),
            })
            .ToList();
        return ybind with { Layers = layers };
    }

    private static YbindTable InferTablePrimaryKey(YbindTable table) {
        if (table.Fields.Any(f => f.IsPrimary == true)) {
            return table;
        }
        var inferred = InferPrimaryKeyField(table.Fields);
        if (inferred is null) {
            return table;
        }
        var fields = table.Fields
            .Select(f => f.Name == inferred.Name
                ? f with { IsPrimary = true }
                : f)
            .ToList();
        return table with { Fields = fields };
    }

    private static YbindField? InferPrimaryKeyField(
        IList<YbindField> fields) {
        if (fields.Count == 0) {
            return null;
        }
        // Prefer a column named "id" (case-insensitive).
        var exact = fields.FirstOrDefault(f =>
            string.Equals(f.Column, "id", StringComparison.OrdinalIgnoreCase));
        if (exact is not null) {
            return exact;
        }
        // Then the first column ending in "id" (case-insensitive).
        var suffix = fields.FirstOrDefault(f =>
            f.Column.Length >= 2
            && string.Equals(
                f.Column.Substring(f.Column.Length - 2),
                "id",
                StringComparison.OrdinalIgnoreCase));
        if (suffix is not null) {
            return suffix;
        }
        // Then the first column in declared order.
        return fields[0];
    }

    private static void Validate(Ybind ybind) {
        if (ybind.YamlbaothVersion is null) {
            throw new YamlbaothException("missing 'yamlbaoth-version'");
        }
        if (!System.Version.TryParse(ybind.YamlbaothVersion, out _)) {
            throw new YamlbaothException(
                $"invalid yamlbaoth version '{ybind.YamlbaothVersion}'");
        }
        if (ybind.Database is null) {
            throw new YamlbaothException("missing 'database' section");
        }
        if (ybind.Database.Provider is null) {
            throw new YamlbaothException("missing 'provider'");
        }
        if (ybind.Database.Strategy is null) {
            throw new YamlbaothException("missing 'strategy'");
        } else if (ybind.Database.Strategy != "InMemoryMerge") {
            throw new YamlbaothException(
                $"unknown strategy '{ybind.Database.Strategy}'");
        }
        if (ybind.Database.ConnectionString is null) {
            throw new YamlbaothException("missing 'connection-string'");
        }
        if (ybind.Layers.Count == 0) {
            throw new YamlbaothException(
                "the ybind file must declare at least one layer");
        }
        // Layer names must be unique.
        if (!ybind.Layers.Select(l => l.Name).IsUnique(
                StringComparer.Ordinal)) {
            throw new YamlbaothException(
                "a layer name is declared more than once");
        }
        // When there is more than one layer, is-directory must be true for
        // every layer.
        if (ybind.Layers.Count > 1) {
            foreach (var layer in ybind.Layers) {
                if (!layer.IsDirectory) {
                    throw new YamlbaothException(
                        $"layer '{layer.Name}' must declare "
                        + "is-directory when the ybind declares multiple "
                        + "layers");
                }
            }
        }
        // Validate depends-on references: each must name an existing layer.
        var layerNames = new HashSet<string>(
            ybind.Layers.Select(l => l.Name!),
            StringComparer.Ordinal);
        foreach (var layer in ybind.Layers) {
            foreach (var dep in layer.DependsOn) {
                if (!layerNames.Contains(dep)) {
                    throw new YamlbaothException(
                        $"layer '{layer.Name}' depends on unknown layer "
                        + $"'{dep}'");
                }
            }
        }
        ValidateLayerDependencies(ybind.Layers);
        foreach (var layer in ybind.Layers) {
            if (layer.Name is null) {
                throw new YamlbaothException("missing 'name' in a layer");
            }
            if (!layer.Tables.Select(t => t.Name).IsUnique(
                    StringComparer.Ordinal)) {
                throw new YamlbaothException(
                    "a table name is declared more than once");
            }
        }
        var tablesByName = new Dictionary<string, YbindTable>(
            StringComparer.Ordinal);
        foreach (var layer in ybind.Layers) {
            foreach (var table in layer.Tables) {
                if (table.Name is null) {
                    continue;
                }
                if (tablesByName.ContainsKey(table.Name)) {
                    throw new YamlbaothException(
                        $"table name '{table.Name}' is declared " +
                        "more than once; a foreign-key target must " +
                        "be unambiguous");
                }
                tablesByName[table.Name] = table;
            }
        }
        foreach (var layer in ybind.Layers) {
            foreach (var table in layer.Tables) {
                if (table.Table is null) {
                    throw new YamlbaothException(
                        "missing 'table' in a table");
                }
                if (table.Table.IndexOf('.') < 0) {
                    throw new YamlbaothException(
                        $"table '{table.Table}' must be in " +
                        "'schema.tablename' form");
                }
                if (table.Name is null) {
                    throw new YamlbaothException(
                        "missing 'name' in a table");
                }
                if (!table.Fields
                    .Where(f => f.Column is not null)
                    .Select(f => f.Column)
                    .IsUnique(StringComparer.Ordinal)) {
                    throw new YamlbaothException(
                        $"table '{table.Name}' declares a column " +
                        "more than once");
                }
                if (!table.Fields
                    .Select(f => f.Name).IsUnique(
                        StringComparer.Ordinal)) {
                    throw new YamlbaothException(
                        $"table '{table.Name}' declares a field name " +
                        "more than once");
                }
                foreach (var field in table.Fields) {
                    if (field.Name is null) {
                        throw new YamlbaothException(
                            "missing 'name' in a field");
                    }
                    var isObjectFk = field.ForeignKey is not null
                        && field.ForeignKey.Relation is not null;
                    if (isObjectFk && field.Column is not null) {
                        throw new YamlbaothException(
                            $"field '{field.Name}' cannot have both a " +
                            "'foreign-key' object and a 'column'");
                    }
                    if (field.Column is null && !isObjectFk) {
                        throw new YamlbaothException(
                            "missing 'column' in a field");
                    }
                    if (field.IsPrimary == true && field.DoIgnore) {
                        throw new YamlbaothException(
                            $"field '{field.Name}' cannot be both " +
                            "is-primary and do-ignore");
                    }
                    ValidateFieldForeignKey(field, tablesByName);
                }
                if (table.PrimaryKeyFields.Count == 0) {
                    throw new YamlbaothException(
                        $"table '{table.Name}' has no primary key");
                }
                ValidateChildDeclarations(table, layer.Tables);
            }
        }
    }

    /// <summary>
    /// Validates a field's foreign-key declaration: the target table must
    /// exist, and (for the string form, where the field's column corresponds
    /// to the target's single primary key) the target must have exactly one
    /// primary-key column.
    /// </summary>
    private static void ValidateFieldForeignKey(
        YbindField field,
        IReadOnlyDictionary<string, YbindTable> tablesByName) {
        var fk = field.ForeignKey;
        if (fk is null) {
            return;
        }
        if (fk.TableName is null) {
            throw new YamlbaothException(
                $"field '{field.Name}' has a foreign-key but no " +
                "'table-name'");
        }
        if (!tablesByName.TryGetValue(fk.TableName, out var target)) {
            throw new YamlbaothException(
                $"field '{field.Name}' references unknown foreign-key " +
                $"target '{fk.TableName}'");
        }
        if (fk.Relation is null && target.PrimaryKeyFields.Count != 1) {
            throw new YamlbaothException(
                $"field '{field.Name}' has a foreign-key to " +
                $"'{fk.TableName}', which does not have a single " +
                "primary key");
        }
    }

    /// <summary>
    /// Validates that the layer dependency graph is acyclic.
    /// </summary>
    private static void ValidateLayerDependencies(
        IList<YbindLayer> layers) {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var byName = layers.ToDictionary(
            l => l.Name!,
            StringComparer.Ordinal);
        foreach (var layer in layers) {
            VisitLayer(layer.Name!, byName, visited, visiting);
        }

        static void VisitLayer(
            string name,
            Dictionary<string, YbindLayer> byName,
            HashSet<string> visited,
            HashSet<string> visiting) {
            if (visiting.Contains(name)) {
                throw new YamlbaothException(
                    $"layer dependency cycle involving '{name}'");
            }
            if (visited.Contains(name)) {
                return;
            }
            visiting.Add(name);
            foreach (var dep in byName[name].DependsOn) {
                VisitLayer(dep, byName, visited, visiting);
            }
            visiting.Remove(name);
            visited.Add(name);
        }
    }

    private static void ValidateChildDeclarations(
        YbindTable table,
        IList<YbindTable> layerTables) {
        var topLevel = new HashSet<string>(
            layerTables.Select(t => t.Table!));
        var childParents = new Dictionary<string, string>();
        foreach (var other in layerTables) {
            foreach (var child in other.Children) {
                if (topLevel.Contains(child.Table!)) {
                    throw new YamlbaothException(
                        $"table '{child.Table}' is declared both as a "
                        + $"top-level table and as a child of table "
                        + $"'{other.Table}'; a child table must not also be a "
                        + "top-level table");
                }
                if (childParents.TryGetValue(
                        child.Table!,
                        out var parent)) {
                    throw new YamlbaothException(
                        $"table '{child.Table}' is declared as a child "
                        + $"of both '{parent}' and '{other.Table}'; a child "
                        + "table may be declared only once");
                }
                childParents[child.Table!] = other.Table!;
            }
        }
    }
}

