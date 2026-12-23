<img src="brand/LookGraph.svg" width="96" alt="LookGraph logo">

# LookGraph

Relationship graph for Autodesk® Revit®.

Right-click an element and see everything directly related to it: what it depends on, what depends on it, and what it is joined to. Each box names the Revit API member that reported the relation.

> **Status: early development.** There is no release yet.

## Open the graph

- **Revit 2025 and later**: select one element, right-click it, choose **Relationship graph**.
- **Earlier versions**: choose **Relationship graph** in the LookGraph ribbon menu.
- **LookGraph window**: right-click an element, or press `F9`.

See [Relationship graph](wiki/Relationship-graph.md) for how to read it.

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
