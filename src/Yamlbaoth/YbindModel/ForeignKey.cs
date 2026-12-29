namespace Yamlbaoth.YbindModel;

/// <summary>
/// A foreign-key declaration on a <see cref="YbindField"/>.
/// </summary>
/// <remarks>
/// The foreign-key may be declared as a simple table name (the field's
/// <see cref="YbindField.Column"/> corresponds to the target table's single
/// primary-key column) or as an object with a <see cref="Relation"/> (the
/// field carries no <c>column</c>; the relation's columns carry the
/// reference instead).
/// </remarks>
public sealed record ForeignKey {
    /// <summary>
    /// The name (alias) of the referenced table.
    /// </summary>
    public string? TableName { get; init; }
    /// <summary>
    /// The relation between this field's table and the target table, declared
    /// with a <c>from</c>/<c>to</c> tuple. Present only for the object form
    /// of the foreign-key.
    /// </summary>
    public YbindChildRelation? Relation { get; init; }
}
