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

using System.Collections;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using RevitLookup.Abstractions.Presentation;
using RevitLookup.Abstractions.Relationships;
using RevitLookup.UI.Framework.Views.Decomposition;

namespace RevitLookup.UI.Framework.Views.Relationships;

/// <summary>
///     Represents the data for the relationship graph view.
/// </summary>
/// <param name="serviceProvider">The provider of the window scope, used to open related windows.</param>
/// <param name="relationshipService">The service that explores the elements.</param>
/// <param name="notificationService">The service used to report failures.</param>
public sealed partial class RelationshipGraphViewModel(
    IServiceProvider serviceProvider,
    IRelationshipService relationshipService,
    INotificationService notificationService) : ObservableObject
{
    private readonly HashSet<string> _expandedGroups = new(StringComparer.Ordinal);
    private readonly Stack<object> _history = new();
    private RelationshipGraph? _graph;
    private int _requestId;

    /// <summary>
    ///     Gets the arranged graph, or <see langword="null" /> when no element is explored.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGraph))]
    public partial RelationshipGraphLayout? Layout { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether an element is explored.
    /// </summary>
    public bool HasGraph => Layout is not null;

    /// <summary>
    ///     Gets or sets the selected box.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CenterCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectInModelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShowInModelCommand))]
    [NotifyCanExecuteChangedFor(nameof(SnoopCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyCommand))]
    public partial RelationshipBox? SelectedBox { get; set; }

    /// <summary>
    ///     Gets the description of the relations that could not be read.
    /// </summary>
    [ObservableProperty]
    public partial string Warning { get; private set; } = string.Empty;

    /// <summary>
    ///     Gets the Revit warnings and broken relations of the central element.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial IReadOnlyList<RelationshipIssue> Issues { get; private set; } = [];

    /// <summary>
    ///     Gets a value indicating whether the central element has issues.
    /// </summary>
    public bool HasIssues => Issues.Count > 0;

    /// <summary>
    ///     Explores the element as the starting point of a new history.
    /// </summary>
    /// <param name="element">The element to explore.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task OpenAsync(object element)
    {
        if (await ExploreAsync(element))
        {
            _history.Clear();
            GoBackCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    ///     Performs the default action of the box: expands a group, or moves a single element to the center.
    /// </summary>
    /// <param name="box">The activated box.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task ActivateAsync(RelationshipBox box)
    {
        if (box.IsExpandable)
        {
            ToggleGroup(box);
            return;
        }

        if (CanCenter(box))
        {
            await CenterAsync(box);
        }
    }

    /// <summary>
    ///     Describes the elements of the box for an AI assistant.
    /// </summary>
    /// <param name="box">The box to describe.</param>
    /// <returns>The description, or <see langword="null" /> when the box holds no elements.</returns>
    public string? Describe(RelationshipBox? box)
    {
        if (_graph is null || !HasElements(box))
        {
            return null;
        }

        return box!.Kind == RelationshipBoxKind.Root
            ? RelationshipDescription.Describe(_graph)
            : RelationshipDescription.Describe(_graph, box.Nodes, box.Relation);
    }

    [RelayCommand]
    private void ToggleGroup(RelationshipBox box)
    {
        if (!_expandedGroups.Remove(box.Id))
        {
            _expandedGroups.Add(box.Id);
        }

        Arrange(box.Id);
    }

    [RelayCommand(CanExecute = nameof(CanCenter))]
    private async Task CenterAsync(RelationshipBox? box)
    {
        var previous = _graph!.Root.Element;
        if (await ExploreAsync(box!.Elements[0]))
        {
            _history.Push(previous);
            GoBackCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private async Task GoBackAsync()
    {
        // An element deleted since the last visit must not block the way back
        var element = _history.Pop();
        GoBackCommand.NotifyCanExecuteChanged();
        await ExploreAsync(element);
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_graph is not null)
        {
            await ExploreAsync(_graph.Root.Element, true);
        }
    }

    [RelayCommand]
    private Task ExportAsync()
    {
        return _graph is null ? Task.CompletedTask : RunAsync("Failed to export the graph", () => ExportAsync(_graph));
    }

    [RelayCommand]
    private Task ShowIssueAsync(RelationshipIssue issue)
    {
        object[] elements = [_graph!.Root.Element, .. issue.Nodes.Select(static node => node.Element)];
        return RunAsync("Failed to show elements", () => relationshipService.ShowAsync(elements));
    }

    [RelayCommand(CanExecute = nameof(HasElements))]
    private Task SelectInModelAsync(RelationshipBox? box)
    {
        return RunAsync("Failed to select elements", () => relationshipService.SelectAsync(box!.Elements));
    }

    [RelayCommand(CanExecute = nameof(HasElements))]
    private Task ShowInModelAsync(RelationshipBox? box)
    {
        return RunAsync("Failed to show elements", () => relationshipService.ShowAsync(box!.Elements));
    }

    [RelayCommand(CanExecute = nameof(HasElements))]
    private void Snoop(RelationshipBox? box)
    {
        serviceProvider.GetRequiredService<IUiOrchestratorService>()
            .Decompose((IEnumerable)box!.Elements)
            .Show<DecompositionSummaryPage>();
    }

    [RelayCommand(CanExecute = nameof(HasElements))]
    private void Copy(RelationshipBox? box)
    {
        CopyText(Describe(box)!, "Copied", "Paste the elements into Autodesk Assistant or another AI chat");
    }

    /// <summary>
    ///     Copies the description that another window refused to accept, so that it can be pasted there.
    /// </summary>
    /// <param name="description">The description of the dragged elements.</param>
    public void CopyAfterRefusedDrop(string description)
    {
        CopyText(description, "Copied instead", "That window does not accept the drag. Click its message field and press Ctrl+V");
    }

    private async Task ExportAsync(RelationshipGraph graph)
    {
        var dialog = new SaveFileDialog
        {
            FileName = $"LookGraph {graph.Root.Id}",
            Filter = "JSON (*.json)|*.json|GraphML for yEd and Gephi (*.graphml)|*.graphml",
            DefaultExt = ".json",
            AddExtension = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        // The extension wins, because a typed name can differ from the selected filter
        var format = Path.GetExtension(dialog.FileName).ToLowerInvariant() switch
        {
            ".json" => RelationshipExportFormat.Json,
            ".graphml" => RelationshipExportFormat.GraphMl,
            _ => dialog.FilterIndex == 2 ? RelationshipExportFormat.GraphMl : RelationshipExportFormat.Json
        };

        var context = await relationshipService.PrepareExportAsync(graph);
        File.WriteAllText(dialog.FileName, RelationshipExport.Write(graph, context, format, DateTimeOffset.Now));
        notificationService.ShowSuccess("Graph exported", dialog.FileName);
    }

    private void CopyText(string text, string title, string message)
    {
        try
        {
            Clipboard.SetDataObject(text);
            notificationService.ShowSuccess(title, message);
        }
        catch (Exception exception)
        {
            // Another process can hold the clipboard
            notificationService.ShowError("Failed to copy", exception);
        }
    }

    private async Task<bool> ExploreAsync(object element, bool keepExpanded = false)
    {
        var requestId = ++_requestId;
        RelationshipGraph? graph = null;
        await RunAsync("Failed to collect relationships", async () => graph = await relationshipService.ExploreAsync(element));

        // A newer request owns the view
        if (graph is null || requestId != _requestId)
        {
            return false;
        }

        if (!keepExpanded)
        {
            _expandedGroups.Clear();
        }

        _graph = graph;
        Issues = graph.Issues;
        Warning = graph.FailedSources.Count == 0 ? string.Empty : $"Could not read: {string.Join(", ", graph.FailedSources)}";
        Arrange("root");
        return true;
    }

    private async Task RunAsync(string title, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            notificationService.ShowError(title, exception);
        }
    }

    private void Arrange(string selectedId)
    {
        Layout = RelationshipGraphLayout.Arrange(_graph!, _expandedGroups);
        SelectedBox = Layout.Boxes.FirstOrDefault(box => box.Id == selectedId);
    }

    private static bool CanCenter(RelationshipBox? box)
    {
        return box is { Nodes.Count: 1, Kind: not RelationshipBoxKind.Root };
    }

    private static bool HasElements(RelationshipBox? box)
    {
        return box is { Nodes.Count: > 0 };
    }

    private bool CanGoBack()
    {
        return _history.Count > 0;
    }
}
