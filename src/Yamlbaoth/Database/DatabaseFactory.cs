using Yamlbaoth;
using Yamlbaoth.YbindModel;

namespace Yamlbaoth.Database;

/// <summary>
/// Creates the appropriate <see cref="IDatabase"/> for the given provider.
/// </summary>
public static class DatabaseFactory {
    /// <summary>
    /// Creates an <see cref="IDatabase"/> for the given database declaration.
    /// </summary>
    /// <exception cref="YamlbaothException">
    /// Thrown when the provider is not supported.
    /// </exception>
    public static IDatabase Create(YbindDatabase database) {
        return database.Provider switch {
            "sqlite" => SqliteConnectionFactory.Instance
                .Connect(database.ConnectionString),
            _ => throw new YamlbaothException(
                $"unsupported database provider '{database.Provider}'"),
        };
    }
}
