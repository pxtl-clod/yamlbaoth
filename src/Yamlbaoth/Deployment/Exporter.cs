using Yamlbaoth.DataTree;
using Yamlbaoth.Database;
using Yamlbaoth.YbindModel;

namespace Yamlbaoth.Deployment;

/// <summary>
/// Exports the database's tables to the data tree: each table's rows are
/// written to its data-tree file, sorted by the table's primary key.
/// </summary>
public static class Exporter {
    /// <summary>
    /// Exports the tables of the given <paramref name="ybind"/>'s database to
    /// the data tree.
    /// </summary>
    /// <param name="ybind">The resolved ybind to export.</param>
    public static void Export(
        Ybind ybind) {
        using var db = SqliteConnectionFactory.Instance.Connect(
            ybind.Database.ConnectionString);
        foreach (var layer in TopologicalOrder(ybind.Layers)) {
            var layerPath = layer.IsDirectory
                ? Path.Combine(
                    ybind.DataTreeDirectoryPath,
                    layer.Name!)
                : ybind.DataTreeDirectoryPath;
            foreach (var table in layer.Tables) {
                ExportTable(db, layerPath, table);
            }
        }
    }

    private static void ExportTable(
        SqliteDatabase db,
        string dataRoot,
        YbindTable table) {
        var parentRows = ReadRows(db, table);
        var children = new List<IReadOnlyList<ChildRows>>();
        foreach (var child in table.Children) {
            children.Add(ExportChildRows(db, table, child, parentRows));
        }
        var rows = new List<TableRow>();
        for (var i = 0; i < parentRows.Count; i++) {
            var perChild = children
                .Select(list => list[i])
                .ToList();
            var values = parentRows[i].ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value);
            rows.Add(new TableRow(values, perChild));
        }
        Directory.CreateDirectory(dataRoot);
        DataTreeWriter.WriteDatasetFile(
            Path.Combine(dataRoot, table.Name! + DataTreeReader.FileExtension),
            table,
            rows);
    }

    private static IReadOnlyList<ChildRows> ExportChildRows(
        SqliteDatabase db,
        YbindTable table,
        YbindChild child,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> parentRows) {
        var childTable = child.TableDeclaration!;
        var childRows = ReadRows(db, childTable);
        var childFieldByColumn = childTable.Fields
            .Where(f => !f.DoIgnore)
            .ToDictionary(f => f.Column);
        var parentFieldByColumn = table.Fields
            .Where(f => !f.DoIgnore)
            .ToDictionary(f => f.Column);

        var groups = new Dictionary<PkKey,
            List<IReadOnlyDictionary<string, object?>>>();
        var groupOrder = new List<PkKey>();
        foreach (var row in childRows) {
            var key = new PkKey(child.To.Select(
                c => row[childFieldByColumn[c].Name!]));
            if (groups.TryGetValue(key, out var group)) {
                group.Add(row);
            } else {
                groups[key] = group =
                    new List<IReadOnlyDictionary<string, object?>> { row };
                groupOrder.Add(key);
            }
        }

        var parentKeys = parentRows
            .Select(row => new PkKey(
                child.From.Select(
                    c => row[parentFieldByColumn[c].Name!])))
            .ToList();
        var parentCounts = new Dictionary<PkKey, int>();
        foreach (var key in parentKeys) {
            int count;
            if (!parentCounts.TryGetValue(key, out count)) {
                count = 0;
            }
            parentCounts[key] = count + 1;
        }
        foreach (var key in groupOrder) {
            int count;
            if (!parentCounts.TryGetValue(key, out count)) {
                count = 0;
            }
            if (count == 0) {
                throw new YamlbaothException(
                    $"database contains rows of child table '{childTable.Table}' "
                    + "with no matching row of parent table "
                    + $"'{table.Table}' on the relation columns "
                    + $"({string.Join(", ", child.To)})");
            }
            if (count > 1) {
                throw new YamlbaothException(
                    $"rows of child table '{childTable.Table}' match more than one "
                    + $"row of parent table '{table.Table}' on the relation columns "
                    + $"({string.Join(", ", child.From)}); the relation must match "
                    + "at most one parent row");
            }
        }

        var result = new List<ChildRows>();
        foreach (var key in parentKeys) {
            List<IReadOnlyDictionary<string, object?>> group;
            if (!groups.TryGetValue(key, out group)) {
                group = new List<IReadOnlyDictionary<string, object?>>();
            }
            result.Add(new ChildRows {
                Child = child,
                Rows = group
                    .Select(row => new DataTreeRow(row))
                    .ToList(),
            });
        }
        return result;
    }

    private static List<Dictionary<string, object?>> ReadRows(
        SqliteDatabase db,
        YbindTable table) {
        if (!db.TableExists(table.Table)) {
            throw new YamlbaothException(
                $"table '{table.Table}' was not found in the database");
        }
        var fields = table.Fields.Where(f => !f.DoIgnore).ToList();
        var dbColumns = new HashSet<string>(
            db.GetColumns(table.Table),
            StringComparer.Ordinal);
        foreach (var field in fields) {
            if (!dbColumns.Contains(field.Column)) {
                throw new YamlbaothException(
                    $"column '{field.Column}' of table '{table.Table}' "
                    + "was not found in the database");
            }
        }
        var dbRows = db.ReadTable(
            table.Table,
            fields.Select(f => f.Column).ToList(),
            table.PrimaryKeyFields.Select(f => f.Column).ToList());
        return dbRows
            .Select(dbRow => fields.ToDictionary(
                f => f.Name!, f => dbRow[f.Column!]))
            .ToList();
    }

    /// <summary>
    /// Returns the layers in topological order based on their depends-on
    /// dependencies.
    /// </summary>
    private static IEnumerable<YbindLayer> TopologicalOrder(
        IList<YbindLayer> layers) {
        var byName = layers
            .ToDictionary(l => l.Name!, StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<YbindLayer>(layers.Count);
        foreach (var layer in layers) {
            Visit(layer.Name!, byName, visited, result);
        }
        return result;

        static void Visit(
            string name,
            Dictionary<string, YbindLayer> byName,
            HashSet<string> visited,
            List<YbindLayer> result) {
            if (!visited.Add(name)) {
                return;
            }
            var layer = byName[name];
            foreach (var dep in layer.DependsOn) {
                Visit(dep, byName, visited, result);
            }
            result.Add(layer);
        }
    }
}
