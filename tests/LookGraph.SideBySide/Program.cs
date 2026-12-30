using System.IO;
using System.Runtime.Loader;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RevitLookup.Abstractions.Presentation;
using RevitLookup.Abstractions.Relationships;
using RevitLookup.UI.Framework.Views.Relationships;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace LookGraph.SideBySide;

/// <summary>
///     Draws the relationship graph in a process that already holds the assemblies of an official RevitLookup release.
/// </summary>
/// <remarks>
///     WPF finds resources by assembly name across every load context, so an assembly name shared with RevitLookup breaks the window.
///     Arguments: the directory with the RevitLookup assemblies, and the path of the image to write.
/// </remarks>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var occupiedNames = LoadRevitLookup(args[0]);
        if (occupiedNames.Count == 0)
        {
            Console.Error.WriteLine("No RevitLookup assemblies were found");
            return 1;
        }

        _ = new Application();

        var viewModel = new RelationshipGraphViewModel(new EmptyServiceProvider(), new SampleRelationshipService(), new ConsoleNotificationService());
        viewModel.OpenAsync("wall").GetAwaiter().GetResult();

        var page = new RelationshipGraphPage(viewModel, new ConsoleNotificationService(), new EmptyThemeWatcherService());
        page.Resources.MergedDictionaries.Insert(0, new ThemesDictionary { Theme = ApplicationTheme.Light });
        Render(page, args[1]);

        var sharedNames = AssemblyLoadContext.Default.Assemblies
            .Select(assembly => assembly.GetName().Name!)
            .Where(occupiedNames.Contains)
            .ToArray();

        if (sharedNames.Length > 0)
        {
            Console.Error.WriteLine($"Assembly names shared with RevitLookup: {string.Join(", ", sharedNames)}");
            return 1;
        }

        Console.WriteLine($"Drawn next to: {string.Join(", ", occupiedNames)}");
        return 0;
    }

    private static HashSet<string> LoadRevitLookup(string directory)
    {
        var context = new AssemblyLoadContext("RevitLookup");
        return Directory.EnumerateFiles(directory, "*.dll")
            .Where(path => Path.GetFileName(path).StartsWith("RevitLookup") || Path.GetFileName(path).StartsWith("LookupEngine"))
            .Select(path => context.LoadFromAssemblyPath(Path.GetFullPath(path)).GetName().Name!)
            .ToHashSet();
    }

    private static void Render(FrameworkElement element, string path)
    {
        var size = new Size(900, 560);
        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        element.Dispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        element.UpdateLayout();

        var background = new DrawingVisual();
        using (var drawing = background.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.White, null, new Rect(size));
        }

        var bitmap = new RenderTargetBitmap(900, 560, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(background);
        bitmap.Render(element);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private sealed class SampleRelationshipService : IRelationshipService
    {
        public Task<RelationshipGraph> ExploreAsync(object element)
        {
            var links = new List<RelationshipLink>
            {
                Link("Generic 200mm", "Walls", 398, "Type", "Element.GetTypeId", RelationshipDirection.DependsOn),
                Link("Level 1", "Levels", 311, "Level", "Element.LevelId", RelationshipDirection.DependsOn),
                Link("Element", "Element", 9, "Dependent", "Element.GetDependentElements", RelationshipDirection.Affects, RelationshipNodeKind.Internal),
                Link("Element", "Element", 10, "Dependent", "Element.GetDependentElements", RelationshipDirection.Affects, RelationshipNodeKind.Internal),
                Link("Door Tag", "Door Tags", 11, "Dependent", "Element.GetDependentElements", RelationshipDirection.Affects, RelationshipNodeKind.Annotation),
                Link("Single-Flush", "Doors", 12, "Insert", "HostObject.FindInserts", RelationshipDirection.Affects),
                Link("Single-Flush", "Doors", 13, "Insert", "HostObject.FindInserts", RelationshipDirection.Affects),
                Link("Generic 200mm", "Walls", 14, "Joined at end", "LocationCurve.ElementsAtJoin", RelationshipDirection.Mutual)
            };

            return Task.FromResult(RelationshipGraph.Create(new RelationshipNode(element, "root", "Generic 200mm", "Walls", "345120"), links, issues:
            [
                new RelationshipIssue("Highlighted elements are joined but do not intersect.", "Document.GetWarnings", [links[^1].Target])
            ]));
        }

        public Task<RelationshipExportContext> PrepareExportAsync(RelationshipGraph graph)
        {
            return Task.FromResult(new RelationshipExportContext("Sample", "2027", new Dictionary<string, string>()));
        }

        public Task SelectAsync(IReadOnlyList<object> elements)
        {
            return Task.CompletedTask;
        }

        public Task ShowAsync(IReadOnlyList<object> elements)
        {
            return Task.CompletedTask;
        }

        private static RelationshipLink Link(
            string title,
            string category,
            int id,
            string relation,
            string apiSource,
            RelationshipDirection direction,
            RelationshipNodeKind kind = RelationshipNodeKind.Model)
        {
            return new RelationshipLink(new RelationshipNode(id, $"{id}", title, category, $"{id}", kind), relation, apiSource, direction);
        }
    }

    private sealed class ConsoleNotificationService : INotificationService
    {
        public void ShowSuccess(string title, string message)
        {
        }

        public void ShowWarning(string title, string message)
        {
        }

        public void ShowError(string title, string message)
        {
            throw new InvalidOperationException($"{title}: {message}");
        }

        public void ShowError(string title, Exception exception)
        {
            throw new InvalidOperationException(title, exception);
        }
    }

    private sealed class EmptyThemeWatcherService : IThemeWatcherService
    {
        public void Initialize()
        {
        }

        public void ApplyTheme()
        {
        }

        public void Watch(FrameworkElement frameworkElement)
        {
        }

        public void Unwatch()
        {
        }
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            return null;
        }
    }
}
