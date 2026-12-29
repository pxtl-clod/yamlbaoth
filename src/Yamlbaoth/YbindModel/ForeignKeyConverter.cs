using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Yamlbaoth.YbindModel;

/// <summary>
/// Deserializes a <see cref="ForeignKey"/> from either a simple table-name
/// scalar (the string form) or a mapping with <c>table-name</c> and
/// <c>relation</c> members (the object form).
/// </summary>
/// <remarks>
/// The <c>foreign-key</c> key is sometimes a scalar and sometimes a mapping,
/// so a single deserializer path cannot express it; this converter handles
/// both. The mapping form's <c>relation</c> is delegated to the default
/// object deserializer (via <see cref="ObjectDeserializer"/>) because
/// <see cref="YbindChildRelation"/> uses plain <c>IList</c> members.
/// </remarks>
public sealed class ForeignKeyConverter : IYamlTypeConverter {
    /// <inheritdoc />
    public bool Accepts(Type type) => type == typeof(ForeignKey);

    /// <inheritdoc />
    public object? ReadYaml(
        IParser parser,
        Type type,
        ObjectDeserializer nestedObject) {
        if (parser.Current is Scalar scalar) {
            var value = scalar.Value;
            parser.MoveNext();
            return new ForeignKey { TableName = value };
        }
        // The object form: parser.Current is the foreign-key mapping start.
        parser.MoveNext();
        string? tableName = null;
        YbindChildRelation? relation = null;
        while (parser.Current is not MappingEnd) {
            if (parser.Current is not Scalar key) {
                throw new YamlException(
                    "a foreign-key member must be a scalar table-name or a "
                    + "mapping with table-name and relation");
            }
            var keyName = key.Value;
            parser.MoveNext();
            switch (keyName) {
                case "table-name":
                    if (parser.Current is not Scalar value) {
                        throw new YamlException(
                            "foreign-key 'table-name' must be a scalar");
                    }
                    tableName = value.Value;
                    parser.MoveNext();
                    break;
                case "relation":
                    relation =
                        (YbindChildRelation)nestedObject(
                            typeof(YbindChildRelation))!;
                    break;
                default:
                    throw new YamlException(
                        $"unknown member '{keyName}' in a foreign-key");
            }
        }
        parser.MoveNext();
        if (tableName is null) {
            throw new YamlException(
                "a foreign-key mapping is missing 'table-name'");
        }
        if (relation is null) {
            throw new YamlException(
                "a foreign-key mapping is missing 'relation'");
        }
        return new ForeignKey { TableName = tableName, Relation = relation };
    }

    /// <inheritdoc />
    public void WriteYaml(
        IEmitter emitter,
        object? value,
        Type type,
        ObjectSerializer nestedObject) {
        throw new NotSupportedException(
            "ybind files are read-only in yamlbaoth");
    }
}
