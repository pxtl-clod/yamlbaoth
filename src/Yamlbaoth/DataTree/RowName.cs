using Yamlbaoth.YbindModel;

namespace Yamlbaoth.DataTree;

/// <summary>
/// A table row's name for inter-table foreign-key references, computed from
/// the table's is-row-name fields. A simple row-name has a single field; a
/// composite row-name has multiple fields, in the table's field order.
/// </summary>
public sealed record RowName(
    IReadOnlyList<string> FieldNames,
    IReadOnlyDictionary<string, object?> Values) {
    /// <summary>
    /// True when the row-name has a single is-row-name field.
    /// </summary>
    public bool IsSimple => FieldNames.Count == 1;

    /// <summary>
    /// True when the row-name has more than one is-row-name field.
    /// </summary>
    public bool IsComposite => FieldNames.Count > 1;

    /// <summary>
    /// Computes the row-name of <paramref name="row"/> from the
    /// is-row-name fields of <paramref name="table"/>.
    /// </summary>
    public static RowName Compute(YbindTable table, TableRow row) {
        var rowNameFields = table.Fields.Where(f => f.IsRowName).ToList();
        var fieldNames = rowNameFields.Select(f => f.Name!).ToList();
        var values = rowNameFields.ToDictionary(
            f => f.Name!,
            f => row[f.Name!]);
        return new RowName(fieldNames, values);
    }
}
