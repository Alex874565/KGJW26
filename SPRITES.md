# Sprites

Level Studio and the game share the sizing rules in `PieceLayout` and the art selection in `PieceView.ResolveArt`. Each object has a bottom-left anchor, a footprint in cells and a visual scale.

Open questions stay marked.

## Tilemap

Scene tiles under `LevelWorld`, painted with the Tile Palette. Not Level Studio brushes.

- Snow
- Road
- Snowy road
- Wooden floor

Ground and roads use these. Background and Collision stay the other tilemap layers. Walls that block Present go on Collision.

## Level Studio props

The scale preview uses 72 pixels per cell and shows the resting sprites before lighting, role effects or carry animations.

![Tree, three spirits and props on the market snow](Docs/Prop-Sizes.png)

### Editing scale

1. Choose a brush and an optional icon. **Brush footprint** reserves whole cells. **Art scale** changes the size of the sprite, keeping its aspect ratio. A multiplier of 1 uses the natural size.
2. Hover to preview a placement. Cyan indicates a valid footprint. Red warns of a conflict. Clicking an occupied cell replaces that object. Additional neighbors are protected.
3. Shift-click an object to edit its existing footprint and scale. The yellow outline marks occupied cells. The visible dimensions appear in tiles. **Natural size** restores the suggested footprint and scale for the chosen look and icon.
4. Hold Alt over the board to compare the resting Present sprite at the current zoom. Move **Preview tasks done** to inspect each delivery. **Start** restores the original board view and **Finished** jumps to the end.

Changing the footprint moves the center of the prop and affects collision and interaction range. **Art scale** changes the drawing and adjusts the fit of items attached to it. If a sprite is taller than its footprint, its base stays on the lower edge and its upper part rises over the next row. Shorter sprites stay centered. For example, a shelf occupies two floor cells and can rise partly over a wall.

### Deliveries and finished props

![Snowman and fireplace at each step, with an approximate final fade](Docs/Assembly-Stages.png)

For the snowman, choose **Assemble**, set the icon to **SnowmanBase** and the finished icon to **Snowman**. List the six task IDs in **Needs** in the order snow, hat, scarf, carrot, upper button and lower button. For the fireplace use **Hearth** and **Fire**, with wood first and matches second. The drawings are rebuilt from saved tasks. Completing each step changes the same sprite.

Other assemblies give each ingredient a separate position until the final sprite takes over. A matching **ItemSocket** takes precedence. Beds fit toys on the quilt, hooks hold stockings and plates fit food. The editor previews placement and opacity. The game also softens the colors of finished props. Reusable paths, active hazards and unfinished assemblies stay distinct.

![Fitted toys, decorations, food and stockings before the completion fade](Docs/Fitted-Deliveries.png)

### Scale reference

The chart above uses the game's dimensions at natural scale. Actual sizes depend on the assigned sprite. The current boards use these examples.

| Object | Floor cells | Visible width × height in tiles |
| --- | --- | --- |
| Berry sweet | 1×1 | 0.57 × 0.37 |
| Key | 1×1 | 0.74 × 0.39 |
| Teddy | 1×1 | 0.69 × 0.80 |
| Apple | 1×1 | 0.59 × 0.51 |
| Shovel | 1×1 | 1.12 × 1.12 |
| Child | 1×1 | 0.98 × 1.16 |
| Bed | 2×1 | 2.00 × 1.04 |
| Shelf | 2×1 | 1.89 × 1.42 |
| Hearth | 2×1 | 2.00 × 1.50 |
| Pet house | 2×1 | 1.77 × 1.65 |
| Completed snowman | 2×1 | 1.73 × 1.85 |
| Dining table | 3×1 | 2.94 × 1.47 |
| Orchard tree | 2×3 | 3.65 × 4.45 |
| Market tree | 2×3 | 3.99 × 4.86 |
| Mansion tree | 2×3 | 3.99 × 4.86 |

The tree brush draws a 4.24 × 5.17 tile canopy at natural scale. The orchard uses 0.86 and the market and mansion use 0.94. Ordinary tables and awnings use two cells. The dining table icon defaults to three. Legacy trees without a saved footprint retain their original one-cell base.

**Tools → Christmas → Wire Prop Art** trims transparent margins in the import settings and preserves the source PNG. The smaller carryable items stay legible in hand, with a maximum carried size of 0.85 tiles.

## Not painted in Level Studio

### Buildings

`Assets/Art/Tiles/houses.png` — four props left to right, wired by **Wire Prop Art**:

| Slice | Catalog slot | Level Studio brush |
| --- | --- | --- |
| Window left | `house` | House |
| Round window | `building2` | Building 2 |
| Window right | `building1` | Building 1 |
| Market stall | `tableCloth` | Table cloth / awning |

### Yard trees

`Assets/Art/Tiles/fruitsnow.png` — left snowy tree, right apple tree. Christmas tree stays on `christmastree.png` / lit prop.

| Slice | Catalog | Use |
| --- | --- | --- |
| Snowy | `treeSnowy` | Winter courtyard / market edges |
| Apple | `treeApple` | Day 2 apple pick (Future pick beside it) |

### Marks

`Assets/Art/Tiles/interactives.png` — Past clock (and legacy bang).

`Assets/Art/VFX/whitewhites.png` — 64×64 cells, white so the game can tint them:

| Slice | Catalog | Use |
| --- | --- | --- |
| Bang | `futureMark` | Only objects Future can materialize (cream tint) |
| Arrow | `ping` | Map ping arrow over the role-colored ring |

Hazards and wrong picks still use the candy-cane cross (`candyCross`).

### Party

The party sheet keeps all nine 64×64 frames centered at 52 pixels per unit. Present's idle wings span one cell. The shared pivot keeps each spirit stable while its wings move.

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
- Shard of Kindness sprite
- Shard of Love sprite
- Spirit of Christmas sprite
- Epilogue cutscene

## Puzzle brushes

The current boards use one-cell entrances, wrecks, hazards and loose pickups. Sockets and assemblies use the footprint of the object they represent. A bed socket has a solid base. A hook or plate can be walked over.

`Wall` is not a drawn sprite. It is an invisible collider (map border). Painted barriers use **Fence** or Collision tiles.
