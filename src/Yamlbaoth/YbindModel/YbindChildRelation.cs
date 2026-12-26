namespace Yamlbaoth.YbindModel;

/// <summary>
/// The relation between a child table and its parent table, declared under
/// the child's <c>relation</c> key in the ybind file.
/// </summary>
public sealed record YbindChildRelation {
    /// <summary>
    /// The parent's relation columns, in relation order. Each must be a
    /// non-ignored column of the parent table.
    /// </summary>
    public IList<string> From { get; init; } =
        new List<string>();
    /// <summary>
    /// The child's relation columns, in relation order. Each must be a
    /// non-ignored column of the child table. These values are implied from
    /// the parent row in the data tree and must not be declared there.
    /// </summary>
    public IList<string> To { get; init; } =
        new List<string>();
}
