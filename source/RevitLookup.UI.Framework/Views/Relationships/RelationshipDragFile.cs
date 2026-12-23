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

using System.IO;
using RevitLookup.Abstractions.Relationships;

namespace RevitLookup.UI.Framework.Views.Relationships;

/// <summary>
///     Writes the description of dragged elements to a text file, because Autodesk Assistant accepts dragged files and not dragged text.
/// </summary>
public static class RelationshipDragFile
{
    private static readonly char[] InvalidCharacters = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    /// <summary>
    ///     Writes the description to a file in the temporary directory.
    /// </summary>
    /// <param name="nodes">The dragged elements.</param>
    /// <param name="description">The description of the elements.</param>
    /// <returns>The path of the file.</returns>
    public static string Write(IReadOnlyList<RelationshipNode> nodes, string description)
    {
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "LookGraph"));
        DeleteOldFiles(directory);

        var path = Path.Combine(directory.FullName, CreateName(nodes));
        File.WriteAllText(path, description);
        return path;
    }

    /// <summary>
    ///     Creates a file name that tells the elements apart in a chat.
    /// </summary>
    /// <param name="nodes">The dragged elements.</param>
    /// <returns>The file name.</returns>
    [Pure]
    public static string CreateName(IReadOnlyList<RelationshipNode> nodes)
    {
        var name = nodes.Count == 1 ? $"{nodes[0].Category} {nodes[0].Id}" : $"{nodes[0].Category} ({nodes.Count}) {nodes[0].Id}";
        var characters = name.Select(static character => char.IsControl(character) || InvalidCharacters.Contains(character) ? '_' : character);
        return $"{string.Concat(characters)}.txt";
    }

    private static void DeleteOldFiles(DirectoryInfo directory)
    {
        // The receiving window reads the file after the drop, so a file outlives its own drag
        foreach (var file in directory.EnumerateFiles("*.txt").Where(static file => DateTime.UtcNow - file.LastWriteTimeUtc > Lifetime))
        {
            try
            {
                file.Delete();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Another process still reads the file
            }
        }
    }
}
