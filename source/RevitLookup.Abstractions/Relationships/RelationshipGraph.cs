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

namespace RevitLookup.Abstractions.Relationships;

/// <summary>
///     Specifies how a related element relates to the element at the center of the graph.
/// </summary>
public enum RelationshipDirection
{
    /// <summary>
    ///     The central element depends on the related element.
    /// </summary>
    DependsOn,

    /// <summary>
    ///     The related element depends on, or is contained by, the central element.
    /// </summary>
    Affects,

    /// <summary>
    ///     Neither element owns the other.
    /// </summary>
    Mutual
}

/// <summary>
///     Specifies what an element is, in the order the graph lists it.
/// </summary>
public enum RelationshipNodeKind
{
    /// <summary>
    ///     A model element.
    /// </summary>
    Model,

    /// <summary>
    ///     A view, sheet, or viewport.
    /// </summary>
    View,

    /// <summary>
    ///     An annotation.
    /// </summary>
    Annotation,

    /// <summary>
    ///     An element with a category that is neither model nor annotation.
    /// </summary>
    Other,

    /// <summary>
    ///     An element Revit keeps for itself.
    /// </summary>
    Internal
}

/// <summary>
///     Represents an element shown in the relationship graph.
/// </summary>
/// <param name="Element">The underlying element. Opaque to the UI layers.</param>
/// <param name="Key">The identifier that is unique within the document.</param>
/// <param name="Title">The display name.</param>
/// <param name="Category">The plural category name used for grouping.</param>
/// <param name="Id">The element id display text.</param>
/// <param name="Kind">What the element is.</param>
public sealed record RelationshipNode(
    object Element,
    string Key,
    string Title,
    string Category,
    string Id,
    RelationshipNodeKind Kind = RelationshipNodeKind.Model);

/// <summary>
///     Represents a relation between the central element and another element.
/// </summary>
/// <param name="Target">The related element.</param>
/// <param name="Relation">The name of the relation.</param>
/// <param name="ApiSource">The API member that reported the relation.</param>
/// <param name="Direction">The direction of the relation.</param>
public sealed record RelationshipLink(RelationshipNode Target, string Relation, string ApiSource, RelationshipDirection Direction);

/// <summary>
///     Represents the elements of one category that share the same relation to the central element.
/// </summary>
/// <param name="Id">The identifier that is stable between rebuilds of the same graph.</param>
/// <param name="Category">The category shared by the elements.</param>
/// <param name="Relation">The name of the relation.</param>
/// <param name="ApiSource">The API member that reported the relation.</param>
/// <param name="Direction">The direction of the relation.</param>
/// <param name="Nodes">The related elements.</param>
public sealed record RelationshipGroup(
    string Id,
    string Category,
    string Relation,
    string ApiSource,
    RelationshipDirection Direction,
    IReadOnlyList<RelationshipNode> Nodes);

/// <summary>
///     Represents a problem of the central element: a Revit warning or a broken relation.
/// </summary>
/// <param name="Message">What is wrong.</param>
/// <param name="ApiSource">The API member that reported the problem.</param>
/// <param name="Nodes">The other elements involved. They are not necessarily part of the graph.</param>
public sealed record RelationshipIssue(string Message, string ApiSource, IReadOnlyList<RelationshipNode> Nodes);

/// <summary>
///     Represents an element together with everything directly related to it.
/// </summary>
/// <param name="Root">The central element.</param>
/// <param name="Groups">The related elements, grouped by relation and category.</param>
/// <param name="FailedSources">The API members that failed, so that a missing relation is not mistaken for an absent one.</param>
/// <param name="Issues">The Revit warnings and broken relations of the central element.</param>
public sealed record RelationshipGraph(
    RelationshipNode Root,
    IReadOnlyList<RelationshipGroup> Groups,
    IReadOnlyList<string> FailedSources,
    IReadOnlyList<RelationshipIssue> Issues)
{
    private const string InternalCategory = "Internal elements";

    /// <summary>
    ///     Creates a graph from raw relations.
    /// </summary>
    /// <remarks>
    ///     An element reported by several API members is kept once, under the first relation in <paramref name="links" />.
    ///     Pass specific relations before generic ones.
    ///     Dependencies keep the order of <paramref name="links" />. Everything else is ordered by <see cref="RelationshipNodeKind" />.
    /// </remarks>
    /// <param name="root">The central element.</param>
    /// <param name="links">The relations, ordered from the most specific to the most generic.</param>
    /// <param name="failedSources">The API members that failed.</param>
    /// <param name="issues">The Revit warnings and broken relations of the central element.</param>
    /// <returns>The graph.</returns>
    [Pure]
    public static RelationshipGraph Create(
        RelationshipNode root,
        IEnumerable<RelationshipLink> links,
        IReadOnlyList<string>? failedSources = null,
        IReadOnlyList<RelationshipIssue>? issues = null)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal) { root.Key };
        var groups = links
            .Where(link => visited.Add(link.Target.Key))
            .GroupBy(static link => (link.Direction, link.Relation, link.ApiSource, Category: GetGroupCategory(link.Target)))
            .OrderBy(static group => group.Key.Direction == RelationshipDirection.DependsOn ? RelationshipNodeKind.Model : group.Min(static link => link.Target.Kind))
            .Select(static group => new RelationshipGroup(
                $"{group.Key.Direction}|{group.Key.Relation}|{group.Key.ApiSource}|{group.Key.Category}",
                group.Key.Category,
                group.Key.Relation,
                group.Key.ApiSource,
                group.Key.Direction,
                group.Select(static link => link.Target).ToArray()))
            .ToArray();

        return new RelationshipGraph(root, groups, failedSources ?? [], issues ?? []);
    }

    private static string GetGroupCategory(RelationshipNode node)
    {
        return node.Kind == RelationshipNodeKind.Internal ? InternalCategory : node.Category;
    }
}
