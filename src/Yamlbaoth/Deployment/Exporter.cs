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
                if (!db.TableExists(table.Table)) {
                    throw new YamlbaothException(
                        $"table '{table.Table}' was not found in the database");
                }
                var fields = table.Fields.Where(f => !f.DoIgnore).ToList();
                var dbColumns = new HashSet<string>(
                    db.GetColumns(table.Table),
                    StringComparer.Ordinal);
                if (table.DoAutoColumns) {
                    var declaredColumns = new HashSet<string>(
                        fields.Select(f => f.Column),
                        StringComparer.Ordinal);
                    foreach (var column in dbColumns
                        .Where(c => !declaredColumns.Contains(c))
                        .OrderBy(c => c, StringComparer.Ordinal)) {
                        fields.Add(new YbindField {
                            Name = column,
                            Column = column,
                        });
                    }
                }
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
                var rows = dbRows
                    .Select(dbRow => new DataTreeRow(
                        fields.ToDictionary(
                            f => f.Name,
                            f => dbRow[f.Column])))
                    .ToList();
                Directory.CreateDirectory(layerPath);
                DataTreeWriter.WriteDatasetFile(
                    Path.Combine(
                        layerPath,
                        table.Name! + DataTreeReader.FileExtension),
                    table,
                    rows);
            }
        }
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
