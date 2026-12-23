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

using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI.Selection;
using Nice3point.Revit.Toolkit.External;
using RevitLookup.Abstractions.Presentation;
using RevitLookup.UI.Framework.Views.Relationships;
using OperationCanceledException = Autodesk.Revit.Exceptions.OperationCanceledException;

namespace RevitLookup.Commands;

/// <summary>
///     Represents the Revit command that draws the selected element together with everything directly related to it.
/// </summary>
[UsedImplicitly]
[Transaction(TransactionMode.Manual)]
public class ShowRelationshipsCommand : ExternalCommand
{
    /// <inheritdoc />
    public override void Execute()
    {
        var element = GetElement();
        if (element is null)
        {
            return;
        }

        Host.GetService<IUiOrchestratorService>()
            .Show<RelationshipGraphPage>()
            .RunService<RelationshipGraphViewModel>(viewModel => _ = viewModel.OpenAsync(element));
    }

    private Element? GetElement()
    {
        var uiDocument = Application.ActiveUIDocument;
        var selectedIds = uiDocument.Selection.GetElementIds();
        if (selectedIds.Count == 1)
        {
            return uiDocument.Document.GetElement(selectedIds.First());
        }

        try
        {
            var reference = uiDocument.Selection.PickObject(ObjectType.Element, "Pick an element to explore");
            return uiDocument.Document.GetElement(reference);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}
