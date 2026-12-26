namespace Yamlbaoth.YbindModel;

/// <summary>
/// A layer declaration: a named group of tables sharing one data-tree
/// directory.
/// </summary>
public sealed record YbindLayer {
    /// <summary>
    /// The layer's name.
    /// </summary>
    public string? Name { get; init; }
    /// <summary>
    /// The names of layers that must be deployed before this layer.
    /// </summary>
    public IList<string> DependsOn { get; init; } = new List<string>();
    /// <summary>
    /// When true, this layer is included in default deployments.
    /// </summary>
    public bool IsDefault { get; init; }
    /// <summary>
    /// When true, this layer's tables are stored in a subdirectory named after
    /// the layer; when false, they are stored at the root of the data tree.
    /// Must be true when the ybind declares more than one layer.
    /// </summary>
    public bool IsDirectory { get; init; }
    /// <summary>
    /// The tables declared in this layer.
    /// </summary>
    public IList<YbindTable> Tables { get; init; } = new List<YbindTable>();
}
