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
