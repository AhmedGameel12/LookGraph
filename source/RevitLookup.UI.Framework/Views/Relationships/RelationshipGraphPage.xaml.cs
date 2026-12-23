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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using RevitLookup.Abstractions.Presentation;
using Wpf.Ui.Abstractions.Controls;

namespace RevitLookup.UI.Framework.Views.Relationships;

/// <summary>
///     Represents a page that draws an element together with everything directly related to it.
/// </summary>
public sealed partial class RelationshipGraphPage : INavigableView<RelationshipGraphViewModel>
{
    private readonly INotificationService _notificationService;
    private Point? _dragOrigin;

    /// <summary>
    ///     Initializes a new instance of the <see cref="RelationshipGraphPage" /> class.
    /// </summary>
    /// <param name="viewModel">The view model that provides the data for the view.</param>
    /// <param name="notificationService">The service used to report failures.</param>
    /// <param name="themeWatcherService">The service that applies and tracks the current theme for this page.</param>
    public RelationshipGraphPage(
        RelationshipGraphViewModel viewModel,
        INotificationService notificationService,
        IThemeWatcherService themeWatcherService)
    {
        _notificationService = notificationService;
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
        themeWatcherService.Watch(this);
    }

    /// <inheritdoc />
    public RelationshipGraphViewModel ViewModel { get; }

    private void OnBoxMouseDown(object sender, MouseButtonEventArgs args)
    {
        // Clicks on the expand button belong to the button
        _dragOrigin = IsInsideButton(args.OriginalSource) ? null : args.GetPosition(this);
    }

    private void OnBoxMouseMove(object sender, MouseEventArgs args)
    {
        if (_dragOrigin is not { } origin)
        {
            return;
        }

        if (args.LeftButton != MouseButtonState.Pressed)
        {
            _dragOrigin = null;
            return;
        }

        var offset = args.GetPosition(this) - origin;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _dragOrigin = null;
        args.Handled = true;

        var element = (FrameworkElement)sender;
        if (ViewModel.Describe((RelationshipBox)element.DataContext) is not { } description)
        {
            return;
        }

        try
        {
            // Plain text is what every chat accepts
            DragDrop.DoDragDrop(element, new DataObject(DataFormats.UnicodeText, description), DragDropEffects.Copy);
        }
        catch (Exception exception)
        {
            _notificationService.ShowError("Failed to drag the element", exception);
        }
    }

    private void OnBoxDoubleClick(object sender, MouseButtonEventArgs args)
    {
        // Clicks on the expand button belong to the button
        if (args.ChangedButton != MouseButton.Left || IsInsideButton(args.OriginalSource))
        {
            return;
        }

        args.Handled = true;
        ActivateBox(sender);
    }

    private void OnBoxKeyDown(object sender, KeyEventArgs args)
    {
        // Enter on the expand button belongs to the button
        if (args.Key != Key.Enter || !ReferenceEquals(args.OriginalSource, sender))
        {
            return;
        }

        args.Handled = true;
        ActivateBox(sender);
    }

    private static bool IsInsideButton(object source)
    {
        var current = source as DependencyObject;
        while (current is Visual and not ListBoxItem)
        {
            if (current is ButtonBase)
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private async void ActivateBox(object sender)
    {
        try
        {
            var box = (RelationshipBox)((FrameworkElement)sender).DataContext;
            await ViewModel.ActivateAsync(box);
        }
        catch (Exception exception)
        {
            _notificationService.ShowError("Failed to open the element", exception);
        }
    }
}
