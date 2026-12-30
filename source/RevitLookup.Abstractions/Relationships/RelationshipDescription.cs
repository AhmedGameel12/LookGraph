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

    private const string Header = "Revit elements of the open model, from LookGraph. Every ID is a Revit element ID.";

    /// <summary>
    ///     Describes the central element of the graph with everything directly related to it.
    /// </summary>
    /// <param name="graph">The graph to describe.</param>
    /// <returns>The description.</returns>
    [Pure]
    public static string Describe(RelationshipGraph graph)
    {
        var builder = new StringBuilder();
        builder.AppendLine(Header);

        AppendTitle(builder, "ELEMENT");
        builder.AppendLine(Describe(graph.Root));

        AppendIssues(builder, graph.Issues);
        AppendGroups(builder, graph, "THIS ELEMENT DEPENDS ON", RelationshipDirection.DependsOn);
        AppendGroups(builder, graph, "JOINED WITH THIS ELEMENT", RelationshipDirection.Mutual);
        AppendGroups(builder, graph, "DEPENDS ON THIS ELEMENT", RelationshipDirection.Affects);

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
        builder.AppendLine(Header);

        AppendTitle(builder, nodes.Count == 1 ? "ELEMENT" : $"ELEMENTS ({nodes.Count})");
        AppendNodes(builder, nodes, string.Empty);

        AppendTitle(builder, "RELATED TO");
        builder.Append("- ").Append(relation).Append(": ").AppendLine(Describe(graph.Root));

        return builder.ToString();
    }

    private static void AppendIssues(StringBuilder builder, IReadOnlyList<RelationshipIssue> issues)
    {
        if (issues.Count == 0)
        {
            return;
        }

        AppendTitle(builder, "BROKEN RELATIONS");
        foreach (var issue in issues)
        {
            builder.Append("- ").AppendLine(issue.Message);
            foreach (var node in issue.Nodes.Take(MaxElements))
            {
                builder.Append("  - with ").AppendLine(Describe(node));
            }

            if (issue.Nodes.Count > MaxElements)
            {
                builder.AppendLine($"  - with {issue.Nodes.Count - MaxElements} more elements not listed");
            }
        }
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

        AppendTitle(builder, title);
        foreach (var group in groups)
        {
            AppendNodes(builder, group.Nodes, $"{group.Relation}: ");
        }
    }

    private static void AppendTitle(StringBuilder builder, string title)
    {
        builder.AppendLine().AppendLine(title);
    }

    private static void AppendNodes(StringBuilder builder, IReadOnlyList<RelationshipNode> nodes, string prefix)
    {
        foreach (var node in nodes.Take(MaxElements))
        {
            builder.Append("- ").Append(prefix).AppendLine(Describe(node));
        }

        if (nodes.Count > MaxElements)
        {
            builder.Append("- ").Append(prefix).AppendLine($"{nodes.Count - MaxElements} more {nodes[0].Category} not listed");
        }
    }

    private static string Describe(RelationshipNode node)
    {
        return $"{node.Category} \"{node.Title}\" (ID {node.Id})";
    }
}
