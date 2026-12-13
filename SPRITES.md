# Sprites

The game and **Tools → Christmas → Level Studio** use the same catalog, sizing rules and delivery poses. See [ART.md](ART.md) for the source files and the incoming snowman, fireplace and bed.

## Tilemap

The day scenes have a Grid under `LevelWorld`. Paint the Ground, Roads, Background and Collision tilemaps with Unity’s Tile Palette. **Tools → Christmas → Wire Tile Art** refreshes Tile assets without repainting a scene. The four named sprites in `Assets/Art/Tiles/floortile.png.meta` have 32 pixels per unit, point filtering and no collision.

| Left to right | Tile asset in `Assets/Art/Tiles` | On the boards |
| --- | --- | --- |
| Vertical | `wooden_floor.asset` | Orphanage |
| Horizontal | `wooden_floor_horizontal.asset` | Mansion |
| Rising diagonal | `wooden_floor_rise.asset` | Even sums of x and y in both entryways |
| Falling diagonal | `wooden_floor_fall.asset` | Odd sums of x and y in both entryways |

The snow, road, snowy road, spruce and cranberry rugs are separate tiles. Wall bricks on Collision block movement. **Paint Level Tilemaps** repaints Ground and Roads in all four scenes. Use it only to reset those layers.

## Level Studio

1. Choose a brush. For a pickup, socket, assembly, gate, clue landmark or solid scenery, choose **Looks like**. Each name identifies a drawing from the catalog. A brush has no second icon override.
2. Hover to preview a placement. Cyan indicates a valid footprint. Red warns of a conflict. Click the bottom-left cell to place the piece. Clicking an occupied cell replaces that piece.
3. Shift-click a piece to edit it. The yellow outline marks its footprint in cells. The visible dimensions appear in tiles. **Natural size** restores the suggested footprint and scale. Hold Alt to compare with Present.
4. Move **Preview tasks done** to inspect deliveries in order. **Start** shows the original placements and **Finished** shows all deliveries.

Changing the footprint moves the center and affects collision and reach. **Art scale** changes the drawing while keeping the footprint fixed. The game fits both axes to preserve aspect ratio. Tall art rests on the lower edge of the footprint and rises into the next row. Short art sits in the middle. Carrying caps the larger dimension at 0.85 tiles.

**Solid scenery** reserves the whole footprint for a display such as the parcels by the drifts. **Clue landmark** allows a passable decoration or a private clue. Beds and fireplaces have solid bases. Use **Fragile** for a visible warning to Future. Leave it clear on an intact wrong choice that the team should rule out by reasoning.

## Deliveries

| Puzzle | Setup | Result |
| --- | --- | --- |
| Snowman | Assemble, Snowman base → Dressed snowman. Use `build,hat,scarf,carrot,oldStones,newStones` in that order. | Dig the drift first. Present packs the base at the plaza (`build`). Each delivery shows the actual pickup at its assigned position. Any order works. |
| Fireplace | Assemble, Fireplace → FireplaceLit. Use `wood,matches`. | Either part can arrive first. The completed fireplace stays warm. |
| Beds | Three 2×1 sockets with Bed as the look and `toys` as the choice group. | A parcel or teddy rests on the quilt. |
| Market lights | The stage wreath is the `lights` socket. The nearby tree assembly needs `lights`. | The ornament stays in the wreath and the tree switches to its lit drawing. |
| Pet bowl | Assemble, empty → full pet bowl. Needs `petfood`. | The food tin disappears. The two strays arrive. |
| Dinner | The two sockets share the `dinner` group. The table needs `chairs,feast`. | The scarf and full bowl stay at their places. |
| Mansion tree | Deliver the gift to the scarf under the tree. The tree assembly needs `tree_deco`. | The parcel replaces the scarf. The ornament lights the tree. |

A socket with a matching ID takes precedence over an assembly that needs the same ID. The editor and game reconstruct each delivery from the task mask. Test a late join and a reload after hanging only one stocking or delivering one fireplace part.

## Scale guide

These are the maximum dimensions before the sprite’s aspect ratio is applied, in world tiles. The assembly bounds also apply to replacement artwork.

| Prop | Cells | Fit box |
| --- | --- | --- |
| Small stone | 1×1 | 0.53 × 0.46 |
| Teddy | 1×1 | 0.76 × 0.80 |
| Wrapped gift | 1×1 | 0.83 × 0.83 |
| Bowl | 1×1 | 0.90 × 0.74 |
| Shovel | 1×1 | 1.12 × 1.18 |
| Bed | 2×1 | 2.00 × 1.32 |
| Fireplace | 2×1 | 2.00 × 1.65 |
| Snowman | 2×1 | 1.82 × 1.85 |
| Orchard tree at 0.86 scale | 2×3 | 3.65 × 4.54 |
| Main tree at 0.94 scale | 2×3 | 3.99 × 4.96 |

**Wire Prop Art** trims transparent margins in the import settings for the small object and yard tree sheets. The original PNGs stay unchanged. Keep the nine 64×64 spirit frames centered at 52 pixels per unit for stable wings.

## Outside Level Studio

UI buttons, snowflakes, the menu background, character portraits, theatre scenes, flashback and epilogue art live outside the puzzle grid. Use the role marks in [ART.md](ART.md) for aiming, danger, restoration and map pings.
