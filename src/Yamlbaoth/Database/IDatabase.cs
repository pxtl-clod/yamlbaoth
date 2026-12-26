namespace Yamlbaoth.Database;

/// <summary>
/// The database provider abstraction. Concrete implementations (SQLite,
/// MySQL, MS SQL, PostgreSQL) provide DDL/DML operations against their
/// respective database engines.
/// </summary>
public interface IDatabase : IDisposable {
    /// <summary>
    /// Whether the given table exists in the database.
    /// </summary>
    bool TableExists(string tableReference);

    /// <summary>
    /// The columns of the given table, in database order.
    /// </summary>
    IReadOnlyList<string> GetColumns(string tableReference);

    /// <summary>
    /// Reads rows from the given table, selecting the given columns.
    /// </summary>
    IReadOnlyList<IReadOnlyDictionary<string, object?>> ReadTable(
        string tableReference,
        IReadOnlyList<string> columns,
        IReadOnlyList<string> orderByColumns);

    /// <summary>
    /// Inserts the given rows into the given table.
    /// </summary>
    void BulkInsert(
        string tableReference,
        IReadOnlyList<string> columns,
        IReadOnlyList<IReadOnlyList<object?>> rows);

    /// <summary>
    /// Updates the row with the given primary-key values.
    /// </summary>
    void UpdateRow(
        string tableReference,
        IReadOnlyList<ColumnValue> values,
        IReadOnlyList<ColumnValue> primaryKeys);

    /// <summary>
    /// Deletes the rows with the given primary-key values.
    /// </summary>
    void BulkDelete(
        string tableReference,
        IReadOnlyList<string> primaryKeys,
        IReadOnlyList<IReadOnlyList<object?>> rows);

    /// <summary>
    /// Begins a transaction.
    /// </summary>
    void BeginTransaction();

    /// <summary>
    /// Commits the current transaction.
    /// </summary>
    void CommitTransaction();

    /// <summary>
    /// Rolls back the current transaction.
    /// </summary>
    void RollbackTransaction();
}
