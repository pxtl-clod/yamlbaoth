using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using Yamlbaoth.YbindModel;

namespace Yamlbaoth.DataTree;

/// <summary>
/// Reads dataset files (".ybds.yaml"). A table's dataset is a YAML list of
/// rows; rows are returned sorted by the table's primary key.
/// </summary>
public static class DataTreeReader {
    /// <summary>
    /// The file extension for a table's dataset (the "ds" in ".ybds.yaml").
    /// </summary>
    public const string FileExtension = ".ybds.yaml";

    /// <summary>
    /// Reads the dataset at <paramref name="path"/> for <paramref name="table"/>.
    /// The file must exist; an empty file is an empty table.
    /// </summary>
    public static IReadOnlyList<DataTreeRow> ReadDatasetFile(string path, YbindTable table) {
        if (!File.Exists(path)) {
            throw new YamlbaothException(
                $"no dataset file for table '{table.Name}' at '{path}'");
        }
        string text;
        using (var fileReader = new StreamReader(path)) {
            text = fileReader.ReadToEnd();
        }
        YamlStream stream = new();
        using var textReader = new StringReader(text);
        stream.Load(textReader);
        var root = stream.Documents.Count == 0 ? null : stream.Documents[0].RootNode;
        if (root is null
            || (root is YamlScalarNode emptyScalar && emptyScalar.Value == "")) {
            return Array.Empty<DataTreeRow>();
        }
        if (!(root is YamlSequenceNode seq)) {
            throw Fail(
                root,
                $"dataset file for table '{table.Name}' must be a list of rows");
        }

        var rows = new List<DataTreeRow>();
        foreach (var child in seq.Children) {
            rows.Add(ParseRow(child, table));
        }
        SortRows(rows, table);
        ValidateUniqueKeys(rows, table);
        return rows;
    }

    private static DataTreeRow ParseRow(YamlNode node, YbindTable table) {
        if (!(node is YamlMappingNode rowNode)) {
            throw Fail(node, $"a row of table '{table.Name}' must be a mapping of fields");
        }
        var knownFieldNames = new HashSet<string>(
            table.Fields.Where(f => !f.DoIgnore).Select(f => f.Name));
        var ignoredFieldNames = new HashSet<string>(
            table.Fields.Where(f => f.DoIgnore).Select(f => f.Name));
        var values = new Dictionary<string, object?>();
        foreach (var entry in IterateEntries(
            rowNode, knownFieldNames, ignoredFieldNames, table,
            !table.DoAutoColumns)) {
            values[entry.Key] = ParseScalar(entry.Value, entry.Key, table);
        }
        foreach (var pk in table.PrimaryKeyFields) {
            if (!values.ContainsKey(pk.Name) || values[pk.Name] is null) {
                throw Fail(
                    rowNode,
                    $"a row of table '{table.Name}' is missing its primary key column "
                    + $"'{pk.Name}'");
            }
        }
        return new DataTreeRow(values);
    }

    /// <summary>
    /// Classifies a scalar node into a data-tree value.
    /// </summary>
    /// <remarks>
    /// YamlDotNet's representation model (the <c>YamlStream</c> we load) leaves
    /// plain-scalar tags unresolved, so value types are classified here from the
    /// scalar's style and text, per the YAML spec: quoted scalars are strings;
    /// plain scalars are tested, in order, for null, boolean, integer, and
    /// float; anything else (including timestamps) is carried as its raw text.
    /// The built-in object-model serializer is not used because it would not
    /// preserve unknown scalars as raw text, nor give the per-field,
    /// line-numbered errors this reader needs.
    /// </remarks>
    private static object? ParseScalar(
        YamlNode node,
        string fieldName,
        YbindTable table) {
        if (!(node is YamlScalarNode scalar)) {
            throw Fail(
                node,
                $"field '{fieldName}' of table '{table.Name}' must be a scalar value, "
                + "not a list or mapping");
        }
        if (scalar.Style is ScalarStyle.SingleQuoted or ScalarStyle.DoubleQuoted) {
            return scalar.Value;
        }
        var value = scalar.Value;
        if (value is null or "" or "~" or "null" or "Null" or "NULL") {
            return null;
        }
        if (IsBoolValue(value)) {
            return ParseBool(scalar);
        }
        if (ParseInt(scalar) is { } intValue) {
            return intValue;
        }
        if (ParseFloat(scalar) is { } floatValue) {
            return floatValue;
        }
        // Anything else (including timestamps) is carried as its raw text.
        return value;
    }

    private static bool IsBoolValue(string value)
        => value is "y" or "Y" or "yes" or "Yes" or "YES"
            or "n" or "N" or "no" or "No" or "NO"
            or "true" or "True" or "TRUE"
            or "false" or "False" or "FALSE"
            or "on" or "On" or "ON"
            or "off" or "Off" or "OFF";

    private static long? ParseInt(YamlScalarNode node) {
        var value = node.Value ?? "";
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture,
            out var plain)) {
            return plain;
        }
        var isNegative = value.StartsWith("-", StringComparison.Ordinal);
        var body = isNegative ? value.Substring(1) : value;
        int? radix = null;
        if (body.StartsWith("0x", StringComparison.Ordinal)) {
            radix = 16;
        } else if (body.StartsWith("0o", StringComparison.Ordinal)) {
            radix = 8;
        } else if (body.StartsWith("0b", StringComparison.Ordinal)) {
            radix = 2;
        }
        if (radix is null || body.Length <= 2) {
            return null;
        }
        try {
            var magnitude = Convert.ToInt64(body.Substring(2), radix.Value);
            return isNegative ? -magnitude : magnitude;
        } catch (FormatException) {
            return null;
        }
    }

    private static double? ParseFloat(YamlScalarNode node) {
        var value = node.Value ?? "";
        if (value is ".inf" or "+.inf") {
            return double.PositiveInfinity;
        }
        if (value is "-.inf") {
            return double.NegativeInfinity;
        }
        if (value is ".nan") {
            return double.NaN;
        }
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture,
            out var parsed)) {
            return parsed;
        }
        return null;
    }

    private static bool ParseBool(YamlScalarNode node) {
        var value = node.Value?.Trim().ToLowerInvariant();
        return value is "y" or "yes" or "true" or "on";
    }

    /// <summary>
    /// Sorts <paramref name="rows"/> in place by the table's primary key
    /// columns, ascending.
    /// </summary>
    public static void SortRows(List<DataTreeRow> rows, YbindTable table) {
        var pkNames = table.PrimaryKeyFields.Select(f => f.Name).ToList();
        rows.Sort((a, b) => RowValueComparer.CompareDataTreeRows(a, b, pkNames));
    }

    private static void ValidateUniqueKeys(
        IReadOnlyList<DataTreeRow> rows,
        YbindTable table) {
        for (var i = 1; i < rows.Count; i++) {
            var a = rows[i - 1];
            var b = rows[i];
            var duplicate = true;
            foreach (var pk in table.PrimaryKeyFields) {
                if (!RowValueComparer.ValuesEqual(a[pk.Name], b[pk.Name])) {
                    duplicate = false;
                    break;
                }
            }
            if (duplicate) {
                var keys = string.Join(
                    ", ",
                    table.PrimaryKeyFields.Select(f => $"{f.Name}: {b[f.Name]}"));
                throw new YamlbaothException(
                    $"table '{table.Name}' declares the same primary key ({keys}) "
                    + "more than once in its dataset file");
            }
        }
    }

    // MARK: - node helpers

    private static IEnumerable<KeyValuePair<string, YamlNode>> IterateEntries(
        YamlMappingNode rowNode,
        ISet<string> knownFieldNames,
        ISet<string> ignoredFieldNames,
        YbindTable table,
        bool rejectUnknown) {
        foreach (var entry in rowNode.Children) {
            var keyNode = entry.Key;
            var valueNode = entry.Value;
            var key = keyNode is YamlScalarNode keyScalar && keyScalar.Value is not null
                ? keyScalar.Value
                : throw Fail(keyNode, $"expected a field name in a row of table '{table.Name}'");
            if (rejectUnknown && !knownFieldNames.Contains(key)) {
                throw Fail(keyNode, $"unknown field '{key}' in a row of table '{table.Name}'");
            }
            if (!rejectUnknown && ignoredFieldNames.Contains(key)) {
                throw Fail(keyNode, $"ignored field '{key}' is present in a row of table '{table.Name}'");
            }
            yield return new KeyValuePair<string, YamlNode>(key, valueNode);
        }
    }

    private static YamlbaothException Fail(YamlNode node, string message)
        => new($"dataset line {node.Start.Line + 1}: {message}");
}
