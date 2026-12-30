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

using RevitLookup.Abstractions.Relationships;

namespace RevitLookup.UI.Framework.Views.Relationships;

/// <summary>
///     Specifies what a box of the relationship graph represents.
/// </summary>
public enum RelationshipBoxKind
{
    /// <summary>
    ///     The central element.
    /// </summary>
    Root,

    /// <summary>
    ///     A single related element, or several related elements of one category.
    /// </summary>
    Group,

    /// <summary>
    ///     An element of an expanded group.
    /// </summary>
    Child,

    /// <summary>
    ///     The number of elements an expanded group does not list.
    /// </summary>
    Overflow
}

/// <summary>
///     Represents a positioned box of the relationship graph.
/// </summary>
public sealed record RelationshipBox
{
    /// <summary>Gets the identifier that is stable between layouts of the same graph.</summary>
    public required string Id { get; init; }

    /// <summary>Gets what the box represents.</summary>
    public required RelationshipBoxKind Kind { get; init; }

    /// <summary>Gets the first line of the box.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the second line of the box.</summary>
    public required string Subtitle { get; init; }

    /// <summary>Gets the description of the box in the details panel.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the API member that reported the relation.</summary>
    public required string ApiSource { get; init; }

    /// <summary>Gets the elements the box represents, with their names and ids.</summary>
    public required IReadOnlyList<RelationshipNode> Nodes { get; init; }

    /// <summary>Gets the relation to the central element.</summary>
    public required string Relation { get; init; }

    /// <summary>Gets the underlying elements the box represents.</summary>
    public IReadOnlyList<object> Elements => Nodes.Select(static node => node.Element).ToArray();

    /// <summary>Gets a value indicating whether the box can be expanded into its elements.</summary>
    public bool IsExpandable { get; init; }

    /// <summary>Gets a value indicating whether an element of the box takes part in a broken relation.</summary>
    public bool HasIssue { get; init; }

    /// <summary>Gets the label of the expand button.</summary>
    public string ExpandLabel { get; init; } = string.Empty;

    /// <summary>Gets the horizontal position.</summary>
    public required double X { get; init; }

    /// <summary>Gets the vertical position.</summary>
    public required double Y { get; init; }

    /// <summary>Gets the width.</summary>
    public required double Width { get; init; }

    /// <summary>Gets the height.</summary>
    public required double Height { get; init; }
}

/// <summary>
///     Represents a line between two boxes of the relationship graph.
/// </summary>
/// <param name="Data">The path markup.</param>
/// <param name="IsDashed">Whether the relation has no direction.</param>
public sealed record RelationshipConnector(string Data, bool IsDashed);

/// <summary>
///     Arranges a <see cref="RelationshipGraph" /> into three columns: what the element depends on, the element itself, and what it affects.
/// </summary>
/// <remarks>The same graph always produces the same picture.</remarks>
public sealed class RelationshipGraphLayout
{
    /// <summary>The number of elements an expanded group lists. A level can own tens of thousands of elements.</summary>
    public const int MaxChildren = 30;

    private const double Margin = 16;
    private const double BoxWidth = 210;
    private const double BoxHeight = 52;
    private const double ColumnGap = 76;
    private const double RowGap = 16;
    private const double ChildHeight = 28;
    private const double ChildGap = 4;
    private const double ChildIndent = 20;
    private const double LeftColumn = Margin;
    private const double CenterColumn = LeftColumn + BoxWidth + ColumnGap;
    private const double RightColumn = CenterColumn + BoxWidth + ColumnGap;

    private readonly List<RelationshipBox> _boxes = [];
    private readonly List<RelationshipConnector> _connectors = [];
    private readonly HashSet<string> _issueKeys;

    private RelationshipGraphLayout(RelationshipGraph graph)
    {
        _issueKeys = new HashSet<string>(graph.Issues.SelectMany(static issue => issue.Nodes).Select(static node => node.Key), StringComparer.Ordinal);
    }

    /// <summary>Gets the positioned boxes.</summary>
    public IReadOnlyList<RelationshipBox> Boxes => _boxes;

    /// <summary>Gets the lines between the boxes.</summary>
    public IReadOnlyList<RelationshipConnector> Connectors => _connectors;

    /// <summary>Gets the width of the whole graph.</summary>
    public double Width { get; private set; }

    /// <summary>Gets the height of the whole graph.</summary>
    public double Height { get; private set; }

    /// <summary>
    ///     Arranges the graph.
    /// </summary>
    /// <param name="graph">The graph to arrange.</param>
    /// <param name="expandedGroups">The identifiers of the expanded groups.</param>
    /// <returns>The arranged graph.</returns>
    [Pure]
    public static RelationshipGraphLayout Arrange(RelationshipGraph graph, ISet<string> expandedGroups)
    {
        var layout = new RelationshipGraphLayout(graph);
        var root = new RelationshipBox
        {
            Id = "root",
            Kind = RelationshipBoxKind.Root,
            Title = graph.Root.Title,
            Subtitle = graph.Root.Category,
            Description = $"{graph.Root.Category}, ID {graph.Root.Id}",
            ApiSource = string.Empty,
            Nodes = [graph.Root],
            Relation = string.Empty,
            HasIssue = graph.Issues.Count > 0,
            X = CenterColumn,
            Y = Margin,
            Width = BoxWidth,
            Height = BoxHeight
        };

        layout._boxes.Add(root);

        var leftBottom = layout.AddColumn(graph, RelationshipDirection.DependsOn, LeftColumn, Margin, expandedGroups);
        var rightBottom = layout.AddColumn(graph, RelationshipDirection.Affects, RightColumn, Margin, expandedGroups);
        var centerBottom = layout.AddColumn(graph, RelationshipDirection.Mutual, CenterColumn, Margin + BoxHeight + RowGap * 3, expandedGroups);

        layout.Width = RightColumn + BoxWidth + Margin;
        layout.Height = Math.Max(root.Y + BoxHeight, Math.Max(centerBottom, Math.Max(leftBottom, rightBottom))) + Margin;
        return layout;
    }

    private double AddColumn(RelationshipGraph graph, RelationshipDirection direction, double x, double top, ISet<string> expandedGroups)
    {
        var y = top;
        var bottom = top;
        var previousBottom = Margin + BoxHeight;

        foreach (var group in graph.Groups.Where(group => group.Direction == direction))
        {
            var isExpanded = group.Nodes.Count > 1 && expandedGroups.Contains(group.Id);
            _boxes.Add(CreateGroupBox(group, isExpanded, x, y));

            _connectors.Add(direction switch
            {
                RelationshipDirection.DependsOn => CreateArrow(CenterColumn, Margin + BoxHeight / 2, x + BoxWidth, y + BoxHeight / 2),
                RelationshipDirection.Affects => CreateArrow(CenterColumn + BoxWidth, Margin + BoxHeight / 2, x, y + BoxHeight / 2),
                _ => new RelationshipConnector(FormattableString.Invariant($"M{x + BoxWidth / 2},{previousBottom} L{x + BoxWidth / 2},{y}"), true)
            });

            bottom = y + BoxHeight;
            if (isExpanded)
            {
                bottom = AddChildren(group, x, bottom);
            }

            previousBottom = bottom;
            y = bottom + RowGap;
        }

        return bottom;
    }

    private double AddChildren(RelationshipGroup group, double x, double y)
    {
        var hidden = Math.Max(0, group.Nodes.Count - MaxChildren);
        foreach (var node in group.Nodes.Take(MaxChildren))
        {
            y += ChildGap;
            _boxes.Add(CreateChildBox($"{group.Id}|{node.Key}", RelationshipBoxKind.Child, $"{node.Title} [{node.Id}]", $"{group.Category}, ID {node.Id}. {group.Relation}", group, [node], x, y));
            y += ChildHeight;
        }

        if (hidden > 0)
        {
            y += ChildGap;
            _boxes.Add(CreateChildBox($"{group.Id}|overflow", RelationshipBoxKind.Overflow, $"+{hidden} more", "Snoop the group to list every element", group, [], x, y));
            y += ChildHeight;
        }

        return y;
    }

    private RelationshipBox CreateGroupBox(RelationshipGroup group, bool isExpanded, double x, double y)
    {
        var isSingle = group.Nodes.Count == 1;
        return new RelationshipBox
        {
            Id = group.Id,
            Kind = RelationshipBoxKind.Group,
            Title = isSingle ? group.Nodes[0].Title : $"{group.Category} ({group.Nodes.Count})",
            Subtitle = isSingle ? $"{group.Relation}, {group.Category}" : group.Relation,
            Description = isSingle
                ? $"{group.Category}, ID {group.Nodes[0].Id}. {group.Relation}"
                : $"{group.Nodes.Count} elements. {group.Relation}",
            ApiSource = group.ApiSource,
            Nodes = group.Nodes,
            Relation = group.Relation,
            HasIssue = HasIssue(group.Nodes),
            IsExpandable = !isSingle,
            ExpandLabel = isExpanded ? "\u2212" : "+",
            X = x,
            Y = y,
            Width = BoxWidth,
            Height = BoxHeight
        };
    }

    private RelationshipBox CreateChildBox(
        string id,
        RelationshipBoxKind kind,
        string title,
        string description,
        RelationshipGroup group,
        IReadOnlyList<RelationshipNode> nodes,
        double x,
        double y)
    {
        return new RelationshipBox
        {
            Id = id,
            Kind = kind,
            Title = title,
            Subtitle = string.Empty,
            Description = description,
            ApiSource = group.ApiSource,
            Nodes = nodes,
            Relation = group.Relation,
            HasIssue = HasIssue(kind == RelationshipBoxKind.Overflow ? group.Nodes.Skip(MaxChildren) : nodes),
            X = x + ChildIndent,
            Y = y,
            Width = BoxWidth - ChildIndent,
            Height = ChildHeight
        };
    }

    private bool HasIssue(IEnumerable<RelationshipNode> nodes)
    {
        return _issueKeys.Count > 0 && nodes.Any(node => _issueKeys.Contains(node.Key));
    }

    private static RelationshipConnector CreateArrow(double startX, double startY, double endX, double endY)
    {
        var middle = (startX + endX) / 2;
        var back = endX > startX ? endX - 6 : endX + 6;

        // Path markup is culture-invariant
        return new RelationshipConnector(
            FormattableString.Invariant($"M{startX},{startY} C{middle},{startY} {middle},{endY} {endX},{endY} M{back},{endY - 4} L{endX},{endY} L{back},{endY + 4}"),
            false);
    }
}
