namespace Yamlbaoth.YbindModel;

/// <summary>
/// A single column of a <see cref="YbindTable"/> as declared in the ybind file.
/// </summary>
public sealed record YbindField {
    /// <summary>
    /// The name of the field as used in the data tree.
    /// </summary>
    public string? Name { get; init; }
    /// <summary>
    /// The actual database column name.
    /// </summary>
    public string? Column { get; init; }
    /// <summary>
    /// Whether this column is part of the table's primary key. True when
    /// explicitly declared or inferred; false when explicitly declared non-primary;
    /// null when neither declared nor inferred.
    /// </summary>
    public bool? IsPrimary { get; init; }
    /// <summary>
    /// When true, this field is entirely excluded from deploy and export.
    /// </summary>
    public bool DoIgnore { get; init; }
    /// <summary>
    /// The declared column data type. <see cref="ColumnType.Any"/>
    /// (the default) means no type constraint.
    /// </summary>
    public ColumnType Type { get; init; }
    /// <summary>
    /// Whether the column is nullable. When true (default), a null value is
    /// allowed. When false, a null value violates the nullity constraint and
    /// fails the deploy or export.
    /// </summary>
    public bool Nullable { get; init; } = true;
    /// <summary>
    /// When true, this field contributes to the row's "row-name" (the name
    /// used to reference a row in non-hierarchical foreign-key relationships).
    /// A table with exactly one is-row-name field has a simple row-name; a
    /// table with more than one has a composite row-name.
    /// </summary>
    public bool IsRowName { get; init; }
    /// <summary>
    /// A foreign-key declaration. When present, this field references a row
    /// of another table, and the field is logged by the target row's
    /// row-name in the data tree.
    /// </summary>
    public ForeignKey? ForeignKey { get; init; }
}
