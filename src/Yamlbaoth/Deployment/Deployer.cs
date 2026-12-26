using Yamlbaoth.DataTree;
using Yamlbaoth.Database;
using Yamlbaoth.YbindModel;

namespace Yamlbaoth.Deployment;

/// <summary>
/// Deploys the data tree to the database. The only strategy for now is
/// "InMemoryMerge": rows of the data tree missing from the database are
/// inserted, rows present in both are updated when they differ, and rows of
/// the database missing from the data tree are deleted.
/// </summary>
public static class Deployer {
    /// <summary>
    /// Deploys the data tree of the given <paramref name="ybind"/> to its
    /// database.
    /// </summary>
    /// <param name="ybind">The resolved ybind to deploy.</param>
    /// <param name="isDryRun">
    /// When true, computes and reports the changes without touching the
    /// database.
    /// </param>
    public static DeployResult Deploy(
        Ybind ybind,
        bool isDryRun = false) {
        using var db = SqliteConnectionFactory.Instance.Connect(
            ybind.Database.ConnectionString);
        var reports = new List<TableDeployReport>();
        if (!isDryRun) {
            db.BeginTransaction();
        }
        try {
            foreach (var layer in TopologicalOrder(ybind.Layers)) {
                var layerPath = layer.IsDirectory
                    ? Path.Combine(
                        ybind.DataTreeDirectoryPath,
                        layer.Name!)
                    : ybind.DataTreeDirectoryPath;
                foreach (var table in layer.Tables) {
                    var dataTreePath = Path.Combine(
                        layerPath,
                        table.Name! + DataTreeReader.FileExtension);
                    reports.Add(
                        DeployTable(db, table, dataTreePath, isDryRun));
                }
            }
            if (!isDryRun) {
                db.CommitTransaction();
            }
        } catch {
            db.RollbackTransaction();
            throw;
        }
        return new DeployResult(reports);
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

    private static TableDeployReport DeployTable(
        SqliteDatabase db,
        YbindTable table,
        string dataTreePath,
        bool isDryRun) {
        if (!db.TableExists(table.Table)) {
            throw new YamlbaothException(
                $"table '{table.Table}' was not found in the database");
        }
        var fields = table.Fields.Where(f => !f.DoIgnore).ToList();
        var ybdsRows = DataTreeReader.ReadDatasetFile(dataTreePath, table);
        AddAutoColumns(ybdsRows, table, fields);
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

        var ybdsMap = ybdsRows.ToDictionary(
            row => PkKey.FromDataTreeRow(row, table),
            row => row);
        var dbMap = dbRows.ToDictionary(
            row => PkKey.FromDatabaseRow(row, table),
            row => row);

        // do-insert / do-update / do-delete are silent skips: when a flag is
        // false the affected rows are simply left alone.
        var toInsert = new List<DataTreeRow>();
        var toUpdate = new List<(DataTreeRow Ybds, IReadOnlyDictionary<string, object?> Db)>();
        foreach (var entry in ybdsMap) {
            if (!dbMap.TryGetValue(entry.Key, out var dbRow)) {
                if (table.DoInsert) {
                    toInsert.Add(entry.Value);
                }
                continue;
            }
            if (table.DoUpdate && RowDiffers(entry.Value, dbRow, fields)) {
                toUpdate.Add((entry.Value, dbRow));
            }
        }

        var toDelete = new List<PkKey>();
        foreach (var entry in dbMap) {
            if (!ybdsMap.ContainsKey(entry.Key) && table.DoDelete) {
                toDelete.Add(entry.Key);
            }
        }

        if (!isDryRun) {
            if (toInsert.Count > 0) {
                db.BulkInsert(
                    table.Table,
                    fields.Select(f => f.Column).ToList(),
                    toInsert
                        .Select(row => fields
                            .Select(f => row[f.Name])
                            .ToList())
                        .ToList());
            }
            foreach (var (ybdsRow, dbRow) in toUpdate) {
                var changed = fields
                    .Where(f => f.IsPrimary != true)
                    .Where(f => !RowValueComparer.ValuesEqual(
                        ybdsRow[f.Name],
                        dbRow[f.Column]))
                    .Select(f => new ColumnValue(f.Column, ybdsRow[f.Name]))
                    .ToList();
                if (changed.Count > 0) {
                    db.UpdateRow(
                        table.Table,
                        changed,
                        table.PrimaryKeyFields
                            .Select(f => new ColumnValue(f.Column, ybdsRow[f.Name]))
                            .ToList());
                }
            }
            if (toDelete.Count > 0) {
                db.BulkDelete(
                    table.Table,
                    table.PrimaryKeyFields.Select(f => f.Column).ToList(),
                    toDelete
                        .Select(key => key.ToColumnValues(table)
                            .Select(cv => cv.Value)
                            .ToList())
                        .ToList());
            }
        }

        return new TableDeployReport(
            table.Name,
            toInsert.Count,
            toUpdate.Count,
            toDelete.Count);
    }

    private static bool RowDiffers(
        DataTreeRow ybdsRow,
        IReadOnlyDictionary<string, object?> dbRow,
        IReadOnlyList<YbindField> fields) {
        foreach (var field in fields) {
            if (!RowValueComparer.ValuesEqual(
                ybdsRow[field.Name],
                dbRow[field.Column])) {
                return true;
            }
        }
        return false;
    }

    private static void AddAutoColumns(
        IReadOnlyList<DataTreeRow> rows,
        YbindTable table,
        List<YbindField> fields) {
        if (!table.DoAutoColumns) {
            return;
        }
        var declared = new HashSet<string>(
            fields.SelectMany(f => new[] { f.Name, f.Column }),
            StringComparer.Ordinal);
        var autoColumns = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows) {
            foreach (var key in row.Values.Keys) {
                if (!declared.Contains(key)) {
                    autoColumns.Add(key);
                }
            }
        }
        foreach (var column in autoColumns.OrderBy(c => c, StringComparer.Ordinal)) {
            fields.Add(new YbindField {
                Name = column,
                Column = column,
            });
        }
    }
}
