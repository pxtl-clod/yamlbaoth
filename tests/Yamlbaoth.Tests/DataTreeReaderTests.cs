
namespace Yamlbaoth.Tests;

public class DataTreeReaderTests {
    private sealed class TempFile : IDisposable {
        public string Path { get; }

        public TempFile(string content) {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "yamlbaoth-tests",
                $"{Guid.NewGuid():N}.ybds.yaml");
            Directory.CreateDirectory(
                System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllText(Path, content);
        }

        public void Dispose() {
            try {
                File.Delete(Path);
            } catch (IOException) {
            }
        }
    }

    private static YbindField Field(
        string name,
        bool isPrimary = false,
        bool doIgnore = false)
        => new() {
            Name = name,
            Column = name,
            IsPrimary = isPrimary,
            DoIgnore = doIgnore,
        };

    private static YbindTable Table(params YbindField[] fields)
        => new() {
            Table = "main.items",
            Name = "items",
            DoInsert = true,
            DoUpdate = true,
            DoDelete = true,
            Fields = fields,
        };

    [Fact]
    public void ReadDatasetFile_AllValueTypes_ReadsRows() {
        using var file = new TempFile(
            "- id: 1\n"
            + "  count: 3.5\n"
            + "  label: \"alpha\"\n"
            + "  active: true\n"
            + "  note: ~\n");
        var table = Table(Field("id", true), Field("count"), Field("label"),
            Field("active"), Field("note"));

        var rows = DataTreeReader.ReadDatasetFile(file.Path, table);

        rows.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new DataTreeRow(
                new Dictionary<string, object?> {
                    ["id"] = 1L,
                    ["count"] = 3.5,
                    ["label"] = "alpha",
                    ["active"] = true,
                    ["note"] = null,
                }));
    }

    [Fact]
    public void ReadDatasetFile_NumericPrimaryKeys_SortedNumerically() {
        using var file = new TempFile(
            "- id: 10\n"
            + "- id: 2\n"
            + "- id: 1\n");
        var table = Table(Field("id", true));

        var rows = DataTreeReader.ReadDatasetFile(file.Path, table);

        rows.Select(r => (long)(r["id"]!)).Should().BeEquivalentTo(
            new long[] { 1, 2, 10 });
    }

    [Fact]
    public void ReadDatasetFile_StringPrimaryKeys_SortedOrdinal() {
        using var file = new TempFile(
            "- id: \"b\"\n"
            + "- id: \"a\"\n"
            + "- id: \"B\"\n");
        var table = Table(Field("id", true));

        var rows = DataTreeReader.ReadDatasetFile(file.Path, table);

        rows.Select(r => (string)(r["id"]!)).Should().BeEquivalentTo(
            new[] { "B", "a", "b" });
    }

    [Fact]
    public void ReadDatasetFile_CompositePrimaryKey_SortedByAllKeys() {
        using var file = new TempFile(
            "- a: \"x\"\n"
            + "  b: 2\n"
            + "- a: \"x\"\n"
            + "  b: 1\n"
            + "- a: \"y\"\n"
            + "  b: 0\n");
        var table = Table(Field("a", true), Field("b", true));

        var rows = DataTreeReader.ReadDatasetFile(file.Path, table);

        var keys = rows
            .Select(r => ((string)(r["a"]!), (long)(r["b"]!)))
            .ToArray();
        keys.Should().BeEquivalentTo(
            [
                ("x", 1L),
                ("x", 2L),
                ("y", 0L),
            ],
            o => o.WithStrictOrdering());
    }

    [Fact]
    public void ReadDatasetFile_DuplicatePrimaryKey_Throws() {
        using var file = new TempFile(
            "- id: 1\n"
            + "- id: 1\n");
        var table = Table(Field("id", true));

        var action = () => DataTreeReader.ReadDatasetFile(file.Path, table);

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*same primary key (id: 1) more than once*");
    }

    [Fact]
    public void ReadDatasetFile_MissingPrimaryKeyValue_Throws() {
        using var file = new TempFile("- label: \"alpha\"\n");
        var table = Table(Field("id", true), Field("label"));

        var action = () => DataTreeReader.ReadDatasetFile(file.Path, table);

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*missing its primary key*");
    }

    [Fact]
    public void ReadDatasetFile_UnknownField_NoAutoColumns_Throws() {
        using var file = new TempFile("- id: 1\n  bogus: 2\n");
        var table = new YbindTable {
            Table = "main.items",
            Name = "items",
            DoAutoColumns = false,
            Fields = new[] { Field("id", true) },
        };

        var action = () => DataTreeReader.ReadDatasetFile(file.Path, table);

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'bogus'*");
    }

    [Fact]
    public void ReadDatasetFile_UnknownField_AutoColumns_Allowed() {
        using var file = new TempFile("- id: 1\n  bogus: 2\n");
        var table = Table(Field("id", true));

        var rows = DataTreeReader.ReadDatasetFile(file.Path, table);

        rows.Should().ContainSingle()
            .Which.Values.Should().Contain(
                new KeyValuePair<string, object?>("bogus", 2L));
    }

    [Fact]
    public void ReadDatasetFile_IgnoredFields_AreNotReadable() {
        using var file = new TempFile("- id: 1\n  label: \"x\"\n");
        var table = Table(Field("id", true), Field("label", doIgnore: true));

        var action = () => DataTreeReader.ReadDatasetFile(file.Path, table);

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'label'*");
    }

    [Fact]
    public void ReadDatasetFile_NonScalarValue_Throws() {
        using var file = new TempFile("- id: 1\n  label: [1, 2]\n");
        var table = Table(Field("id", true), Field("label"));

        var action = () => DataTreeReader.ReadDatasetFile(file.Path, table);

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*scalar*");
    }

    [Fact]
    public void ReadDatasetFile_EmptyFile_ReturnsNoRows() {
        using var file = new TempFile("");
        var table = Table(Field("id", true));

        var rows = DataTreeReader.ReadDatasetFile(file.Path, table);

        rows.Should().BeEmpty();
    }

    [Fact]
    public void ReadDatasetFile_MissingFile_Throws() {
        var table = Table(Field("id", true));
        var path = Path.Combine(
            Path.GetTempPath(),
            $"yamlbaoth-{Guid.NewGuid():N}-missing.yaml");

        var action = () => DataTreeReader.ReadDatasetFile(path, table);

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*no dataset file*");
    }
}
