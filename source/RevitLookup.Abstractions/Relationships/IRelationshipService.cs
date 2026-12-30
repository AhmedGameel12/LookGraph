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
///     Defines a contract that explores the relationships of elements.
/// </summary>
public interface IRelationshipService
{
    /// <summary>
    ///     Collects everything directly related to <paramref name="element" />.
    /// </summary>
    /// <param name="element">The element to explore.</param>
    /// <returns>The relationship graph.</returns>
    Task<RelationshipGraph> ExploreAsync(object element);

    /// <summary>
    ///     Reads what an export needs besides the graph itself.
    /// </summary>
    /// <param name="graph">The graph to export.</param>
    /// <returns>The model and the IFC identifiers of its elements.</returns>
    Task<RelationshipExportContext> PrepareExportAsync(RelationshipGraph graph);

    /// <summary>
    ///     Selects the elements in the model.
    /// </summary>
    /// <param name="elements">The elements to select.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task SelectAsync(IReadOnlyList<object> elements);

    /// <summary>
    ///     Selects the elements in the model and zooms to them.
    /// </summary>
    /// <param name="elements">The elements to show.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task ShowAsync(IReadOnlyList<object> elements);
}
