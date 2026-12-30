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
    ///     Finds the other elements that claim the identifier of the element.
    /// </summary>
    /// <param name="element">The element to compare with.</param>
    /// <returns>The elements with the same identifier.</returns>
    [Pure]
    public static IReadOnlyList<Element> FindDuplicates(Element element)
    {
        var derived = Derive(element);
        var ifcGuid = ReadStored(element) ?? derived;
        var isType = element is ElementType;
        var parameterId = new ElementId(isType ? BuiltInParameter.IFC_TYPE_GUID : BuiltInParameter.IFC_GUID);
#if REVIT2023_OR_GREATER
        var rule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, ifcGuid);
#else
        var rule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, ifcGuid, true);
#endif

        // The rule can ignore the case, but the case is a part of the identifier
        var duplicates = new FilteredElementCollector(element.Document)
            .WherePasses(new ElementIsElementTypeFilter(!isType))
            .WherePasses(new ElementParameterFilter(rule))
            .Where(other => other.Id != element.Id && ReadStored(other) == ifcGuid)
            .ToList();

        if (ifcGuid != derived)
        {
            // The identifier came from elsewhere. Its original can store nothing, and then only the derived identifier reveals it.
            // No filter can compare that, so this slow search is limited to elements with a foreign identifier.
            var original = new FilteredElementCollector(element.Document)
                .WherePasses(new ElementIsElementTypeFilter(!isType))
                .FirstOrDefault(other => Derive(other) == ifcGuid && ReadStored(other) is null);

            if (original is not null)
            {
                duplicates.Insert(0, original);
            }
        }

        return duplicates;
    }
}
