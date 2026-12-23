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

using System.Text;

namespace RevitLookup.Abstractions.Relationships;

/// <summary>
///     Describes elements and their relations as text for an AI assistant.
/// </summary>
/// <remarks>The text names every element by its id, which the tools of an assistant accept.</remarks>
public static class RelationshipDescription
{
    /// <summary>The number of elements listed for one group.</summary>
    public const int MaxElements = 50;

    /// <summary>
    ///     Describes the central element of the graph with everything directly related to it.
    /// </summary>
    /// <param name="graph">The graph to describe.</param>
    /// <returns>The description.</returns>
    [Pure]
    public static string Describe(RelationshipGraph graph)
    {
        var builder = new StringBuilder();
        builder.Append("Revit element: ").AppendLine(Describe(graph.Root));

        AppendGroups(builder, graph, "Depends on", RelationshipDirection.DependsOn);
        AppendGroups(builder, graph, "Joined with", RelationshipDirection.Mutual);
        AppendGroups(builder, graph, "Elements that depend on it", RelationshipDirection.Affects);

        return builder.ToString();
    }

    /// <summary>
    ///     Describes related elements of the graph.
    /// </summary>
    /// <param name="graph">The graph that holds the elements.</param>
    /// <param name="nodes">The related elements.</param>
    /// <param name="relation">The relation of the elements to the central element.</param>
    /// <returns>The description.</returns>
    [Pure]
    public static string Describe(RelationshipGraph graph, IReadOnlyList<RelationshipNode> nodes, string relation)
    {
        var builder = new StringBuilder();
        builder.Append(nodes.Count == 1 ? "Revit element: " : $"{nodes.Count} Revit elements: ").AppendLine(DescribeAll(nodes));
        builder.Append("Relation to ").Append(Describe(graph.Root)).Append(": ").AppendLine(relation);

        return builder.ToString();
    }

    private static void AppendGroups(StringBuilder builder, RelationshipGraph graph, string title, RelationshipDirection direction)
    {
        // Elements Revit keeps for itself cannot be edited, so they only distract the assistant
        var groups = graph.Groups
            .Where(group => group.Direction == direction)
            .Where(static group => group.Nodes.Any(static node => node.Kind != RelationshipNodeKind.Internal))
            .ToArray();

        if (groups.Length == 0)
        {
            return;
        }

        builder.Append(title).AppendLine(":");
        foreach (var group in groups)
        {
            builder.Append("- ").Append(group.Relation).Append(" (").Append(group.Nodes.Count).Append("): ").AppendLine(DescribeAll(group.Nodes));
        }
    }

    private static string DescribeAll(IReadOnlyList<RelationshipNode> nodes)
    {
        var text = string.Join("; ", nodes.Take(MaxElements).Select(Describe));
        return nodes.Count > MaxElements ? $"{text}; and {nodes.Count - MaxElements} more not listed" : text;
    }

    private static string Describe(RelationshipNode node)
    {
        return $"{node.Category} \"{node.Title}\" (ID {node.Id})";
    }
}
