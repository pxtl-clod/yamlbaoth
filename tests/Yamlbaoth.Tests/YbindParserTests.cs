
namespace Yamlbaoth.Tests;

public class YbindParserTests {
    private const string Valid =
        "yamlbaoth-version: 1.0.0\n"
        + "data-tree-directory-path: ./data\n"
        + "layers:\n"
        + "  - name: layer\n"
        + "    tables:\n"
        + "      - table: main.items\n"
        + "        name: items\n"
        + "        fields:\n"
        + "          - name: id\n"
        + "            column: id\n"
        + "            is-primary: true\n"
        + "          - name: name\n"
        + "            column: name\n"
        + "database:\n"
        + "  provider: sqlite\n"
        + "  connection-string: \"Data Source=test.db\"\n"
        + "  strategy: InMemoryMerge\n";

    private static Ybind Parse(string yaml)
        => YbindParser.ParseText(yaml);

    [Fact]
    public void ParseText_ValidMinimal_Parses() {
        var file = Parse(Valid);

        file.YamlbaothVersion.Should().Be("1.0.0");
        file.DataTreeDirectoryPath.Should().Be("./data");
        file.Layers.Should().HaveCount(1);

        var layer = file.Layers[0];
        layer.Name.Should().Be("layer");
        layer.Tables.Should().HaveCount(1);

        var table = layer.Tables[0];
        table.Table.Should().Be("main.items");
        table.Name.Should().Be("items");
        table.DoInsert.Should().BeFalse();
        table.DoUpdate.Should().BeFalse();
        table.DoDelete.Should().BeFalse();
        table.Fields.Should().HaveCount(2);
        table.Fields[0].Should().Be(new YbindField {
            Name = "id",
            Column = "id",
            IsPrimary = true,
            DoIgnore = false,
        });
        table.Fields[1].Should().Be(new YbindField {
            Name = "name",
            Column = "name",
            IsPrimary = null,
            DoIgnore = false,
        });
        table.PrimaryKeyFields.Should().BeEquivalentTo(new[] { table.Fields[0] });

        file.Database.Should().Be(new YbindDatabase {
            Provider = DatabaseProvider.Sqlite,
            ConnectionString = "Data Source=test.db",
            Strategy = "InMemoryMerge",
        });
    }

    [Fact]
    public void ParseText_FullyDeclared_ParsesEverything() {
        var file = Parse(
            "yamlbaoth-version: 1.0.0\n"
            + "data-tree-directory-path: data\n"
            + "layers:\n"
            + "  - name: layer\n"
            + "    tables:\n"
            + "      - table: main.items\n"
            + "        name: things\n"
            + "        do-insert: false\n"
            + "        do-update: true\n"
            + "        do-delete: false\n"
            + "        fields:\n"
            + "          - column: item_id\n"
            + "            name: id\n"
            + "            is-primary: true\n"
            + "            do-ignore: false\n"
            + "          - column: label\n"
            + "            name: label\n"
            + "database:\n"
            + "  provider: sqlite\n"
            + "  connection-string: \"Data Source=test.db\"\n"
            + "  strategy: InMemoryMerge\n");

        file.YamlbaothVersion.Should().Be("1.0.0");
        file.DataTreeDirectoryPath.Should().Be("data");
        var table = file.Layers[0].Tables[0];
        table.Name.Should().Be("things");
        table.DoInsert.Should().BeFalse();
        table.DoUpdate.Should().BeTrue();
        table.DoDelete.Should().BeFalse();
        table.Fields[0].Should().Be(new YbindField {
            Name = "id",
            Column = "item_id",
            IsPrimary = true,
            DoIgnore = false,
        });
        table.Fields[1].Should().Be(new YbindField {
            Name = "label",
            Column = "label",
            IsPrimary = null,
            DoIgnore = false,
        });
        table.PrimaryKeyFields.Should().BeEquivalentTo(new[] { table.Fields[0] });
    }

    [Fact]
    public void ParseText_UnknownMemberAtRoot_Throws() {
        var yaml = Valid + "frobnicate: 1\n";
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*unknown member 'frobnicate'*");
    }

    [Fact]
    public void ParseText_MissingVersion_Throws() {
        var action = () => Parse(
            "data-tree-directory-path: ./data\n"
            + "layers:\n"
            + "  - name: layer\n"
            + "    tables:\n"
            + "      - table: main.items\n"
            + "        name: items\n"
            + "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "database:\n"
            + "  provider: sqlite\n"
            + "  connection-string: \"Data Source=test.db\"\n"
            + "  strategy: InMemoryMerge\n");
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'yamlbaoth-version'*");
    }

    [Fact]
    public void ParseText_InvalidVersion_Throws() {
        var yaml = Valid.Replace("1.0.0", "abc");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*version*");
    }

    [Fact]
    public void ParseText_EmptyLayers_Throws() {
        var yaml = Valid.Replace(
            "layers:\n"
            + "  - name: layer\n"
            + "    tables:\n"
            + "      - table: main.items\n"
            + "        name: items\n"
            + "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: name\n"
            + "            column: name\n",
            "layers: []\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*at least one layer*");
    }

    [Fact]
    public void ParseText_MultipleLayers_Throws() {
        var yaml = Valid.Replace(
            "  - name: layer\n",
            "  - name: layer\n  - name: other\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*multiple layers*");
    }

    [Fact]
    public void ParseText_TableMissingTableMember_Throws() {
        var yaml = Valid.Replace(
            "      - table: main.items\n"
            + "        name: items\n"
            + "        fields:\n",
            "      - fields:\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'table'*");
    }

    [Fact]
    public void ParseText_TableWithoutSchema_Throws() {
        var yaml = Valid.Replace("table: main.items", "table: items");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'schema.tablename'*");
    }

    [Fact]
    public void ParseText_DuplicateTableNames_Throws() {
        var yaml = Valid.Replace(
            "          - name: name\n"
            + "            column: name\n",
            "          - name: name\n"
            + "            column: name\n"
            + "      - table: other.items\n"
            + "        name: items\n"
            + "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*more than once*");
    }

    [Fact]
    public void ParseText_DuplicateColumns_Throws() {
        var yaml = Valid.Replace(
            "          - name: name\n"
            + "            column: name\n",
            "          - name: id\n"
            + "            column: id\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*declares a column more than once*");
    }

    [Fact]
    public void ParseText_DuplicateFieldNames_Throws() {
        var yaml = Valid.Replace(
            "          - name: name\n"
            + "            column: name\n",
            "          - name: id\n"
            + "            column: label\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*declares a field name more than once*");
    }

    [Fact]
    public void ParseText_InferPrimaryKey_IdColumn() {
        var yaml = Valid.Replace(
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: name\n"
            + "            column: name\n",
            "          - name: id\n"
            + "            column: id\n"
            + "          - name: name\n"
            + "            column: name\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.PrimaryKeyFields.Should().HaveCount(1);
        table.PrimaryKeyFields[0].Name.Should().Be("id");
        table.PrimaryKeyFields[0].IsPrimary.Should().Be(true);
    }

    [Fact]
    public void ParseText_InferPrimaryKey_FirstColumn() {
        var yaml = Valid.Replace(
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: name\n"
            + "            column: name\n",
            "          - name: label\n"
            + "            column: label\n"
            + "          - name: other\n"
            + "            column: other\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.PrimaryKeyFields.Should().HaveCount(1);
        table.PrimaryKeyFields[0].Name.Should().Be("label");
        table.PrimaryKeyFields[0].IsPrimary.Should().Be(true);
    }

    [Fact]
    public void ParseText_ExplicitCompositePrimaryKey_Wins() {
        var yaml = Valid.Replace(
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: name\n"
            + "            column: name\n",
            "          - name: a\n"
            + "            column: a\n"
            + "            is-primary: true\n"
            + "          - name: b\n"
            + "            column: b\n"
            + "            is-primary: true\n"
            + "          - name: other\n"
            + "            column: other\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.PrimaryKeyFields.Should().HaveCount(2);
        table.PrimaryKeyFields.Select(f => f.Column)
            .Should().BeEquivalentTo(new[] { "a", "b" });
    }

    [Fact]
    public void ParseText_TableWithNoFields_Throws() {
        var yaml = Valid.Replace(
            "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: name\n"
            + "            column: name\n",
            "        fields: []\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*no primary key*");
    }

    [Fact]
    public void ParseText_PrimaryAndIgnored_Throws() {
        var yaml = Valid.Replace(
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "          - name: name\n"
            + "            column: name\n",
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "            do-ignore: true\n"
            + "          - name: name\n"
            + "            column: name\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*is-primary and do-ignore*");
    }

    [Fact]
    public void ParseText_FieldMissingColumn_Throws() {
        var yaml = Valid.Replace(
            "          - name: name\n"
            + "            column: name\n",
            "          - name: nofield\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'column'*");
    }

    [Fact]
    public void ParseText_FieldUnknownMember_Throws() {
        var yaml = Valid.Replace(
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n",
            "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "            frobnicate: 1\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'frobnicate'*");
    }

    [Fact]
    public void ParseText_LayerUnknownMember_Throws() {
        var yaml = Valid.Replace(
            "  - name: layer\n",
            "  - name: layer\n"
            + "    frobnicate: 1\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'frobnicate'*");
    }

    [Fact]
    public void ParseText_TableUnknownMember_Throws() {
        var yaml = Valid.Replace(
            "      - table: main.items\n",
            "      - table: main.items\n"
            + "        frobnicate: 1\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'frobnicate'*");
    }

    [Fact]
    public void ParseText_DatabaseUnknownMember_Throws() {
        var yaml = Valid + "  frobnicate: 1\n";
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'frobnicate'*");
    }

    [Fact]
    public void ParseText_UnknownProvider_Throws() {
        var yaml = Valid.Replace("provider: sqlite", "provider: bogus");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*bogus*");
    }

    [Fact]
    public void ParseText_MissingConnectionString_Throws() {
        var yaml = Valid.Replace(
            "  connection-string: \"Data Source=test.db\"\n", "");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'connection-string'*");
    }

    [Fact]
    public void ParseText_UnknownStrategy_Throws() {
        var yaml = Valid.Replace(
            "  strategy: InMemoryMerge\n",
            "  strategy: replace\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'replace'*");
    }

    [Fact]
    public void ParseText_NonBooleanDoInsert_Throws() {
        var yaml = Valid.Replace(
            "        fields:\n",
            "        do-insert: maybe\n"
            + "        fields:\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>();
    }

    [Fact]
    public void ParseText_Empty_Throws() {
        var action = () => Parse("");
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*empty*");
    }

    private const string ValidWithChild =
        "yamlbaoth-version: 1.0.0\n"
        + "data-tree-directory-path: ./data\n"
        + "layers:\n"
        + "  - name: layer\n"
        + "    tables:\n"
        + "      - table: main.items\n"
        + "        name: items\n"
        + "        fields:\n"
        + "          - name: id\n"
        + "            column: id\n"
        + "            is-primary: true\n"
        + "        children:\n"
        + "          - table: main.tags\n"
        + "            relation:\n"
        + "              from: [id]\n"
        + "              to: [item-id]\n"
        + "            fields:\n"
        + "              - name: id\n"
        + "                column: id\n"
        + "                is-primary: true\n"
        + "              - name: item-id\n"
        + "                column: item-id\n"
        + "                is-primary: true\n"
        + "              - name: label\n"
        + "                column: label\n"
        + "database:\n"
        + "  provider: sqlite\n"
        + "  connection-string: \"Data Source=test.db\"\n"
        + "  strategy: InMemoryMerge\n";

    [Fact]
    public void ParseText_Children_Parses() {
        var file = Parse(ValidWithChild);

        var table = file.Layers[0].Tables[0];
        var child = table.Children.Should().ContainSingle().Which;
        child.Table.Should().Be("main.tags");
        child.Key.Should().Be("tags");
        child.From.Should().BeEquivalentTo(new[] { "id" });
        child.To.Should().BeEquivalentTo(new[] { "item-id" });
        child.Fields.Should().HaveCount(3);
    }

    [Fact]
    public void ParseText_ChildAlsoTopLevel_Throws() {
        var yaml = ValidWithChild.Replace(
            "      - table: main.items\n",
            "      - table: main.tags\n"
            + "        name: tags\n"
            + "        fields:\n"
            + "          - name: id\n"
            + "            column: id\n"
            + "            is-primary: true\n"
            + "      - table: main.items\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*both as a top-level table and as a child*");
    }

    private const string MultiLayer =
        "yamlbaoth-version: 1.0.0\n"
        + "data-tree-directory-path: ./data\n"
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
        + "database:\n"
        + "  provider: sqlite\n"
        + "  connection-string: \"Data Source=test.db\"\n"
        + "  strategy: InMemoryMerge\n";

    [Fact]
    public void ParseText_MultiLayer_Parses() {
        var file = Parse(MultiLayer);
        file.Layers.Should().HaveCount(2);
        file.Layers[0].Name.Should().Be("base");
        file.Layers[0].IsDirectory.Should().BeTrue();
        file.Layers[0].DependsOn.Should().BeEmpty();
        file.Layers[1].Name.Should().Be("seed");
        file.Layers[1].IsDirectory.Should().BeTrue();
        file.Layers[1].DependsOn.Should().BeEquivalentTo(new[] { "base" });
    }

    [Fact]
    public void ParseText_MultiLayerWithoutIsDirectory_Throws() {
        var yaml = MultiLayer.Replace(
            "  - name: seed\n    is-directory: true\n",
            "  - name: seed\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*is-directory*");
    }

    [Fact]
    public void ParseText_MultiLayerUnknownDependency_Throws() {
        var yaml = MultiLayer.Replace(
            "      - base\n",
            "      - nonexistent\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*nonexistent*");
    }

    [Fact]
    public void ParseText_MultiLayerCycle_Throws() {
        var yaml = MultiLayer.Replace(
            "  - name: base\n    is-directory: true\n",
            "  - name: base\n    is-directory: true\n    depends-on:\n      - seed\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*cycle*");
    }

    [Fact]
    public void ParseText_DuplicateLayerName_Throws() {
        var yaml = MultiLayer.Replace(
            "  - name: seed\n",
            "  - name: base\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*more than once*");
    }

    [Fact]
    public void ParseText_FieldWithType_Parses() {
        var yaml = Valid.Replace(
            "            column: name\n",
            "            column: name\n"
            + "            type: string\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.Fields[1].Type.Should().Be(ColumnType.String);
        table.Fields[1].Nullable.Should().BeTrue();
    }

    [Fact]
    public void ParseText_FieldWithUuidType_Parses() {
        var yaml = Valid.Replace(
            "            column: name\n",
            "            column: name\n"
            + "            type: uuid\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.Fields[1].Type.Should().Be(ColumnType.Uuid);
    }

    [Fact]
    public void ParseText_FieldWithInvalidType_Throws() {
        var yaml = Valid.Replace(
            "            column: name\n",
            "            column: name\n"
            + "            type: bogus\n");
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*'bogus'*");
    }

    [Fact]
    public void ParseText_FieldWithNullable_Parses() {
        var yaml = Valid.Replace(
            "            column: name\n",
            "            column: name\n"
            + "            nullable: true\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.Fields[1].Nullable.Should().BeTrue();
    }

    [Fact]
    public void ParseText_FieldWithIsRowName_Parses() {
        var yaml = Valid.Replace(
            "            column: name\n",
            "            column: name\n"
            + "            is-row-name: true\n");
        var file = Parse(yaml);
        var table = file.Layers[0].Tables[0];
        table.Fields[1].IsRowName.Should().BeTrue();
    }

    private const string FkValid =
        "yamlbaoth-version: 1.0.0\n"
        + "data-tree-directory-path: ./data\n"
        + "layers:\n"
        + "  - name: layer\n"
        + "    tables:\n"
        + "      - table: main.items\n"
        + "        name: items\n"
        + "        fields:\n"
        + "          - name: id\n"
        + "            column: id\n"
        + "            is-primary: true\n"
        + "      - table: main.orders\n"
        + "        name: orders\n"
        + "        fields:\n"
        + "          - name: id\n"
        + "            column: id\n"
        + "            is-primary: true\n";

    [Fact]
    public void ParseText_FieldWithStringForeignKey_Parses() {
        var yaml = (FkValid
            + "          - name: item\n"
            + "            column: item_id\n"
            + "            foreign-key: items\n")
            + DatabaseFooter;
        var file = Parse(yaml);
        var orders = file.Layers[0].Tables[1];
        var fkField = orders.Fields[1];
        fkField.Column.Should().Be("item_id");
        fkField.ForeignKey.Should().NotBeNull();
        fkField.ForeignKey!.TableName.Should().Be("items");
        fkField.ForeignKey.Relation.Should().BeNull();
    }

    [Fact]
    public void ParseText_FieldWithObjectForeignKey_Parses() {
        var yaml = (FkValid
            + "          - name: item\n"
            + "            foreign-key:\n"
            + "              table-name: items\n"
            + "              relation:\n"
            + "                from: [id]\n"
            + "                to: [item_id]\n")
            + DatabaseFooter;
        var file = Parse(yaml);
        var orders = file.Layers[0].Tables[1];
        var fkField = orders.Fields[1];
        fkField.Column.Should().BeNull();
        fkField.ForeignKey.Should().NotBeNull();
        fkField.ForeignKey!.TableName.Should().Be("items");
        fkField.ForeignKey.Relation.Should().NotBeNull();
        fkField.ForeignKey.Relation!.From.Should()
            .BeEquivalentTo(new[] { "id" });
        fkField.ForeignKey.Relation.To.Should()
            .BeEquivalentTo(new[] { "item_id" });
    }

    [Fact]
    public void ParseText_ForeignKeysMissingTarget_Throws() {
        var yaml = (FkValid
            + "          - name: item\n"
            + "            column: item_id\n"
            + "            foreign-key: nonexistent\n")
            + DatabaseFooter;
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*unknown foreign-key target*");
    }

    [Fact]
    public void ParseText_StringForeignKeysToMultiPkTarget_Throws() {
        var yaml = (FkValid
            .Replace(
                "      - table: main.items\n"
                + "        name: items\n"
                + "        fields:\n"
                + "          - name: id\n"
                + "            column: id\n"
                + "            is-primary: true\n",
                "      - table: main.items\n"
                + "        name: items\n"
                + "        fields:\n"
                + "          - name: id\n"
                + "            column: id\n"
                + "            is-primary: true\n"
                + "          - name: sku\n"
                + "            column: sku\n"
                + "            is-primary: true\n")
            + "          - name: item\n"
            + "            column: item_id\n"
            + "            foreign-key: items\n")
            + DatabaseFooter;
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*does not have a single primary key*");
    }

    [Fact]
    public void ParseText_ObjectForeignKeyWithColumn_Throws() {
        var yaml = (FkValid
            + "          - name: item\n"
            + "            column: item_id\n"
            + "            foreign-key:\n"
            + "              table-name: items\n"
            + "              relation:\n"
            + "                from: [id]\n"
            + "                to: [item_id]\n")
            + DatabaseFooter;
        var action = () => Parse(yaml);
        action.Should().Throw<YamlbaothException>()
            .WithMessage("*cannot have both*");
    }

    private const string DatabaseFooter =
        "database:\n"
        + "  provider: sqlite\n"
        + "  connection-string: \"Data Source=test.db\"\n"
        + "  strategy: InMemoryMerge\n";
}
