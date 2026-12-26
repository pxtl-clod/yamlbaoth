using Microsoft.Data.Sqlite;

namespace Yamlbaoth.Tests;

public class ExporterTests {
    private sealed class Fixture : IDisposable {
        public string Root { get; }
        public string DbPath => Path.Combine(Root, "test.db");
        public string YbindPath => Path.Combine(Root, "ybind.yaml");
        public string DataDir => Path.Combine(Root, "data");
        public string DataPath => Path.Combine(DataDir, "items.ybds.yaml");

        public Fixture() {
            Root = Path.Combine(
                Path.GetTempPath(),
                "yamlbaoth-tests",
                $"{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
        }

        public void CreateDb(string createSql) {
            using var conn = new SqliteConnection($"Data Source={DbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = createSql;
            cmd.ExecuteNonQuery();
        }

        public void InsertRow(int id, string label) {
            using var conn = new SqliteConnection($"Data Source={DbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText =
                "INSERT INTO main.items (id, label) VALUES ($id, $label)";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$label", label);
            cmd.ExecuteNonQuery();
        }

        public void WriteYbind() {
            File.WriteAllText(YbindPath,
                "yamlbaoth-version: 1.0.0\n"
                + "data-tree-directory-path: data\n"
                + "layers:\n"
                + "  - name: test\n"
                + "    tables:\n"
                + "      - table: main.items\n"
                + "        name: items\n"
                + "        do-insert: true\n"
                + "        do-update: true\n"
                + "        do-delete: true\n"
                + "        fields:\n"
                + "          - name: id\n"
                + "            column: id\n"
                + "            is-primary: true\n"
                + "          - name: label\n"
                + "            column: label\n"
                + "database:\n"
                + "  provider: sqlite\n"
                + $"  connection-string: \"Data Source={DbPath}\"\n"
                + "  strategy: InMemoryMerge\n");
        }

        public IReadOnlyList<DataTreeRow> ReadData(YbindTable table)
            => DataTreeReader.ReadDatasetFile(DataPath, table);

        public static YbindTable ItemsTable()
            => new YbindTable {
                Table = "main.items",
                Name = "items",
                DoInsert = true,
                DoUpdate = true,
                DoDelete = true,
                Fields = new[] {
                    new YbindField {
                        Name = "id",
                        Column = "id",
                        IsPrimary = true,
                        DoIgnore = false,
                    },
                    new YbindField {
                        Name = "label",
                        Column = "label",
                        IsPrimary = false,
                        DoIgnore = false,
                    },
                },
            };

        public void Dispose() {
            try {
                Directory.Delete(Root, true);
            } catch (IOException) {
            }
        }
    }

    [Fact]
    public void Export_WritesSortedDataTreeFile() {
        using var fx = new Fixture();
        fx.CreateDb("CREATE TABLE main.items (id INTEGER PRIMARY KEY, label TEXT)");
        fx.InsertRow(2, "beta");
        fx.InsertRow(1, "alpha");
        fx.InsertRow(10, "jota");
        fx.WriteYbind();

        Exporter.Export(Ybind.Build(fx.YbindPath));

        File.Exists(fx.DataPath).Should().BeTrue();
        var rows = fx.ReadData(Fixture.ItemsTable());
        rows.Select(r => (long)(r["id"]!)).Should().BeEquivalentTo(
            new long[] { 1, 2, 10 });
        rows[0]["label"].Should().Be("alpha");
    }

    [Fact]
    public void Export_MissingTable_Throws() {
        using var fx = new Fixture();
        fx.CreateDb("CREATE TABLE main.other (id INTEGER PRIMARY KEY)");
        fx.WriteYbind();

        var action = () => Exporter.Export(Ybind.Build(fx.YbindPath));

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*not found in the database*");
    }

    [Fact]
    public void Export_MissingColumn_Throws() {
        using var fx = new Fixture();
        fx.CreateDb("CREATE TABLE main.items (id INTEGER PRIMARY KEY)");
        fx.WriteYbind();

        var action = () => Exporter.Export(Ybind.Build(fx.YbindPath));

        action.Should().Throw<YamlbaothException>()
            .WithMessage("*label*");
    }

    [Fact]
    public void Export_MultiLayer_WritesToSubdirectories() {
        using var fx = new Fixture();
        fx.CreateDb(
            "CREATE TABLE main.base (id INTEGER PRIMARY KEY, label TEXT);\n"
            + "CREATE TABLE main.seed (id INTEGER PRIMARY KEY, label TEXT)");
        using (var conn = new SqliteConnection($"Data Source={fx.DbPath}")) {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText =
                "INSERT INTO main.base (id, label) VALUES (1, 'b');\n"
                + "INSERT INTO main.seed (id, label) VALUES (1, 's')";
            cmd.ExecuteNonQuery();
        }
        File.WriteAllText(fx.YbindPath,
            "yamlbaoth-version: 1.0.0\n"
            + "data-tree-directory-path: data\n"
            + "layers:\n"
            + "  - name: base\n"
            + "    is-directory: true\n"
            + "    tables:\n"
            + "      - table: main.base\n"
            + "        name: base\n"
            + "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: label\n"
            + "            column: label\n"
            + "  - name: seed\n"
            + "    is-directory: true\n"
            + "    depends-on:\n"
            + "      - base\n"
            + "    tables:\n"
            + "      - table: main.seed\n"
            + "        name: seed\n"
            + "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: label\n"
            + "            column: label\n"
            + "database:\n"
            + "  provider: sqlite\n"
            + $"  connection-string: \"Data Source={fx.DbPath}\"\n"
            + "  strategy: InMemoryMerge\n");

        Exporter.Export(Ybind.Build(fx.YbindPath));

        var baseFile = Path.Combine(fx.DataDir, "base", "base.ybds.yaml");
        var seedFile = Path.Combine(fx.DataDir, "seed", "seed.ybds.yaml");
        File.Exists(baseFile).Should().BeTrue();
        File.Exists(seedFile).Should().BeTrue();
        File.ReadAllText(baseFile).Should().Contain("'b'");
        File.ReadAllText(seedFile).Should().Contain("'s'");
    }
}
