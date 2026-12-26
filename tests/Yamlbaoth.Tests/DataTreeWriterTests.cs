
namespace Yamlbaoth.Tests;

public class DataTreeWriterTests {
    private sealed class TempDir : IDisposable {
        public string Path { get; }

        public TempDir() {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "yamlbaoth-tests",
                $"{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public void Dispose() {
            try {
                Directory.Delete(Path, true);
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
    public void WriteThenRead_RoundTripsValuesAndTypes() {
        using var dir = new TempDir();
        var table = Table(
            Field("id", true),
            Field("count"),
            Field("label"),
            Field("active"),
            Field("note"));
        var rows = new[] {
            new TableRow(new Dictionary<string, object?> {
                ["id"] = 1L,
                ["count"] = 1.5,
                ["label"] = "alpha",
                ["active"] = true,
                ["note"] = null,
            }, Array.Empty<ChildRows>()),
            new TableRow(new Dictionary<string, object?> {
                ["id"] = 2L,
                ["count"] = 2.25,
                ["label"] = "bêta",
                ["active"] = false,
                ["note"] = "a note",
            }, Array.Empty<ChildRows>()),
        };
        var path = Path.Combine(dir.Path, "sub", "items.ybds.yaml");

        DataTreeWriter.WriteDatasetFile(path, table, rows);
        var read = DataTreeReader.ReadDatasetFile(path, table);

        read.Should().HaveCount(2);
        foreach (var (readRow, row) in read.Zip(rows)) {
            foreach (var field in table.Fields) {
                DataTreeRow.ValuesEqual(
                        readRow.Values[field.Name],
                        row.Values[field.Name])
                    .Should()
                    .BeTrue(
                        $"field '{field.Name}' round-tripped to "
                        + $"{readRow.Values[field.Name]?.GetType().Name ?? "null"}");
            }
        }
    }

    [Fact]
    public void WriteDatasetFile_WritesInGivenOrder() {
        using var dir = new TempDir();
        var table = Table(Field("id", true));
        var rows = new[] {
            new TableRow(
                new Dictionary<string, object?> { ["id"] = 2L },
                Array.Empty<ChildRows>()),
            new TableRow(
                new Dictionary<string, object?> { ["id"] = 1L },
                Array.Empty<ChildRows>()),
        };
        var path = Path.Combine(dir.Path, "items.ybds.yaml");

        DataTreeWriter.WriteDatasetFile(path, table, rows);
        var text = File.ReadAllText(path);

        text.IndexOf("id: 2").Should().BeGreaterOrEqualTo(0);
        text.IndexOf("id: 2").Should()
            .BeLessThan(text.IndexOf("id: 1"));
    }

    [Fact]
    public void WriteDatasetFile_BlobValue_Throws() {
        using var dir = new TempDir();
        var table = Table(Field("id", true), Field("data"));
        var rows = new[] {
            new TableRow(new Dictionary<string, object?> {
                ["id"] = 1L,
                ["data"] = new byte[] { 1 },
            }, Array.Empty<ChildRows>()),
        };
        var path = Path.Combine(dir.Path, "items.ybds.yaml");

        var action = () => DataTreeWriter.WriteDatasetFile(path, table, rows);

        action.Should().Throw<YamlbaothException>().WithMessage("*blob*");
    }
}
