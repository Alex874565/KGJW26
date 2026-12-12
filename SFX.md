# Sound effects

Wired clips live on [SoundBank](Assets/Resources/Carol/SoundBank.asset). Empty slots stay silent. **Tools / Christmas / Wire Sounds** fills the bank from `Assets/Audio`.

## In the game now

| Clip | Plays when | Feel |
| --- | --- | --- |
| `windup1` `windup2` `windup3` | Past starts a wind-up | One of the three, random pitch and volume |
| `clocktick` | While Past is winding or holding a window | Loops. Gets louder, lower, and more distorted as the window runs out |
| `cling1` / `cling2` | The window opens | Either cling, slight pitch variation |
| same cling | The window ends, or Past lets go after it is open | Same cling as the open. Pitch still shifts a little |
| `interact` | Present picks something up | Short tap, random pitch |
| `drop` | Present sets an item down on the ground | The drop clip, slight pitch variation |
| `correct` | A dig, place, or use is the right one | Short yes, then the task chime if the objective advances |
| `wrong` | Present tries the wrong thing | Quiet fail. Crash stays for real danger |
| clock, reversed | Past cancels a wind-up | Ticks backward for however long the wind had run |
| `materialize` | Future makes an item real | Falls back to the tap if this clip is missing |
| `task_complete` | A task checks off | Quiet pitch variation so it is not identical every time |
| `crash` | A hazard hits | Also used lower and slower if the collapse rumble is still missing |
| `button_click` / `buttonsfxplaceholder` | Menu and role clicks | Picks one of the two |
| `menuplaceholder` | Main menu and room | Music loop. Stops when a level starts. Not an effect |
| `joy_cozy` | Every level, for now | Market music loop. Each act can get its own track later |
| `flee` | Escape starts, and again on retry | One-shot. Crash is no longer the stand-in |
| `paper1` `paper2` `paper3` | A story card opens, or the page turns | One of the three, not the same take twice in a row |
| `flutter1`–`flutter4` | Present is flying | A different wing beat each step, with a little pitch shift |

## Still needed

| Slot | Sound | Why |
| --- | --- | --- |
| `uiPlay` | Short curtain or chord, ~0.5 s | Host presses Play. The menu track is too long for this |
| `collapse` | Done — `flee` | Escape start |
| `ending` | Warm resolve, 2–4 s | The play is over |
| `pathClose` | Optional. Leave empty | The window already ends on the same cling |

## Later, once actions read clearly

| Clip | When |
| --- | --- |
| `caught` | The collapse overtakes Present |
| `dayClear` | Every task that day is done |

No prop-specific recordings yet (shovel, bell, door, and so on).
