# Sound effects

Wired clips live on [SoundBank](Assets/Resources/Carol/SoundBank.asset). Empty slots stay silent. **Tools / Christmas / Wire Sounds** fills the bank from `Assets/Audio`.

## In the game now

| Clip | Plays when | Feel |
| --- | --- | --- |
| `windup1` `windup2` `windup3` | Past starts a wind-up | One of the three, random pitch and volume |
| `clocktick` | While Past is winding or holding a window | Loops. Gets louder, lower, and more distorted as the window runs out |
| `cling1` / `cling2` | The window opens | Either cling, slight pitch variation |
| same cling | The window ends, or Past lets go after it is open | Same cling as the open. Pitch still shifts a little |
| `plate` | A pressure plate presses down | Short ceramic/metal click |
| `interact` | Present picks something up | Short tap, random pitch |
| `drop` | Present sets an item down on the ground | The drop clip, slight pitch variation |
| `correct` | A dig, place, or use is the right one | Short yes, then the task chime if the objective advances |
| `wrong` | Present tries the wrong thing | Quiet fail. Crash stays for real danger |
| clock, reversed | Past cancels a wind-up | Ticks backward for however long the wind had run |
| `materialize` | Future makes an item real | Falls back to the tap if this clip is missing |
| `task_complete` | A task checks off | Quiet pitch variation so it is not identical every time |
| `chord` | Host presses Play (`uiPlay`), or the last task of the day clears (`dayClear`) | Same clip in both slots |
| `crash` | A hazard hits | Also used lower and slower if the collapse rumble is still missing |
| `button_click` / `buttonsfxplaceholder` | Menu and role clicks | Picks one of the two |
| `menu` | Main menu and room | Music loop. Stops when a level starts. Not an effect |
| `joy_cozy` | Prologue and Day 1 | Act bed |
| `generosity` | Day 2 and Day 3 (for now) | Act bed. Day 3 gets its own track later |
| `end` | Story cards and the pause menu | Soft bed. Crossfades in from joy or flee, then back out |
| `flee` | Flee starts, and again on retry | One-shot sting, then the loop below |
| `flee_loop` | After the flee sting, until escape or fail | Tension loop. Stops when caught or the day ends |
| `paper1` `paper2` `paper3` | A story card opens, or the page turns | One of the three, not the same take twice in a row |
| `flutter1`–`flutter4` | Present is flying | A different wing beat each step, with a little pitch shift |
| `ping` | A player places their map ping | Slight pitch variation. Marker uses that player's role color |

## Still needed

| Slot | Sound | Why |
| --- | --- | --- |
| `ending` | Warm resolve, 2–4 s | The play is over |
| `pathClose` | Optional. Leave empty | The window already ends on the same cling |

## Later, once actions read clearly

| Clip | When |
| --- | --- |
| `caught` | The collapse overtakes Present |

## Prop sounds you can add

Nothing here plays yet. Pickups, places, and uses still share `interact`, `drop`, and `correct`. One short clip per row is enough. Name the file after the slot and drop it in `Assets/Audio/SFX`.

| Slot | Plays when | Feel |
| --- | --- | --- |
| `shovel` | Present digs a snow pile | Crunch, under half a second |
| `snowman` | Hat, scarf, carrot, or a button lands on the snowman | Soft pack. One clip for every part |
| `speaker` | Present starts the speaker Past just powered | A crackle, then a tiny chord. Not a song |
| `stocking` | A stocking is hung | Soft fabric |
| `sweet` | A sweet is set on its plate | Light ceramic tap. Quieter than `drop` |
| `toy` | A toy is given to its child | Small thud. One clip for all three toys |
| `apple` | Apples are picked or set on the table | One soft pick |
| `bowl` | The strays' bowl is filled | A short pour |
| `door` | A playroom, upstairs, or storeroom door opens | Latch, then a short creak |
| `key` | The brass key turns, just before that door | One click |
| `garland` | The garland is hung | Soft rustle |
| `hearth` | Logs go on the hearth | Wood knock |
| `match` | Matches go on the hearth | A single strike. Keep it separate from `hearth` |
| `chair` | Grandma's chair is set in place | Short wooden scrape |
| `gift` | The right gift is placed | Quiet paper. Fragile wrong toys stay on `wrong` |
| `ornament` | An ornament goes on the tree | Small glass tick |
| `bell` | Optional. A bell is in the prop list, not in the three acts | One strike |
