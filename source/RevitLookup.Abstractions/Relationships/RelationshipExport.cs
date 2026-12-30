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

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace RevitLookup.Abstractions.Relationships;

/// <summary>
///     Specifies the file format of an exported graph.
/// </summary>
public enum RelationshipExportFormat
{
    /// <summary>
    ///     JSON, for scripts and checks.
    /// </summary>
    Json,

    /// <summary>
    ///     GraphML, for graph editors such as yEd and Gephi.
    /// </summary>
    GraphMl
}

/// <summary>
///     Represents what an export needs besides the graph itself.
/// </summary>
/// <param name="Document">The title of the model.</param>
/// <param name="RevitVersion">The Revit version that holds the model.</param>
/// <param name="IfcGuids">The IFC identifiers by <see cref="RelationshipNode.Key" />. Elements without one are absent.</param>
public sealed record RelationshipExportContext(string Document, string RevitVersion, IReadOnlyDictionary<string, string> IfcGuids);

/// <summary>
///     Writes a <see cref="RelationshipGraph" /> as text for other tools.
/// </summary>
/// <remarks>
///     Every edge points from the dependent element to the element it depends on. Mutual relations have no direction.
///     GraphML marks them instead of using undirected edges, because common readers reject a graph that mixes both.
///     Increase <see cref="SchemaVersion" /> when a change breaks the readers of the format.
/// </remarks>
public static class RelationshipExport
{
    /// <summary>The version of the exported structure.</summary>
    public const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // The file is never embedded in HTML, so names in any language stay readable
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    ///     Writes the graph in the format.
    /// </summary>
    /// <param name="graph">The graph to write.</param>
    /// <param name="context">The model the graph comes from.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="exportedAt">The time of the export.</param>
    /// <returns>The content of the file.</returns>
    [Pure]
    public static string Write(RelationshipGraph graph, RelationshipExportContext context, RelationshipExportFormat format, DateTimeOffset exportedAt)
    {
        var file = CreateFile(graph, context, exportedAt);
        return format switch
        {
            RelationshipExportFormat.Json => JsonSerializer.Serialize(file, JsonOptions),
            RelationshipExportFormat.GraphMl => WriteGraphMl(file),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
        };
    }

    private static ExportedFile CreateFile(RelationshipGraph graph, RelationshipExportContext context, DateTimeOffset exportedAt)
    {
        var nodes = graph.Groups
            .SelectMany(static group => group.Nodes)
            .Concat(graph.Issues.SelectMany(static issue => issue.Nodes))
            .Prepend(graph.Root)
            .GroupBy(static node => node.Key, StringComparer.Ordinal)
            .Select(static group => group.First())
            .Select(node => new ExportedNode(
                node.Key,
                context.IfcGuids.TryGetValue(node.Key, out var ifcGuid) ? ifcGuid : null,
                node.Id,
                node.Category,
                node.Title,
                node.Kind.ToString()))
            .ToArray();

        var edges = graph.Groups
            .SelectMany(group => group.Nodes.Select(node =>
            {
                var isOutgoing = group.Direction != RelationshipDirection.Affects;
                return new ExportedEdge(
                    isOutgoing ? graph.Root.Key : node.Key,
                    isOutgoing ? node.Key : graph.Root.Key,
                    group.Relation,
                    group.ApiSource,
                    group.Direction != RelationshipDirection.Mutual);
            }))
            .ToArray();

        var issues = graph.Issues
            .Select(static issue => new ExportedIssue(issue.Message, issue.ApiSource, issue.Nodes.Select(static node => node.Key).ToArray()))
            .ToArray();

        return new ExportedFile(
            SchemaVersion,
            "LookGraph",
            exportedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture),
            context.Document,
            context.RevitVersion,
            graph.Root.Key,
            nodes,
            edges,
            issues,
            graph.FailedSources);
    }

    private static string WriteGraphMl(ExportedFile file)
    {
        XNamespace ns = "http://graphml.graphdrawing.org/xmlns";

        var graph = new XElement(ns + "graph",
            new XAttribute("id", "relationships"),
            new XAttribute("edgedefault", "directed"),
            Data("schemaVersion", file.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            Data("exportedAt", file.ExportedAt),
            Data("document", file.Document),
            Data("revitVersion", file.RevitVersion),
            Data("root", file.Root),
            file.FailedSources.Count == 0 ? null : Data("failedSources", string.Join("\n", file.FailedSources)));

        foreach (var node in file.Nodes)
        {
            var issues = file.Issues
                .Where(issue => node.UniqueId == file.Root || issue.Elements.Contains(node.UniqueId))
                .Select(static issue => issue.Message)
                .Distinct()
                .ToArray();

            graph.Add(new XElement(ns + "node",
                new XAttribute("id", Clean(node.UniqueId)),
                Data("label", node.Name),
                Data("uniqueId", node.UniqueId),
                node.IfcGuid is null ? null : Data("ifcGuid", node.IfcGuid),
                Data("elementId", node.ElementId),
                Data("category", node.Category),
                Data("kind", node.Kind),
                issues.Length == 0 ? null : Data("issues", string.Join("\n", issues))));
        }

        foreach (var edge in file.Edges)
        {
            graph.Add(new XElement(ns + "edge",
                new XAttribute("source", Clean(edge.From)),
                new XAttribute("target", Clean(edge.To)),
                Data("relation", edge.Relation),
                Data("mutual", edge.Directed ? "false" : "true"),
                Data("source", edge.Source)));
        }

        var root = new XElement(ns + "graphml",
            Keys("graph", "schemaVersion", "exportedAt", "document", "revitVersion", "root", "failedSources"),
            Keys("node", "label", "uniqueId", "ifcGuid", "elementId", "category", "kind", "issues"),
            Keys("edge", "relation", "mutual", "source"),
            graph);

        return $"<?xml version=\"1.0\" encoding=\"utf-8\"?>{Environment.NewLine}{root}";

        XElement Data(string key, string value)
        {
            return new XElement(ns + "data", new XAttribute("key", key), Clean(value));
        }

        IEnumerable<XElement> Keys(string scope, params string[] names)
        {
            return names.Select(name => new XElement(ns + "key",
                new XAttribute("id", name),
                new XAttribute("for", scope),
                new XAttribute("attr.name", name),
                new XAttribute("attr.type", "string")));
        }
    }

    private static string Clean(string value)
    {
        // Revit names can hold control characters that XML forbids
        return new string(value.Where(static character => XmlConvert.IsXmlChar(character) || char.IsSurrogate(character)).ToArray());
    }

    private sealed record ExportedFile(
        int SchemaVersion,
        string Generator,
        string ExportedAt,
        string Document,
        string RevitVersion,
        string Root,
        IReadOnlyList<ExportedNode> Nodes,
        IReadOnlyList<ExportedEdge> Edges,
        IReadOnlyList<ExportedIssue> Issues,
        IReadOnlyList<string> FailedSources);

    private sealed record ExportedNode(string UniqueId, string? IfcGuid, string ElementId, string Category, string Name, string Kind);

    private sealed record ExportedEdge(string From, string To, string Relation, string Source, bool Directed);

    private sealed record ExportedIssue(string Message, string Source, IReadOnlyList<string> Elements);
}
