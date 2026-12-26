namespace Yamlbaoth.YbindModel;

/// <summary>
/// A child-table declaration nested under a <see cref="YbindTable"/> in the
/// ybind file.
/// </summary>
public sealed record YbindChild {
    /// <summary>
    /// The child's table name (e.g. <c>main.tags</c>).
    /// </summary>
    public string? Table { get; init; }
    /// <summary>
    /// The child's table name without the schema (e.g. <c>tags</c>).
    /// </summary>
    public string? Name { get; init; }
    /// <summary>
    /// Whether to insert rows into the child table.
    /// </summary>
    public bool DoInsert { get; init; } = true;
    /// <summary>
    /// Whether to update rows in the child table.
    /// </summary>
    public bool DoUpdate { get; init; } = true;
    /// <summary>
    /// Whether to delete rows from the child table.
    /// </summary>
    public bool DoDelete { get; init; } = true;
    /// <summary>
    /// The child's field declarations.
    /// </summary>
    public IList<YbindField> Fields { get; init; } = new List<YbindField>();
    /// <summary>
    /// The relation between the child and its parent.
    /// </summary>
    public YbindChildRelation? Relation { get; init; }

    /// <summary>
    /// The name of the child's rows within a parent row of the data tree
    /// (the child table's name).
    /// </summary>
    public string Key =>
        Name ?? Table!.Split('.').LastOrDefault() ?? "child";

    /// <summary>
    /// The parent's relation columns.
    /// </summary>
    public IList<string> From => Relation!.From;
    /// <summary>
    /// The child's relation columns.
    /// </summary>
    public IList<string> To => Relation!.To;

    /// <summary>
    /// The full table declaration for the child, built from this declaration.
    /// </summary>
    public YbindTable TableDeclaration => new() {
        Table = Table,
        Name = Key,
        DoInsert = DoInsert,
        DoUpdate = DoUpdate,
        DoDelete = DoDelete,
        Fields = Fields,
    };
}
