namespace Yamlbaoth.Tests;

public class RowNameTests {
    private static YbindField Field(
        string name,
        bool isPrimary = false,
        bool isRowName = false)
        => new() {
            Name = name,
            Column = name,
            IsPrimary = isPrimary,
            IsRowName = isRowName,
        };

    private static YbindTable Table(params YbindField[] fields)
        => new() {
            Table = "main.items",
            Name = "items",
            Fields = fields,
        };

    [Fact]
    public void Compute_SingleRowNameField_IsSimple() {
        var table = Table(
            Field("id", isPrimary: true),
            Field("name", isRowName: true),
            Field("label"));
        var row = new TableRow(
            new Dictionary<string, object?> {
                ["id"] = 1L,
                ["name"] = "alpha",
                ["label"] = "L",
            },
            new Dictionary<string, IReadOnlyList<TableRow>>());

        var rowName = RowName.Compute(table, row);

        rowName.IsSimple.Should().BeTrue();
        rowName.IsComposite.Should().BeFalse();
        rowName.FieldNames.Should().BeEquivalentTo(new[] { "name" });
        rowName.Values.Should().BeEquivalentTo(
            new Dictionary<string, object?> { ["name"] = "alpha" });
    }

    [Fact]
    public void Compute_MultipleRowNameFields_IsComposite() {
        var table = Table(
            Field("id", isPrimary: true),
            Field("region", isRowName: true),
            Field("name", isRowName: true),
            Field("label"));
        var row = new TableRow(
            new Dictionary<string, object?> {
                ["id"] = 1L,
                ["region"] = "us",
                ["name"] = "alpha",
                ["label"] = "L",
            },
            new Dictionary<string, IReadOnlyList<TableRow>>());

        var rowName = RowName.Compute(table, row);

        rowName.IsSimple.Should().BeFalse();
        rowName.IsComposite.Should().BeTrue();
        rowName.FieldNames.Should()
            .BeEquivalentTo(
                new[] { "region", "name" },
                o => o.WithStrictOrdering());
        rowName.Values.Should().BeEquivalentTo(
            new Dictionary<string, object?> {
                ["region"] = "us",
                ["name"] = "alpha",
            });
    }
}
