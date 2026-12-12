# Sprites

Art list for Christmas Carol. Level Studio prop sizes live in `PieceLayout` and are copied here. A painted object has one anchor cell (its bottom-left). A small prop draws inside that cell and does not share it with another prop.

Open questions stay marked.

## Tilemap

Scene tiles under `LevelWorld`, painted with the Tile Palette. Not Level Studio brushes.

- Snow
- Road
- Snowy road
- Wooden floor

Ground and roads use these. Background and Collision stay the other tilemap layers. Walls that block Present go on Collision.

## Level Studio props

### Larger than one cell

| Prop | Span | Notes |
| --- | --- | --- |
| Christmas tree | 2×3 | Still `PieceKind.Tree`. The brush stores this span. A tree saved before spans existed stays 1×1. |
| Building 1 | 4×3 | Blocks |
| Building 2 | 3×3 | Blocks |
| Table | 2×1 | Blocks |
| Table with cloth | 2×1 | Blocks. Unsure if this variant ships. |

### One cell, sprite smaller than the cell

Draw scale is how much of the cell the placeholder fills. Blocking props still use a full-cell solid collider.

| Prop | Draw scale | Blocks |
| --- | --- | --- |
| Christmas lights | 0.55 | No |
| Present box | 0.50 | No |
| Stones | 0.45 | No |
| Box of carrots | 0.60 | Yes |
| Speaker | 0.65 | No |
| Box 1 | 0.70 | Yes |
| Box 2 | 0.75 | Yes |
| Fence | 0.50 | Yes |
| Christmas stocking | 0.35 | No |
| Pet bowl | 0.35 | No |
| Pet bowl filled | 0.35 | No |
| Toy 1 | 0.40 | No |
| Toy 2 | 0.40 | No |
| Toy 3 | 0.40 | No |
| NPC male | 0.85 | Yes |
| NPC female | 0.85 | Yes |

NPCs are placeable props. Only idle is listed. Walk is unknown, so there is no walk clip.

### One cell, fills the cell

Snowmen are tall in the cell. They are not a second tile. Both block.

- Snowman destructed
- Snowman built

A prop with a task id is a Present action.

## Not painted in Level Studio

### Party

These are the three roles, with idle and walking. They are not grid props.

- Spirit of the Past
- Spirit of the Present
- Spirit of the Future

### Main menu

- Main menu background (unsure)
- Snowdrops, for a snowing effect on the menu

### 2D art

Cutscenes and stills. Not grid props.

- Theatre background
- Character 1 sprite
- Character 2 sprite
- Theatre cutscene
- Flashback cutscene
- Past sprite
- Present sprite
- Future sprite
- Evil spirit sprite
- Shard of Joy sprite
- Shard of Generosity sprite
- Shard of Love sprite
- Spirit of Christmas sprite
- Epilogue cutscene

## Puzzle brushes that stay one cell

Entrance, fallen obstacle, fallen path, future fall, crumble ground, lost item, socket.

`Wall` is not a drawn sprite. It is an invisible collider (map border). Painted barriers use **Fence** or Collision tiles.
