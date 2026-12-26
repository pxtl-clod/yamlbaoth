namespace Yamlbaoth.DataTree;

/// <summary>
/// One row of a table's data-tree file: the row's field values plus its
/// nested child rows.
/// </summary>
public sealed class TableRow {
    public IReadOnlyDictionary<string, object?> Values { get; }

    public IReadOnlyList<ChildRows> Children { get; }

    public TableRow(
        IReadOnlyDictionary<string, object?> values,
        IReadOnlyList<ChildRows> children) {
        Values = values;
        Children = children;
    }

    /// <summary>
    /// Gets the value of a field, or null when the field is not in the row.
    /// </summary>
    public object? this[string fieldName]
        => Values.TryGetValue(fieldName, out var value) ? value : null;
}
