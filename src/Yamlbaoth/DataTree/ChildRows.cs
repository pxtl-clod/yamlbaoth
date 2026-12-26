using Yamlbaoth.YbindModel;

namespace Yamlbaoth.DataTree;

/// <summary>
/// The rows of one child table nested under a parent row of the data tree.
/// </summary>
public sealed record ChildRows {
    /// <summary>
    /// The child declaration the rows belong to.
    /// </summary>
    public YbindChild Child { get; init; } = null!;
    /// <summary>
    /// The child's rows, sorted by the child's primary key. Values are keyed
    /// by the child's field names; the relation columns
    /// (<see cref="YbindChild.To"/>) are not present, since their values are
    /// implied from the parent row.
    /// </summary>
    public IReadOnlyList<DataTreeRow> Rows { get; init; } =
        new List<DataTreeRow>();
}
