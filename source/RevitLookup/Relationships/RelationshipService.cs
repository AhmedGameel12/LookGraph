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

using Autodesk.Revit.UI;
using Nice3point.Revit.Toolkit.External;
using RevitLookup.Abstractions.Relationships;

namespace RevitLookup.Relationships;

/// <summary>
///     Provides the Revit implementation of <see cref="IRelationshipService" />.
/// </summary>
public sealed partial class RelationshipService : IRelationshipService
{
    /// <inheritdoc />
    public async Task<RelationshipGraph> ExploreAsync(object element)
    {
        return await CollectRelationshipsAsyncEvent.RaiseAsync((Element)element);
    }

    /// <inheritdoc />
    public async Task<RelationshipExportContext> PrepareExportAsync(RelationshipGraph graph)
    {
        return await ReadExportContextAsyncEvent.RaiseAsync(graph);
    }

    /// <inheritdoc />
    public async Task SelectAsync(IReadOnlyList<object> elements)
    {
        await SelectElementsAsyncEvent.RaiseAsync(elements);
    }

    /// <inheritdoc />
    public async Task ShowAsync(IReadOnlyList<object> elements)
    {
        await ShowElementsAsyncEvent.RaiseAsync(elements);
    }

    [ExternalEvent(AllowDirectInvocation = true)]
    private static RelationshipGraph CollectRelationships(Element element)
    {
        if (!element.IsValidObject)
        {
            throw new InvalidOperationException("The element no longer exists in the document");
        }

        return RelationshipCollector.Collect(element);
    }

    [ExternalEvent(AllowDirectInvocation = true)]
    private static RelationshipExportContext ReadExportContext(RelationshipGraph graph)
    {
        var root = (Element)graph.Root.Element;
        if (!root.IsValidObject)
        {
            throw new InvalidOperationException("The element no longer exists in the document");
        }

        // Views and the elements Revit keeps for itself never reach an IFC file
        var elements = graph.Groups
            .SelectMany(static group => group.Nodes)
            .Concat(graph.Issues.SelectMany(static issue => issue.Nodes))
            .Prepend(graph.Root)
            .Where(static node => node.Kind is not (RelationshipNodeKind.View or RelationshipNodeKind.Internal))
            .Select(static node => node.Element)
            .OfType<Element>()
            .Where(static element => element.IsValidObject);

        var ifcGuids = new Dictionary<string, string>(StringComparer.Ordinal);
        var overridden = new List<Element>();
        foreach (var element in elements)
        {
            var derived = DeriveIfcGuid(element);
            var ifcGuid = ReadStoredIfcGuid(element) ?? derived;
            ifcGuids[element.UniqueId] = ifcGuid;
            if (ifcGuid != derived)
            {
                overridden.Add(element);
            }
        }

        if (overridden.Count > 0)
        {
            var owners = FindIfcGuidOwners(root.Document, new HashSet<string>(overridden.Select(element => ifcGuids[element.UniqueId]), StringComparer.Ordinal));
            foreach (var element in overridden)
            {
                if (owners.TryGetValue(ifcGuids[element.UniqueId], out var owner) && owner != element.Id)
                {
                    ifcGuids[element.UniqueId] = DeriveIfcGuid(element);
                }
            }
        }

        return new RelationshipExportContext(root.Document.Title, root.Document.Application.VersionNumber, ifcGuids);
    }

    /// <summary>
    ///     Finds the element that keeps each identifier when several elements claim it.
    /// </summary>
    /// <remarks>
    ///     A copied element keeps the stored identifier of its original. The IFC exporter gives it to the element it exports first
    ///     and derives a new one for the others. The oldest element is taken as the first.
    /// </remarks>
    private static Dictionary<string, ElementId> FindIfcGuidOwners(Document document, HashSet<string> ifcGuids)
    {
        var owners = new Dictionary<string, ElementId>(StringComparer.Ordinal);
        var allElements = new LogicalOrFilter(new ElementIsElementTypeFilter(false), new ElementIsElementTypeFilter(true));
        foreach (var element in new FilteredElementCollector(document).WherePasses(allElements))
        {
            var ifcGuid = ReadStoredIfcGuid(element) ?? DeriveIfcGuid(element);
            if (ifcGuids.Contains(ifcGuid) && (!owners.TryGetValue(ifcGuid, out var owner) || element.Id.Compare(owner) < 0))
            {
                owners[ifcGuid] = element.Id;
            }
        }

        return owners;
    }

    private static string? ReadStoredIfcGuid(Element element)
    {
        // The Revit IFC exporter ignores the stored identifier of curtain walls
        if (element is Wall { CurtainGrid: not null })
        {
            return null;
        }

        var parameter = element.get_Parameter(element is ElementType ? BuiltInParameter.IFC_TYPE_GUID : BuiltInParameter.IFC_GUID);
        return parameter?.AsString() is { } stored && IfcGuid.IsValid(stored) ? stored : null;
    }

    private static string DeriveIfcGuid(Element element)
    {
        return IfcGuid.Encode(ExportUtils.GetExportId(element.Document, element.Id));
    }

    [ExternalEvent(AllowDirectInvocation = true)]
    private static void SelectElements(UIApplication application, IReadOnlyList<object> elements)
    {
        application.ActiveUIDocument.Selection.SetElementIds(GetActiveDocumentIds(application, elements));
    }

    [ExternalEvent(AllowDirectInvocation = true)]
    private static void ShowElements(UIApplication application, IReadOnlyList<object> elements)
    {
        var elementIds = GetActiveDocumentIds(application, elements);
        application.ActiveUIDocument.ShowElements(elementIds);
        application.ActiveUIDocument.Selection.SetElementIds(elementIds);
    }

    private static List<ElementId> GetActiveDocumentIds(UIApplication application, IReadOnlyList<object> elements)
    {
        // The id of a linked element can match an unrelated element of the active document
        var document = application.ActiveUIDocument?.Document;
        var elementIds = elements
            .OfType<Element>()
            .Where(element => element.IsValidObject && element.Document.Equals(document))
            .Select(static element => element.Id)
            .ToList();

        return elementIds.Count > 0 ? elementIds : throw new InvalidOperationException("The active document does not contain these elements");
    }
}
