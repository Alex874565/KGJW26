# Art to draw

**Current puzzle art**

The snowman, bed, and fireplaces are in `Assets/Art/Props/firesnowbed.png`. The four building fronts are in `Assets/Art/Props/houses.png`. **Tools → Christmas → Wire Prop Art** assigns both sheets. A separate carrot can still replace the ornament nose.

See [ART.md](ART.md) for filenames, existing drawings and catalog slots. The four wood tiles from `floortile.png` are already wired.

## Archived inventory from the earlier boards

The list below records the previous art pass. The current puzzles no longer require these extra illustrations.


What is on screen today, split into drawings we already have and pictures the game is faking. Fake pictures are either a tiny picture built in code (`PuzzleIcons`) or one real drawing borrowed for a second job.

If a prop still shows a word such as `GIFT`, `BLD2`, or `FENC`, that slot was empty when you last played. Several of those now have drawings. Reload the project before treating a word-card as still missing.

## Already drawn

These are real sprites and are wired in the art catalog. They do not need a replacement unless you want a new version.

| Drawing | Where it lives | Used as |
| --- | --- | --- |
| Three spirits, idle and two walk frames | `Assets/Art/Characters/fleeing-sprites-wip.png` | Past, Present, Future. The sheet is still marked WIP. |
| Christmas tree, and the lit tree | `christmastree.png`, `christmas-tree-lit.png` | Market tree, finished tree |
| Snowy tree, apple tree | `Assets/Art/Tiles/fruitsnow.png` | Yard tree, Act 2 orchard |
| House, two building fronts, market awning | houses sheet wired to `house`, `building1`, `building2`, `tableCloth` | Stalls and the awning |
| Fence rail, north-south post, corner post | `Assets/Art/Tiles/fence.png` | Market fences |
| Snow, road, snowy road, wooden floor | `Assets/Art/Tiles/` | Ground |
| Shovel, scarf, hat, stocking, wreath | `Assets/Art/Props/minorobjects.png` | Those props |
| Yellow gift, red gift, crate | same sheet | Gifts and the crate |
| Rocks (small, medium, large) | same sheet | Button stones |
| Teddy | same sheet | One toy |
| Ornament | same sheet | Also standing in for lights and a second toy. See below. |
| Pet bowl, filled pet bowl | same sheet | The bowl |
| Two cats | same sheet | The “NPCs”. They are cats, not people. |
| Pet food, packet | same sheet | Also standing in for the carrot box and a third toy. See below. |
| Snow mound, mound with a shovel in it | same sheet | The pile. The finished-snowman slot is currently the mound-with-shovel, not a built snowman. |
| Past clock | `interactives.png` | Past’s mark |
| White bang, ping arrow | `Assets/Art/VFX/whitewhites.png` | Future’s “make this real” mark, map ping |
| Candy-cane cross | candy cross sprite | Future’s red X on dangers and wrong objects |

## One drawing doing two jobs

Draw a separate sprite for the second job. Until then the game repeats the first picture.

| What you see | What it is pretending to be |
| --- | --- |
| Crate | Speaker, and also Box 2 |
| Ornament | Christmas lights, and also Toy 2 |
| Pet food | Carrot box |
| Packet | Toy 3 |
| Snow mound | Broken snowman, and the snow-pile slot |
| Mound with a shovel stuck in it | Built snowman |
| Grey cat / orange cat | The man and the woman at the stalls |
| Snow ground tile | Crumble floor |
| Shovel | Generic interactable |

## Code pictures on the current boards

These are the ones to draw first. Each is a small pixel doodle generated in `Assets/Scripts/Presentation/PuzzleIcons.cs`, pinned onto a level with an icon id. A painted version in the catalog does not replace it until the level’s icon is cleared or pointed at the new sprite.

### Every act

| Draw | Why it is on screen | Seen in |
| --- | --- | --- |
| Fallen beam | The wreck Past holds open | Prologue, Act 1, Act 2, Act 3 |
| Threshold / doorway step | The entrance step | Prologue, Act 1, Act 2, Act 3 |

### Act 1 — market

| Draw | Why it is on screen |
| --- | --- |
| Snow pile | The three mounds. A painted mound exists, but this board still uses the code pile. |
| Snowman, in stages | Empty pile, then hat, scarf, carrot, and both buttons, then the finished man. The code builds each stage. Hat, scarf, and stones already have paintings. |
| Carrot | The nose from the stall |
| Christmas lights | The string Past finds, and the dark stall they hang on |
| Hook | The mark where the lights go |
| Speaker | Three speakers. Two are dead. The painted “speaker” slot is the crate, so do not reuse that. |
| Shard of Joy | The goal by the tree |

### Act 2 — orphanage

| Draw | Why it is on screen |
| --- | --- |
| Shelf | Closet / storage |
| Star stocking and moon stocking | The two stockings. One painted stocking exists; the board wants two that look different. |
| Hook | Mantel pegs |
| Window | Dormitory windows |
| Plate | Where candy and food land |
| Berry sweet and mint sweet | The two candies |
| Child | The kids blocking the hall. Draw more than one if they should not look identical. |
| Bed | Dormitory beds the toys go to |
| Train, kite | Two of the toys. Teddy can stay the third. |
| Stove | Kitchen |
| Table | Dining table. The awning is drawn; a plain table is not. |
| Apple | Winter apple Future picks. The apple tree is drawn; the loose apple is not. |
| Kennel | Abandoned pet house |
| Shard of Kindness | The goal |

### Act 3 — mansion

| Draw | Why it is on screen |
| --- | --- |
| Shelf | Closet |
| Garland | One of the decorations |
| Arch | Where a decoration hangs |
| Stairs | The stair landing |
| Firewood | Logs for the hearth |
| Matches | Future finds these |
| Hearth, cold and lit | The fireplace before and after |
| Key | Four keys. Three are wrong. They need to look like keys, not identical blobs. |
| Lock | The tree-room door |
| Chair | Dining chairs |
| Supper | The feast on the table |
| Window, stove | Study / service rooms |
| Plate | Table settings |
| Wagon, handbell, bell cart | Gifts and decoy gifts. Teddy can be one of the real gifts. |
| Framed drawing | A picture in the house |
| Shard of Love | The goal |

## Still empty, no doodle either

These catalog slots have no sprite. The game shows a flat word-card, or nothing.

| Slot | What to draw |
| --- | --- |
| Fallen obstacle | A beam or rubble pile everyone can see, separate from the code beam if you want a painted wreck |
| Fallen path | A hole in the floor |
| Future fall | Snow or icicles about to drop. Future sees this; everyone else should not |
| Entrance | The doorway you escape through |
| Door | A closed door, for the locked tree room if you would rather not use only the code lock |
| Picture spot | A blank frame Future’s photo tasks can sit in |
| Wall | Optional. Walls are invisible colliders today |
| Bell | A single bell, if you want one besides the bell-cart doodle |

## Not props, still on the old list

From `SPRITES.md`. None of these are in the levels.

- Main menu background
- Snowdrops for the menu
- Theatre background, theatre cutscene, flashback cutscene, epilogue cutscene
- Portrait stills: Past, Present, Future, the two characters, the evil spirit, Spirit of Christmas

## Suggested order

1. Act 1 row: snowman stages, carrot, lights, hook, speaker, Shard of Joy, plus the painted beam and the falling-snow hazard. That is what you are playtesting now.
2. The reused slots that make Act 1 lie: a real speaker (not the crate) and a real light string (not the ornament).
3. Act 2, then Act 3, in the tables above.
4. Menu and cutscenes last.
