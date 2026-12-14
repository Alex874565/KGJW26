# Art

The live boards use the team's [drawings](https://drive.google.com/drive/folders/1gY1itk-v4gghxJq5U2qhjqz3J_oBCNE3) in `Assets/Art`. Level Studio and play share `PieceView.ResolveArt` and `Assets/Resources/Carol/ArtCatalog.asset`. The old list of missing code illustrations in `ART-NEEDED.md` is historical. The puzzle art still expected is below.

## Incoming drawings

Drop individual PNGs in `Assets/Art/Props` and run **Tools → Christmas → Wire Prop Art**. Use these filenames for automatic assignment to empty slots. For a sheet, slice it in the Sprite Editor and drag the slices into the catalog instead. Keep a tight transparent border so the preview fits the painted object.

`Props/firesnowbed.png` is one row: dressed snowman, bare snowman, bed, then the hearths. Wire Prop Art splits that row on the gaps. The warmest hearth is the lit fireplace and the coldest is the unlit one.

The hat, scarf and two button stones already have drawings. The same three bed sockets accept the red gift, teddy and yellow gift. The fireplaces in the orphanage and kitchen use the warm state. The central mansion fireplace starts cold. See [SPRITES.md](SPRITES.md) for sizing and attachment order.

## Drawings in use

| Asset | Uses |
| --- | --- |
| `Characters/fleeing-sprites-wip.png` | Three spirits, three frames each |
| `Tiles/floortile.png` | Four 32×32 wood patterns. The orphanage and mansion have different plank directions and parquet entries. |
| `Tiles/tiles bigjam-Sheet.png` and single cells | Snow, road, snowy road and wall brick. The older single `wooden_floor.png` remains in the project. |
| `Tiles/christmastree.png`, `Props/christmas-tree-lit.png` | The market tree lights when the ornament reaches the stage. The mansion tree lights after the family ornament arrives. |
| `Tiles/fruitsnow.png` | Snowy fir and apple tree |
| `Tiles/fence.png` | Rails, posts, stocking supports and the storeroom gate |
| `Props/minorobjects.png` | Snow, shovel, accessories, parcels, crates, cats, teddy, stockings, wreaths, ornaments, food, bowls and packets |
| `Props/shards.png` | Day 1 Joy (yellow), Day 2 Kindness (blue), Day 3 Love (red) |
| `Story/act_cutscene.png` | Act 1–3 intros and Act 1–2 endings; also in the scene-transition pool |
| `Story/christmasstory.png` | Day 3 epilogue cutscene (Spirit of Christmas) |
| `Props/carrot.png` | Snowman nose (catalog `nose`) |
| `Props/firesnowbed.png` | Bare and dressed snowman, bed, cold hearth, full flame |
| `Props/houses.png` | Left-window house, round window, right-window house, market stall |
| `Props/exclamation-mark.png` | Stand-in only. Past's mark is the clock: on crates to move, above ghosts to reveal |
| `VFX/whitewhites.png` | Future's restore mark and the role-colored ping arrow |
| `UI/CloseButton.png` | Candy-cane cross for traps |
| `UI/MenuButton.png`, `UI/SliderKnob.png`, `UI/SnowFlakes5x5.png`, `UI/SnowFlakes9x9.png` | Menu controls and snow |

## How to read the boards

The entrance is a wreath. Past can move fallen crates for a short time. Each act’s shard uses the matching color from `Props/shards.png`. Present can read the names of nearby landmarks. Future sees a red slashed circle on fragile choices and decoys. `PieceView` draws this symbol at runtime.

The market uses colored parcels to mark drifts and three red music boxes at the stage. Wrapped sweets and gifts carry the orphanage clues. In the mansion a packet holds matches or a spare key, and Grandma's scarf marks her place at dinner. See [DESIGN.md](DESIGN.md) for the solutions.

`Props/houses.png` holds four fronts, left to right: left-window house, round window, right-window house, and the market stall. Wire Prop Art assigns them to `house`, `building2`, `building1`, and `tableCloth`. The boards do not place those buildings. The old clock sheet is still absent. The old PNGs under `Assets/Art/Placeholders` remain unused. No puzzle brush or builder draws replacement sprites. Lighting, role tints, UI fills and the collapse front still work independently of prop art.
