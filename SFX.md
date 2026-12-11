# Sound effects

Checklist of SFX for the play. No object-specific sounds yet (bell, door, tree, feast, and so on) — those wait until the props are locked.

Empty slots in `Resources/Carol/SoundBank` stay silent until a clip is assigned.

## Session and UI

| ID | Name | When | Notes |
| --- | --- | --- | --- |
| `uiSelect` | Menu select | Button press, screen change, role pick / switch / drop | Soft click or page turn |
| `uiPlay` | Begin the play | Host presses Play after all three spirits are chosen | Short warm sting |
| `uiDeny` | Taken / locked | Player tries a spirit that is already taken, or presses Play too early | Soft deny; optional |
| `storyOpen` | Story card opens | Prologue or act intro playbill appears | Curtain swell or quiet bed |
| `storyAdvance` | Story continue | Host advances or skips the typed lines | Light confirm; optional |
| `curtain` | Next day | Curtain card between acts / map load | Soft whoosh or page turn; optional |

## Present

| ID | Name | When | Notes |
| --- | --- | --- | --- |
| `footstep` | Footsteps | Present walks | Short one-shots; pitch varies in code |
| `interact` | Use | Present uses a living-world object | Generic use / latch — not tied to a named prop |
| `interactFail` | Nothing to use | Present presses use with nothing in range | Very soft miss; optional |

## Past

| ID | Name | When | Notes |
| --- | --- | --- | --- |
| `windup` | Wind-up | Past starts winding on a wreck | Clockwork tension, ~0.5–1s |
| `pathOpen` | Hold open | Wind-up finishes; wreck / path opens for the short window | Scrape or settle “open” |
| `pathClose` | Window ends | Active window ends; wreck blocks again / hole returns | Soft thud / close |
| `windupFail` | No wreck | Past winds with nothing valid in range | Soft miss; optional |

## Future

| ID | Name | When | Notes |
| --- | --- | --- | --- |
| `ping` | Warning ping | Future places a warning the whole party can see | Sharp, readable alert |
| `taskReceive` | Tasks appear | Future’s task list shows or refreshes for the day | Soft paper / chime; optional but useful |
| `taskHighlight` | New focus | Optional cue when attention should move to the next open task | Very light; optional |

## Tasks and progress

| ID | Name | When | Notes |
| --- | --- | --- | --- |
| `taskDone` | Task succeeded | One task on the day completes | Small success chime |
| `dayComplete` | Day cleared | Every task for that day is done (before curtain / next map) | Slightly bigger resolve than `taskDone`; optional |
| `partyReady` | All roles chosen | Third spirit is picked and Play unlocks | Tiny ready cue; optional |

## Danger and escape

| ID | Name | When | Notes |
| --- | --- | --- | --- |
| `hazard` | Hazard hits | Future-fall triggers, or ground crumbles under Present | Crack / impact |
| `collapseStart` | Escape begins | Collapse front starts after the tree is lit | Deep rumble |
| `collapseNear` | Closing in | Optional loop or pulse as the front gets close | Low tension; optional |
| `caught` | Overtaken | Collapse catches Present; escape resets | Heavy hit / silence sting |
| `ending` | Saved | Party reaches the entrance ahead of the front | Warm closing cadence |

## Wired in code today

These map to fields on `SoundBank` and already have play calls:

- `uiSelect`, `uiPlay`
- `story` (use as `storyOpen`)
- `footstep`, `interact`
- `windup`, `pathOpen`, `pathClose`
- `ping`, `hazard`, `taskDone`
- `collapse` (use as `collapseStart`), `ending`

## Not wired yet (add when you want them)

- `uiDeny`, `storyAdvance`, `curtain`
- `interactFail`, `windupFail`
- `taskReceive`, `taskHighlight`, `dayComplete`, `partyReady`
- `collapseNear`, `caught`

## Suggested fill order

1. `footstep`, `interact`, `windup`, `pathOpen`, `pathClose`
2. `ping`, `hazard`, `taskDone`, `taskReceive`
3. `uiSelect`, `uiPlay`, `storyOpen`
4. `collapseStart`, `caught`, `ending`
5. Optional UI / fail / curtain cues

## Out of scope for now

Do **not** source prop-specific clips until the object set is final, for example:

- Bell ring, door open/close, feast set, tree light, house enter, colored-object match, and so on

When props are locked, add a separate “Props” section and new `SoundBank` slots or per-piece overrides.
