// Copyright (c) Lookup Foundation and Contributors
//
// Permission to use, copy, modify, and distribute this software in
// object code form for any purpose and without fee is hereby granted,
// provided that the above copyright notice appears in all copies and
// that both that copyright notice and the limited warranty and
// restricted rights notice below appear in all supporting
// documentation.
//
// THIS PROGRAM IS PROVIDED "AS IS" AND WITH ALL FAULTS.
// NO IMPLIED WARRANTY OF MERCHANTABILITY OR FITNESS FOR A PARTICULAR USE IS PROVIDED.
// THERE IS NO GUARANTEE THAT THE OPERATION OF THE PROGRAM WILL BE
// UNINTERRUPTED OR ERROR FREE.

using RevitLookup.Abstractions.Presentation;
using RevitLookup.Abstractions.Relationships;

namespace RevitLookup.UI.Playground.Mocks.Relationships;

/// <summary>
///     Represents a Playground mock of <see cref="IRelationshipService" /> that explores a small sample building without Revit.
/// </summary>
/// <param name="notificationService">The service used to report the actions that need a model.</param>
public sealed class MockRelationshipService(INotificationService notificationService) : IRelationshipService
{
    private static readonly RelationshipNode Wall = CreateNode("Generic - 200mm", "Walls", 345120);
    private static readonly RelationshipNode WallType = CreateNode("Generic - 200mm (type)", "Wall types", 398);
    private static readonly RelationshipNode Level = CreateNode("Level 1", "Levels", 311);
    private static readonly RelationshipNode[] Doors = CreateNodes("Single-Flush", "Doors", 345201, 3);

    private static readonly RelationshipLink[] Links =
    [
        .. CreateLinks(CreateNodes("Element", "Element", 345601, 3, RelationshipNodeKind.Internal), "Dependent", "Element.GetDependentElements", RelationshipDirection.Affects),
        new(WallType, "Type", "Element.GetTypeId", RelationshipDirection.DependsOn),
        new(Level, "Level", "Element.LevelId", RelationshipDirection.DependsOn),
        .. CreateLinks(CreateNodes("Generic - 200mm", "Walls", 345131, 2), "Joined at end", "LocationCurve.ElementsAtJoin", RelationshipDirection.Mutual),
        .. CreateLinks(Doors, "Insert", "HostObject.FindInserts", RelationshipDirection.Affects),
        .. CreateLinks(CreateNodes("Fixed", "Windows", 345301, 2), "Insert", "HostObject.FindInserts", RelationshipDirection.Affects),
        .. CreateLinks(CreateNodes("Door Tag", "Door Tags", 345401, 48, RelationshipNodeKind.Annotation), "Dependent", "Element.GetDependentElements", RelationshipDirection.Affects),
        .. CreateLinks(CreateNodes("Linear", "Dimensions", 345501, 2, RelationshipNodeKind.Annotation), "Dependent", "Element.GetDependentElements", RelationshipDirection.Affects)
    ];

    private static readonly RelationshipIssue[] Issues =
    [
        new("Highlighted elements are joined but do not intersect.", "Document.GetWarnings", [Links.First(static link => link.Relation == "Joined at end").Target]),
        new("Same IFC GUID as element 345131, which can happen when an element is copied. An IFC export gives it to one of them only.", "BuiltInParameter.IFC_GUID", [Links.First(static link => link.Relation == "Joined at end").Target])
    ];

    /// <summary>
    ///     Gets the element the Playground opens the graph with.
    /// </summary>
    public static object SampleElement => Wall.Element;

    /// <inheritdoc />
    public Task<RelationshipGraph> ExploreAsync(object element)
    {
        if (element.Equals(Wall.Element))
        {
            return Task.FromResult(RelationshipGraph.Create(Wall, Links, issues: Issues));
        }

        var root = Links.First(link => link.Target.Element.Equals(element));
        var direction = root.Direction switch
        {
            RelationshipDirection.DependsOn => RelationshipDirection.Affects,
            RelationshipDirection.Affects => RelationshipDirection.DependsOn,
            _ => RelationshipDirection.Mutual
        };

        return Task.FromResult(RelationshipGraph.Create(root.Target, [root with { Target = Wall, Direction = direction }], ["Sample.FailedMember"]));
    }

    /// <inheritdoc />
    public Task<RelationshipExportContext> PrepareExportAsync(RelationshipGraph graph)
    {
        var ifcGuids = new Dictionary<string, string> { [graph.Root.Key] = IfcGuid.Encode(Guid.Empty) };
        return Task.FromResult(new RelationshipExportContext("Sample building", "2027", ifcGuids));
    }

    /// <inheritdoc />
    public Task SelectAsync(IReadOnlyList<object> elements)
    {
        notificationService.ShowSuccess("Select", $"{elements.Count} elements");
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShowAsync(IReadOnlyList<object> elements)
    {
        notificationService.ShowSuccess("Show in model", $"{elements.Count} elements");
        return Task.CompletedTask;
    }

    private static IEnumerable<RelationshipLink> CreateLinks(IEnumerable<RelationshipNode> nodes, string relation, string apiSource, RelationshipDirection direction)
    {
        return nodes.Select(node => new RelationshipLink(node, relation, apiSource, direction));
    }

    private static RelationshipNode[] CreateNodes(string title, string category, int firstId, int count, RelationshipNodeKind kind = RelationshipNodeKind.Model)
    {
        return Enumerable.Range(firstId, count).Select(id => CreateNode(title, category, id, kind)).ToArray();
    }

    private static RelationshipNode CreateNode(string title, string category, int id, RelationshipNodeKind kind = RelationshipNodeKind.Model)
    {
        return new RelationshipNode($"{category} {id}", id.ToString(), title, category, id.ToString(), kind);
    }
}
