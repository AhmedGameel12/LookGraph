The relationship graph draws an element together with everything directly related to it.

## Open the graph

- **Drawing area, Revit 2025 and later**: select one element, right-click it, choose **Relationship graph**.
- **Any Revit version**: choose **Relationship graph** in the LookGraph ribbon menu. Without a selection, Revit asks you to pick an element.
- **LookGraph window**: right-click an element, choose **Relationship graph**, or press `F9`.

## Read the graph

| Position     | Meaning                                                     |
|--------------|-------------------------------------------------------------|
| Left         | What the element depends on: host, type, level, owner view  |
| Center       | The element, and below it the elements it is joined to      |
| Right        | What depends on the element: inserts, tags, dimensions      |

An element reported by several API members appears once, under the most specific relation.
What the element affects is ordered: model elements, views, annotations. Elements Revit keeps for itself are grouped last as **Internal elements**.
An expanded group lists the first 30 elements. **Snoop** lists all of them.

## Actions

| Action                   | Result                                       |
|--------------------------|----------------------------------------------|
| Click a box              | Show its details and the API member          |
| `+`                      | Expand a group                               |
| Double-click or `Enter`  | Move the element to the center               |
| Back                     | Return to the previous element               |

## Find issues

When the element has Revit warnings or broken relations, the graph lists them under **Issues** and outlines the elements involved. **Show in model** selects them.

| Reported                                                            | Source                                                       |
|---------------------------------------------------------------------|--------------------------------------------------------------|
| Every Revit warning that names the element                          | `Document.GetWarnings`                                       |
| A hosted family, such as a door, without a host                     | `FamilyInstance.Host`                                        |
| A tag that lost its element in a linked model                       | `IndependentTag.IsOrphaned`, `SpatialElementTag.IsOrphaned`  |
| Another element of the same category with the same IFC GUID         | `BuiltInParameter.IFC_GUID`, `BuiltInParameter.IFC_TYPE_GUID` |
| A type, level, host, or other dependency that points to a missing element | The API member of the relation                         |

An empty list means that none of these checks found a problem, not that the element is correct. The graph does not look for circular relations.

## Export the graph

**Export** saves the element and its direct relations, including the elements a collapsed group hides.

- **JSON** for scripts and checks.
- **GraphML** for graph editors such as yEd and Gephi.

Each element has its `uniqueId`, `ifcGuid`, `elementId`, category, name, and kind. Each edge points from the dependent element to the element it depends on; joins have no direction, so JSON marks them with `directed: false` and GraphML with `mutual`. `schemaVersion` changes when the structure does.

Use `ifcGuid` to find an element in an IFC file. It is the stored IFC GUID, or the one the Revit IFC exporter derives from the element. Not every element or relation reaches an IFC file, and the exporter gives some objects another GUID, for example when it splits walls by level, so a missing match is not always an error. A copied element can keep the stored IFC GUID of its original. The exporter gives the shared value to the element it exports first and another value to the rest. LookGraph takes the element with the lowest ID as the first.

A model opened from IFC has new Revit elements with new `uniqueId` values.

## Ask an AI assistant about an element

Drag a box into the message field of Autodesk Assistant, which attaches it as a text file, or select the box and choose **Copy for AI**. The text names the elements by id, so the assistant can find them.
If the window refuses the drag, LookGraph copies the text: click the message field and press `Ctrl+V`.

- The central box describes the element with everything directly related to it.
- Any other box describes its elements and their relation to the central element.

Dragging or copying never changes the model. The assistant makes any change, and it may do so without asking first, so check the result.

The graph covers one level around the element. It does not list the views and sheets that show it, and it does not predict what a deletion changes.
