<img src="brand/LookGraph.svg" width="96" alt="LookGraph logo">

# LookGraph

Relationship graph for Autodesk® Revit®.

Right-click an element and see everything directly related to it: what it depends on, what depends on it, and what it is joined to. Each box names the Revit API member that reported the relation.

![The relationship graph of a wall](brand/screenshots/relationship-graph.png)

> **Early version.** Tested on Revit 2027. The code also builds for Revit 2021 to 2026, but nobody has tested it there yet.

## Install

1. Close Revit.
2. Download `LookGraph-2027.0.1-SingleUser.msi` from [Releases](https://github.com/AhmedGameel12/LookGraph/releases) and run it. `MultiUser` installs for everyone on the computer and needs administrator rights.
3. Start Revit 2027 and choose **Always Load**.

Windows may warn about an unknown publisher, because the installer is not signed.

## Open the graph

- **Revit 2025 and later**: select one element, right-click it, choose **Relationship graph**.
- **Earlier versions**: choose **Relationship graph** in the LookGraph ribbon menu.
- **LookGraph window**: right-click an element, or press `F9`.

The graph also lists the Revit warnings and broken relations of the element, and **Export** saves it as JSON or GraphML with `UniqueId` and IFC GUID.

See [Relationship graph](wiki/Relationship-graph.md) for how to read it.

## Ask Autodesk Assistant about an element

Drag a box from the graph into the message field of Autodesk Assistant. LookGraph attaches a text file with the element IDs and relations, so you can ask about the elements or request a change. **Copy for AI** gives the same text for any other chat.

![Autodesk Assistant offers to edit three walls and asks for confirmation](brand/screenshots/autodesk-assistant.png)

The assistant makes the change, not the graph. The names and IDs of the elements are sent to the assistant you drop them into.

## LookGraph and RevitLookup together

LookGraph has its own name, add-in ID, settings, and assembly names, so it can be installed next to RevitLookup.

## Build

```shell
git clone https://github.com/AhmedGameel12/LookGraph.git
cd LookGraph
dotnet build source/RevitLookup/LookGraph.csproj -c Release.R27
```

`R27` targets Revit 2027. Use `R21` to `R26` for earlier versions. Requires .NET SDK 10 or later.

## Credits

LookGraph is a modified version of [RevitLookup](https://github.com/lookup-foundation/RevitLookup) by the Lookup Foundation and contributors, and keeps its full history. It also includes modified copies of [LookupEngine](https://github.com/LookupEngine/LookupEngine) (commit `355590b`) and [LookupEngine.UI](https://github.com/LookupEngine/LookupEngine.UI) (commit `b0f3144`), each with its MIT license. Everything except the relationship graph is their work. LookGraph is not an official RevitLookup release, so please report LookGraph problems here and not in their repository.

## License

[MIT](LICENSE.md). Copyright (c) Lookup Foundation and Contributors.

Autodesk and Revit are registered trademarks or trademarks of Autodesk, Inc., and/or its subsidiaries and/or affiliates in the USA and/or other countries. LookGraph is not affiliated with or endorsed by Autodesk.
