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

## Ask an AI assistant about an element

Drag a box into the message field of Autodesk Assistant, which attaches it as a text file, or select the box and choose **Copy for AI**. The text names the elements by id, so the assistant can find them.
If the window refuses the drag, LookGraph copies the text: click the message field and press `Ctrl+V`.

- The central box describes the element with everything directly related to it.
- Any other box describes its elements and their relation to the central element.

Dragging or copying never changes the model. The assistant makes any change, and it may do so without asking first, so check the result.

The graph covers one level around the element. It does not list the views and sheets that show it, and it does not predict what a deletion changes.
