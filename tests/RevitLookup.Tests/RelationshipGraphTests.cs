using System.Text.Json;
using System.Xml.Linq;
using RevitLookup.Abstractions.Relationships;
using RevitLookup.UI.Framework.Views.Relationships;

namespace RevitLookup.Tests;

public sealed class RelationshipGraphTests
{
    private static readonly RelationshipNode Root = CreateNode("root", "Walls");

    [Test]
    public async Task Create_ElementReportedTwice_KeepsFirstRelation()
    {
        // Arrange
        var door = CreateNode("door", "Doors");

        // Act
        var graph = RelationshipGraph.Create(Root,
        [
            new RelationshipLink(door, "Insert", "FindInserts", RelationshipDirection.Affects),
            new RelationshipLink(door, "Dependent", "GetDependentElements", RelationshipDirection.Affects)
        ]);

        // Assert
        await Assert.That(graph.Groups.Count).IsEqualTo(1);
        await Assert.That(graph.Groups[0].Relation).IsEqualTo("Insert");
    }

    [Test]
    public async Task Create_RootReportedAsRelated_IsIgnored()
    {
        // Act
        var graph = RelationshipGraph.Create(Root, [new RelationshipLink(Root, "Joined at end", "ElementsAtJoin", RelationshipDirection.Mutual)]);

        // Assert
        await Assert.That(graph.Groups.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Create_MixedKinds_ListsModelFirstAndInternalLast()
    {
        // Arrange
        RelationshipLink[] links =
        [
            CreateDependent("a", "Element", RelationshipNodeKind.Internal),
            CreateDependent("b", "Tags", RelationshipNodeKind.Annotation),
            CreateDependent("c", "Views", RelationshipNodeKind.View),
            CreateDependent("d", "Sun Path", RelationshipNodeKind.Internal),
            CreateDependent("e", "Walls", RelationshipNodeKind.Model)
        ];

        // Act
        var graph = RelationshipGraph.Create(Root, links);

        // Assert
        var categories = string.Join(", ", graph.Groups.Select(group => group.Category));
        await Assert.That(categories).IsEqualTo("Walls, Views, Tags, Internal elements");
        await Assert.That(graph.Groups[3].Nodes.Count).IsEqualTo(2);
        return;

        static RelationshipLink CreateDependent(string key, string category, RelationshipNodeKind kind)
        {
            return new RelationshipLink(new RelationshipNode(key, key, key, category, key, kind), "Dependent", "GetDependentElements", RelationshipDirection.Affects);
        }
    }

    [Test]
    public async Task Arrange_LargeExpandedGroup_LimitsChildrenAndReportsRest()
    {
        // Arrange
        var graph = CreateGraph(1000);

        // Act
        var layout = RelationshipGraphLayout.Arrange(graph, new HashSet<string> { graph.Groups[0].Id });

        // Assert
        await Assert.That(layout.Boxes.Count(box => box.Kind == RelationshipBoxKind.Child)).IsEqualTo(RelationshipGraphLayout.MaxChildren);
        await Assert.That(layout.Boxes.Single(box => box.Kind == RelationshipBoxKind.Overflow).Title).IsEqualTo("+970 more");
    }

    [Test]
    public async Task Arrange_ChildrenWithSameName_ShowDistinctTitles()
    {
        // Arrange
        var links = Enumerable.Range(1, 3).Select(id =>
            new RelationshipLink(new RelationshipNode(id, $"key{id}", "Column Tag", "Tags", $"{id}"), "Dependent", "GetDependentElements", RelationshipDirection.Affects));

        var graph = RelationshipGraph.Create(Root, links);

        // Act
        var layout = RelationshipGraphLayout.Arrange(graph, new HashSet<string> { graph.Groups[0].Id });

        // Assert
        var titles = layout.Boxes.Where(box => box.Kind == RelationshipBoxKind.Child).Select(box => box.Title).ToArray();
        await Assert.That(titles.Distinct().Count()).IsEqualTo(3);
    }

    [Test]
    public async Task Arrange_AnyExpansion_BoxesStayInsideAndDoNotOverlap()
    {
        // Arrange
        var links = Enum.GetValues(typeof(RelationshipDirection))
            .Cast<RelationshipDirection>()
            .SelectMany(direction => Enumerable.Range(0, 12).Select(index =>
                new RelationshipLink(CreateNode($"{direction}{index}", $"Category {index % 3}"), "Relation", "Source", direction)));

        var graph = RelationshipGraph.Create(Root, links);

        // Act
        var layout = RelationshipGraphLayout.Arrange(graph, new HashSet<string>(graph.Groups.Select(group => group.Id)));

        // Assert
        var boxes = layout.Boxes;
        var overlaps = boxes.SelectMany((first, index) => boxes.Skip(index + 1).Where(second =>
            first.X < second.X + second.Width && second.X < first.X + first.Width &&
            first.Y < second.Y + second.Height && second.Y < first.Y + first.Height));

        await Assert.That(overlaps.Any()).IsFalse();
        await Assert.That(boxes.All(box => box.X >= 0 && box.Y >= 0 && box.X + box.Width <= layout.Width && box.Y + box.Height <= layout.Height)).IsTrue();
        await Assert.That(boxes.Select(box => box.Id).Distinct().Count()).IsEqualTo(boxes.Count);
    }

    [Test]
    public async Task Describe_Graph_ListsIdsAndSkipsInternalElements()
    {
        // Arrange
        var graph = RelationshipGraph.Create(new RelationshipNode("wall", "wall", "Concrete", "Walls", "586648"),
        [
            new RelationshipLink(new RelationshipNode(1, "level", "L1", "Levels", "329"), "Level", "LevelId", RelationshipDirection.DependsOn),
            new RelationshipLink(new RelationshipNode(2, "door", "Single", "Doors", "101"), "Insert", "FindInserts", RelationshipDirection.Affects),
            new RelationshipLink(new RelationshipNode(3, "inner", "Element", "Element", "999", RelationshipNodeKind.Internal), "Dependent", "GetDependentElements", RelationshipDirection.Affects)
        ]);

        // Act
        var description = RelationshipDescription.Describe(graph).Replace("\r\n", "\n");

        // Assert
        await Assert.That(description).IsEqualTo(
            "Revit elements of the open model, from LookGraph. Every ID is a Revit element ID.\n" +
            "\nELEMENT\nWalls \"Concrete\" (ID 586648)\n" +
            "\nTHIS ELEMENT DEPENDS ON\n- Level: Levels \"L1\" (ID 329)\n" +
            "\nDEPENDS ON THIS ELEMENT\n- Insert: Doors \"Single\" (ID 101)\n");
    }

    [Test]
    public async Task Describe_LargeGroup_SaysHowManyAreNotListed()
    {
        // Arrange
        var graph = CreateGraph(60);

        // Act
        var description = RelationshipDescription.Describe(graph, graph.Groups[0].Nodes, "Dependent");

        // Assert
        await Assert.That(description.Contains("ELEMENTS (60)")).IsTrue();
        await Assert.That(description.Contains("- 10 more Tags not listed")).IsTrue();
        await Assert.That(description.Contains("- Dependent: Walls \"root\" (ID root)")).IsTrue();
    }

    [Test]
    public async Task CreateName_CategoryWithInvalidCharacters_ReturnsValidFileName()
    {
        // Arrange
        RelationshipNode[] nodes = [new("a", "a", "Tag", "<Room: Separation/Lines>", "12"), new("b", "b", "Tag", "<Room: Separation/Lines>", "13")];

        // Act
        var name = RelationshipDragFile.CreateName(nodes);

        // Assert
        await Assert.That(name).IsEqualTo("_Room_ Separation_Lines_ (2) 12.txt");
    }

    [Test]
    public async Task Arrange_Issue_MarksRootAndInvolvedBoxesOnly()
    {
        // Arrange
        var graph = CreateGraphWithIssue();

        // Act
        var layout = RelationshipGraphLayout.Arrange(graph, new HashSet<string>());

        // Assert
        var marked = string.Join(", ", layout.Boxes.Where(box => box.HasIssue).Select(box => box.Title));
        await Assert.That(marked).IsEqualTo("root, joined");
    }

    [Test]
    public async Task Describe_Issue_ListsMessageAndInvolvedElements()
    {
        // Act
        var description = RelationshipDescription.Describe(CreateGraphWithIssue()).Replace("\r\n", "\n");

        // Assert
        await Assert.That(description.Contains("\nBROKEN RELATIONS\n- Not \"joined\" <&>\u0001\n  - with Walls \"joined\" (ID joined)\n")).IsTrue();
    }

    [Test]
    public async Task Write_Json_EdgesPointToDependency()
    {
        // Act
        var json = RelationshipExport.Write(CreateGraphWithIssue(), ExportContext, RelationshipExportFormat.Json, DateTimeOffset.FromUnixTimeSeconds(0));

        // Assert
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var edges = root.GetProperty("edges").EnumerateArray()
            .Select(edge => $"{edge.GetProperty("from")}>{edge.GetProperty("to")}:{edge.GetProperty("directed")}")
            .ToArray();

        await Assert.That(string.Join(", ", edges)).IsEqualTo("root>level:True, root>joined:False, door>root:True");
        await Assert.That(root.GetProperty("schemaVersion").GetInt32()).IsEqualTo(1);
        await Assert.That(root.GetProperty("exportedAt").GetString()).IsEqualTo("1970-01-01T00:00:00Z");
        await Assert.That(root.GetProperty("nodes")[0].GetProperty("ifcGuid").GetString()).IsEqualTo("0000000000000000000000");
        await Assert.That(root.GetProperty("nodes")[1].TryGetProperty("ifcGuid", out _)).IsFalse();
        await Assert.That(root.GetProperty("issues")[0].GetProperty("elements")[0].GetString()).IsEqualTo("joined");
    }

    [Test]
    public async Task Write_GraphMl_IsValidAndEveryEdgeHasItsNodes()
    {
        // Act
        var xml = XDocument.Parse(RelationshipExport.Write(CreateGraphWithIssue(), ExportContext, RelationshipExportFormat.GraphMl, DateTimeOffset.FromUnixTimeSeconds(0)));

        // Assert
        var ns = xml.Root!.Name.Namespace;
        var ids = xml.Descendants(ns + "node").Select(node => node.Attribute("id")!.Value).ToArray();
        var ends = xml.Descendants(ns + "edge").SelectMany(edge => new[] { edge.Attribute("source")!.Value, edge.Attribute("target")!.Value });
        var keys = xml.Descendants(ns + "key").Select(key => key.Attribute("id")!.Value).ToArray();

        await Assert.That(ids.Length).IsEqualTo(4);
        await Assert.That(ends.All(ids.Contains)).IsTrue();
        await Assert.That(keys.Distinct().Count()).IsEqualTo(keys.Length);
        await Assert.That(xml.Descendants(ns + "data").All(data => keys.Contains(data.Attribute("key")!.Value))).IsTrue();
        await Assert.That(xml.Descendants(ns + "data").Count(data => data.Attribute("key")!.Value == "mutual" && data.Value == "true")).IsEqualTo(1);
    }

    [Test]
    [Arguments("00000000-0000-0000-0000-000000000000", "0000000000000000000000")]
    [Arguments("ffffffff-ffff-ffff-ffff-ffffffffffff", "3$$$$$$$$$$$$$$$$$$$$$")]
    [Arguments("6f9619ff-8b86-d011-b42d-00c04fc964ff", "1lbXd$YuRG4RGj0C1FoMJ$")]
    public async Task Encode_Guid_MatchesIfcExporter(string guid, string expected)
    {
        // Act
        var encoded = IfcGuid.Encode(Guid.Parse(guid));

        // Assert
        await Assert.That(encoded).IsEqualTo(expected);
        await Assert.That(IfcGuid.IsValid(encoded)).IsTrue();
        await Assert.That(IfcGuid.IsValid(guid)).IsFalse();
    }

    private static readonly RelationshipExportContext ExportContext =
        new("Sample", "2027", new Dictionary<string, string> { ["root"] = "0000000000000000000000" });

    private static RelationshipGraph CreateGraphWithIssue()
    {
        var joined = CreateNode("joined", "Walls");
        return RelationshipGraph.Create(Root,
        [
            new RelationshipLink(CreateNode("level", "Levels"), "Level", "LevelId", RelationshipDirection.DependsOn),
            new RelationshipLink(joined, "Joined geometry", "GetJoinedElements", RelationshipDirection.Mutual),
            new RelationshipLink(CreateNode("door", "Doors"), "Insert", "FindInserts", RelationshipDirection.Affects)
        ], issues: [new RelationshipIssue("Not \"joined\" <&>\u0001", "GetWarnings", [joined])]);
    }

    private static RelationshipGraph CreateGraph(int count)
    {
        var links = Enumerable.Range(0, count)
            .Select(index => new RelationshipLink(CreateNode($"tag{index}", "Tags"), "Dependent", "GetDependentElements", RelationshipDirection.Affects));

        return RelationshipGraph.Create(Root, links);
    }

    private static RelationshipNode CreateNode(string key, string category)
    {
        return new RelationshipNode(key, key, key, category, key);
    }
}
