using Microsoft.Data.Sqlite;

namespace Yamlbaoth.Database;

/// <summary>
/// The SQLite database provider.
/// </summary>
public sealed class SqliteDatabase : IDatabase {
    private readonly SqliteConnection _connection;
    private SqliteTransaction? _transaction;

    /// <summary>
    /// Wraps an already-opened connection (created by
    /// <see cref="SqliteConnectionFactory.Connect"/>).
    /// </summary>
    internal SqliteDatabase(SqliteConnection connection) {
        _connection = connection;
    }

    /// <summary>
    /// Whether the table (in <c>schema.tablename</c> form) exists in the
    /// database.
    /// </summary>
    public bool TableExists(string tableReference) {
        var (schema, table) = SplitTableReference(tableReference);
        using var cmd = _connection.CreateCommand();
        cmd.CommandText =
            $"SELECT name FROM {QuoteIdentifier(schema)}.\"sqlite_master\" "
            + "WHERE type = 'table' AND name = @t";
        cmd.Parameters.Add(new SqliteParameter("@t", table));
        var result = cmd.ExecuteScalar();
        return result is string name && name == table;
    }

    /// <summary>
    /// The column names of the table, in database order.
    /// </summary>
    public IReadOnlyList<string> GetColumns(string tableReference) {
        var (schema, table) = SplitTableReference(tableReference);
        using var cmd = _connection.CreateCommand();
        cmd.CommandText =
            $"PRAGMA {QuoteIdentifier(schema)}.table_info({QuoteIdentifier(table)})";
        using var reader = cmd.ExecuteReader();
        var columns = new List<string>();
        while (reader.Read()) {
            columns.Add((string)reader["name"]);
        }
        return columns;
    }

    /// <summary>
    /// Reads the given table, selecting the provided columns and ordering by
    /// the PK columns (ascending, nulls first, matching the data-tree ordering).
    /// </summary>
    public IReadOnlyList<IReadOnlyDictionary<string, object?>> ReadTable(
        string tableReference,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> orderByColumns) {
        var quotedColumns = columns.Select(QuoteIdentifier).ToList();
        var orderBy = orderByColumns
            .Select(c => $"{QuoteIdentifier(c)} ASC")
            .ToList();
        var sql = $"SELECT {string.Join(", ", quotedColumns)}"
            + $"\nFROM {QuoteTableReference(tableReference)}";
        if (orderBy.Count > 0) {
            sql += $"\nORDER BY {string.Join(", ", orderBy)}";
        }
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        var rows = new List<Dictionary<string, object?>>();
        while (reader.Read()) {
            var row = new Dictionary<string, object?>();
            for (var i = 0; i < columns.Count; i++) {
                row[columns[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>
    /// Inserts a set of rows with a single statement (bulk insert).
    /// </summary>
    public void BulkInsert(
        string tableReference,
        IReadOnlyList<string> columns,
        IReadOnlyList<IReadOnlyList<object?>> rows) {
        if (rows.Count == 0) {
            return;
        }
        var quotedColumns = columns.Select(QuoteIdentifier).ToList();
        var rowBlocks = new List<string>(rows.Count);
        var parameters = new List<SqliteParameter>();
        var paramIndex = 0;
        foreach (var row in rows) {
            var placeholders = new List<string>(columns.Count);
            for (var i = 0; i < columns.Count; i++) {
                var name = $"@p{paramIndex++}";
                placeholders.Add(name);
                parameters.Add(new SqliteParameter(name, row[i] ?? DBNull.Value));
            }
            rowBlocks.Add($"({string.Join(", ", placeholders)})");
        }
        var sql = $"INSERT INTO {QuoteTableReference(tableReference)}"
            + $" ({string.Join(", ", quotedColumns)})"
            + $"\nVALUES\n{string.Join(",\n", rowBlocks)}";
        Execute(sql, parameters);
    }

    /// <summary>
    /// Updates the named columns of the row identified by the primary key.
    /// </summary>
    public void UpdateRow(
        string tableReference,
        IReadOnlyList<ColumnValue> values,
        IReadOnlyList<ColumnValue> primaryKeys) {
        if (values.Count == 0) {
            return;
        }
        var sets = values
            .Select((v, i) => $"{QuoteIdentifier(v.Column)} = @p{i}")
            .ToList();
        var where = primaryKeys
            .Select((v, i) => $"{QuoteIdentifier(v.Column)} = @k{i}")
            .ToList();
        var parameters = values
            .Select((v, i) => new SqliteParameter($"@p{i}", v.Value ?? DBNull.Value))
            .ToList();
        parameters.AddRange(primaryKeys
            .Select((v, i) => new SqliteParameter($"@k{i}", v.Value ?? DBNull.Value)));
        var sql = $"UPDATE {QuoteTableReference(tableReference)}"
            + $"\nSET {string.Join(", ", sets)}"
            + $"\nWHERE {string.Join(" AND ", where)}";
        Execute(sql, parameters);
    }

    /// <summary>
    /// Deletes a set of rows (by primary key) with a single statement (bulk
    /// delete).
    /// </summary>
    public void BulkDelete(
        string tableReference,
        IReadOnlyList<string> primaryKeys,
        IReadOnlyList<IReadOnlyList<object?>> rows) {
        if (rows.Count == 0) {
            return;
        }
        var orParts = new List<string>(rows.Count);
        var parameters = new List<SqliteParameter>();
        var paramIndex = 0;
        foreach (var row in rows) {
            var conds = new List<string>(primaryKeys.Count);
            for (var i = 0; i < primaryKeys.Count; i++) {
                var name = $"@p{paramIndex++}";
                conds.Add($"{QuoteIdentifier(primaryKeys[i])} = {name}");
                parameters.Add(new SqliteParameter(name, row[i] ?? DBNull.Value));
            }
            orParts.Add($"({string.Join(" AND ", conds)})");
        }
        var sql = $"DELETE FROM {QuoteTableReference(tableReference)}"
            + $"\nWHERE {string.Join("\nOR ", orParts)}";
        Execute(sql, parameters);
    }

    /// <summary>
    /// Starts a transaction spanning the whole operation.
    /// </summary>
    public void BeginTransaction() {
        _transaction = _connection.BeginTransaction();
    }

    /// <summary>
    /// Commits the current transaction (no-op when none is active).
    /// </summary>
    public void CommitTransaction() {
        _transaction?.Commit();
        _transaction?.Dispose();
        _transaction = null;
    }

    /// <summary>
    /// Rolls back the current transaction (no-op when none is active).
    /// </summary>
    public void RollbackTransaction() {
        if (_transaction != null) {
            try {
                _transaction.Rollback();
            } finally {
                _transaction.Dispose();
                _transaction = null;
            }
        }
    }

    public void Dispose() {
        RollbackTransaction();
        _connection.Dispose();
    }

    private void Execute(string sql, List<SqliteParameter> parameters) {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var p in parameters) {
            cmd.Parameters.Add(p);
        }
        cmd.ExecuteNonQuery();
    }

    // MARK: - identifier handling

    internal static (string Schema, string Table) SplitTableReference(
        string reference) {
        var idx = reference.LastIndexOf('.');
        if (idx < 0) {
            throw new YamlbaothException(
                $"table '{reference}' must be in 'schema.tablename' form");
        }
        return (reference.Substring(0, idx), reference.Substring(idx + 1));
    }

    internal static string QuoteIdentifier(string identifier)
        => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static string QuoteTableReference(string reference) {
        var (schema, table) = SplitTableReference(reference);
        return QuoteIdentifier(schema) + "." + QuoteIdentifier(table);
    }
}
