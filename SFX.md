# Sound effects

Wired clips live on [SoundBank](Assets/Resources/Carol/SoundBank.asset). Empty slots stay silent. **Tools / Christmas / Wire Sounds** fills the bank from `Assets/Audio`.

## In the game now

| Clip | Plays when | Feel |
| --- | --- | --- |
| `windup1` `windup2` `windup3` | Past starts a wind-up | One of the three, random pitch and volume |
| `clocktick` | While Past is winding or holding a window | Loops. Gets louder, lower, and more distorted as the window runs out |
| `cling1` / `cling2` | The window opens | Either cling, slight pitch variation |
| same cling, reversed | Past lets go of the rewind | Reversed cling, quiet tail trimmed, plays the moment the hold drops |
| `interact` | Present picks something up, or sets it down | Short tap, random pitch |
| `materialize` | Future makes an item real | Falls back to the tap if this clip is missing |
| `task_complete` | A task checks off | Quiet pitch variation so it is not identical every time |
| `crash` | A hazard hits | Also used lower and slower if the collapse rumble is still missing |
| `button_click` / `buttonsfxplaceholder` | Menu and role clicks | Picks one of the two |
| `menuplaceholder` | Main menu and room | Music loop. Stops when a level starts. Not an effect |

## Still needed

| Slot | Sound | Why |
| --- | --- | --- |
| `footstep` | Soft step or wing brush, 80–150 ms | Present walking. Several takes, so steps do not machine-gun |
| `uiPlay` | Short curtain or chord, ~0.5 s | Host presses Play. The menu track is too long for this |
| `story` | Paper or a soft breath, ~0.5 s | Intro card opens |
| `ping` | Two clear glass taps | Future’s warning. Playback exists; no input calls it yet |
| `collapse` | Low groan into a rumble, 1–2 s | Escape start. Crash is only standing in until this exists |
| `ending` | Warm resolve, 2–4 s | The play is over |
| `pathClose` | Optional. Leave empty | Close is the reversed cling. A separate clip would double up |

## Later, once actions read clearly

| Clip | When |
| --- | --- |
| `pickup` / `drop` / `place` | Split these off the one `interact` tap so lift, land, and a correct fit are different |
| `wrongFit` | Wrong key or socket. Keep `crash` for real danger |
| `windCancel` | Past lets go during the wind-up |
| `caught` | The collapse overtakes Present |
| `dayClear` | Every task that day is done |

No prop-specific recordings yet (shovel, bell, door, and so on).
