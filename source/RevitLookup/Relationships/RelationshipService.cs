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
