# Art

Drawn files live in the shared [Art](https://drive.google.com/drive/folders/1gY1itk-v4gghxJq5U2qhjqz3J_oBCNE3) folder. Everything else the game shows is built in code, or was written once into `Assets/Art/Placeholders`.

## Drawn

### Characters

| Drive file | In the project |
| --- | --- |
| `fleeing sprites wip.png` | `Assets/Art/Characters/fleeing-sprites-wip.png` |

### Tiles

| Drive file | In the project |
| --- | --- |
| `christmastree.png` | `Assets/Art/Tiles/christmastree.png` |
| `christmastreelit.png` | `Assets/Art/Props/christmas-tree-lit.png` |
| `exclamationmark.png` | `Assets/Art/Props/exclamation-mark.png` |
| `fence.png` | `Assets/Art/Tiles/fence.png` |
| `fruitsnow.png` | `Assets/Art/Tiles/fruitsnow.png` |
| `minorobjects.png` | `Assets/Art/Props/minorobjects.png` |
| `tiles bigjam-Sheet.png` | `Assets/Art/Tiles/tiles bigjam-Sheet.png` |
| `whitewhites.png` | `Assets/Art/VFX/whitewhites.png` |
| `houses.png` | Not imported. The catalog still points at the old copy |
| `interactives.png` | Not imported. Past's clock was on this sheet |
| `arrowdown.png` | Not imported. The ping arrow is the right cell of `whitewhites.png` |
| `floortile.png` | Not imported under this name |
| `walls.png` | Not imported under this name |

`snow.png`, `road.png`, `snowy_road.png`, `wooden_floor.png`, and `wall_brick.png` are single cells copied out of `tiles bigjam-Sheet.png` for the tile palette. The pixels match the sheet.

### UI

| Drive file | In the project |
| --- | --- |
| `CloseButton.png` | `Assets/Art/UI/CloseButton.png` |
| `MenuButton.png` | `Assets/Art/UI/MenuButton.png` |
| `SliderKnob.png` | `Assets/Art/UI/SliderKnob.png` |
| `SnowFlakes5x5.png` | `Assets/Art/UI/SnowFlakes5x5.png` |
| `SnowFlakes9x9.png` | `Assets/Art/UI/SnowFlakes9x9.png` |

## Generated

Prop pictures stay unwired. Effects still play, drawn or generated. A piece with no drawn sprite stays invisible, except the ground stain Future sees where something will give way.

`PuzzleIcons` still holds the level prop patterns and the game does not call them. `ContentBuilder.Square` still knows how to write the placeholder files, and those files are still in `Assets/Art/Placeholders`. The hazard halo, the ping ring, and the fall stain come from `SpriteFactory`.

### Level pictures — `PuzzleIcons`

`PieceView.ResolveArt` uses one of these whenever a placed piece has an icon. That replaces the catalog sprite. Each picture is a string of palette letters in `PuzzleIcons.Pattern`, drawn with a dark outline.

Stockings and hooks: `StarSock`, `MoonSock`, `Hook`

Food: `Berry`, `Mint`, `Apple`, `Supper`, `Carrots`, `Carrot`, `Plate`

Furniture and rooms: `Bed`, `Window`, `Stove`, `Chair`, `Table`, `Dinner`, `Shelf`, `Hearth`, `Fire`, `Logs`, `Matches`, `Arch`, `Stairs`, `Threshold`, `Kennel`

People and toys: `Child`, `Train`, `Kite`, `Wagon`, `BellCar`, `Drawing`

Snow and yard: `Snowman`, `SnowmanBase`, `SnowPile`, `Lights`, `Garland`, `Fence`, `Awning`, `Shop`, `BrokenFloor`, `Beam`

Small objects: `Key`, `Lock`, `Speaker`, `Handbell`

Shards: `Joy`, `Kindness`, `Love`

`SnowmanBase` and `Hearth` redraw as parts are delivered. `Fire` is the lit hearth.

`ArtCatalog.ForKind` also falls back to `BrokenFloor`, `Shop`, `Table`, `Awning`, or `Fence` when that catalog slot is empty.

### Marks and screens — `SpriteFactory`

Built the first time they are needed. No files.

| What | When it shows |
| --- | --- |
| Labeled color square (`BEAM`, `HOLE`, `IN`, `GIFT`, …) | A piece has no icon and no catalog sprite |
| Flat 16×16 color square | `Make` / `White`, used when a sprite reference is empty |
| Sepia clock | Past's mark, while `interactives.png` is missing |
| Red X | Danger or wrong pick, while the candy-cane cross is missing |
| Cyan plus | Future materialize mark, while `whitewhites.png` is missing |
| Cracked red stain | Ground Future sees giving way |
| Cool ring | A useful Future pick |
| White ping ring | Map ping, tinted with the role color |
| Warm halo | Past's aim |
| Red hazard halo | Fragile or danger marks |
| Blue vignette | Future's view |
| Film grain | Past's view |

### Saved stand-in files — `ContentBuilder`

`Tools / Christmas / Build Game Content` writes a 16×16 square the first time a name is missing. They sit in `Assets/Art/Placeholders` and the catalog does not use them.

`beam`, `bell`, `color`, `crumble`, `door`, `entrance`, `fall`, `feast`, `gap`, `picture`, `ping`

### Not pictures

`Stage` makes a 1×1 white sprite for UI fills. The collapse wave stretches Unity's built-in white texture. `PropArtWiring` only reads a sheet so it can trim slices. It does not draw new art.
