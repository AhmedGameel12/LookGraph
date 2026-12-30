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

namespace RevitLookup.Relationships;

/// <summary>
///     Reads the identifiers that the Revit IFC exporter gives to elements.
/// </summary>
/// <remarks>Requires the Revit API context.</remarks>
internal static class IfcGuidReader
{
    /// <summary>
    ///     Reads the identifier stored in the element, which the exporter prefers.
    /// </summary>
    /// <param name="element">The element to read.</param>
    /// <returns>The identifier, or <see langword="null" /> when the exporter derives one instead.</returns>
    [Pure]
    public static string? ReadStored(Element element)
    {
        // The exporter ignores the stored identifier of curtain walls
        if (element is Wall { CurtainGrid: not null })
        {
            return null;
        }

        var parameter = element.get_Parameter(element is ElementType ? BuiltInParameter.IFC_TYPE_GUID : BuiltInParameter.IFC_GUID);
        return parameter?.AsString() is { } stored && IfcGuid.IsValid(stored) ? stored : null;
    }

    /// <summary>
    ///     Derives the identifier from the element itself.
    /// </summary>
    /// <param name="element">The element to read.</param>
    /// <returns>The identifier.</returns>
    [Pure]
    public static string Derive(Element element)
    {
        return IfcGuid.Encode(ExportUtils.GetExportId(element.Document, element.Id));
    }

    /// <summary>
    ///     Finds the other elements of the same category that claim the identifier of the element.
    /// </summary>
    /// <remarks>
    ///     A copy keeps the category of its original, which limits the search.
    ///     The identifiers are compared here, because a parameter filter misses elements that store nothing.
    /// </remarks>
    /// <param name="element">The element to compare with.</param>
    /// <returns>The elements with the same identifier.</returns>
    [Pure]
    public static IReadOnlyList<Element> FindDuplicates(Element element)
    {
        if (element.Category is not { } category)
        {
            return [];
        }

        var ifcGuid = ReadStored(element) ?? Derive(element);
        return new FilteredElementCollector(element.Document)
            .WherePasses(new ElementCategoryFilter(category.Id))
            .WherePasses(new ElementIsElementTypeFilter(element is not ElementType))
            .Where(other => other.Id != element.Id && (ReadStored(other) ?? Derive(other)) == ifcGuid)
            .ToArray();
    }
}
