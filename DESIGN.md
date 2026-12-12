# Christmas Carol co-op

A 2D top-down puzzle for three players online. The party meets in a room, chooses characters, and plays through a prologue, three acts, and an ending. Each act is one day on its own map. Present walks and does the living-world work. Past and Future follow. The ending is on the last map: it darkens and collapses, and the party has to get back to the entrance they used that day.

Present is the only one who walks. Past and Future stay on fixed slots behind Present. Every camera follows Present.

## Roles

**Present** sees the world in color. Present moves and uses levers, doors, objects, and the tree. When Future has made a lost object real, Present can pick it up — one at a time — and carry it to the matching mark. Interacting with nothing in range puts it back where it appeared. Present cannot clear rubble, cannot see a ghost, and cannot see a collapse before it happens.

**Past** works on what already fell. The power winds up, stays active for a short window, then ends. During that window a fallen beam is held aside, or a collapsed path is solid. When the window ends, the wreck comes back. Present has to cross or use the opening before it closes. Past does not rewind a button press, and one wind-up cannot hold the whole street open. The same hold can show a ghost of an object that is gone. Future sees that ghost only while the window is open. One hold cannot show a ghost and hold a wreck at the same time.

**Future** sees the world in grayscale. Dangers are the exception: a loose load that will fall, and floor that will crumble, are drawn highlighted so they read against the gray. The task list is full color. Each task is a text line about what Present must do, or a picture of where the party needs to be. Future figures the task out and tells the others — players use their own voice chat outside the game (Discord, etc.). There is no in-game voice, ping, or callout marker. While Past is showing a ghost, Future can stand on that ghost and click it. The object becomes real and stays. If Present still triggers a hazard, it happens for everyone, and that new wreck is Past’s job on a fresh wind-up.

```mermaid
flowchart TD
  TaskList[Future sees every task for the main goal]
  FuturePlans[Future figures the tasks out and tells the party]
  PresentWalks[Present walks the safe path and does living-world tasks]
  PastFixes[Past winds up and holds a wreck open for a moment]
  HazardHits[Present walks under a fall or onto crumble ground]
  Wreck[That mistake leaves rubble or a broken path]
  MainGoal[All tasks done, the day's main goal is complete]
  TaskList --> FuturePlans
  FuturePlans --> PresentWalks
  FuturePlans --> PastFixes
  PresentWalks --> HazardHits
  HazardHits --> Wreck
  Wreck --> PastFixes
  PresentWalks --> MainGoal
  PastFixes --> MainGoal
```

## How a session plays

The players join a room. From there the play runs in order:

1. **Character select.** Present, Past, and Future stand side by side. A short description sits under each one. Each player picks one character. A taken character cannot be picked again.
2. **Play.** Once all three are chosen, Play starts the prologue.
3. **Prologue.** A short telling of the story, then a small tutorial level. Present learns to move and interact. Past learns the wind-up. Future learns the grayscale view, the highlighted dangers, and how to tell the others what the task says.
4. **Act 1, Act 2, Act 3.** One day each, one map each.
5. **Ending.** The last map collapses. If the party reaches that day’s entrance, the play closes.

Only Present sends move input. The server places Past and Future behind Present.

- Present: interact. Pick up one real object, put it back, or deliver it to its mark
- Past: wind-up. A short channel, then the fix stays up only for a brief window. The same hold shows a ghost
- Future: stand on a ghost Past is showing and click it to make that object real. Talk on your own call — there is no in-game voice or ping

Future’s grayscale view is only on that client. Hazard sprites stay saturated. The task panel is not grayscale. Future relays tasks and dangers by talking outside the game.

**Controls vs puzzles.** The HUD shows what you can do *right now* (Pick up, Place, Dig, Use, Hold · Show, Click · Make real). Pieces in range that accept your current action get the same soft gold pulse — it never marks which object is the “right” answer. Puzzle knowledge stays with Future’s tasks, Future-only hints, and your voice chat.

## Puzzle rules

Each day has one board. The server owns the state. Hazards check Present’s position on the server.

| Piece | What the party sees | What it does |
| --- | --- | --- |
| Fallen obstacle | Visible to everyone | Open only while Past’s window is active on it. Then it blocks again |
| Fallen path | A visible hole | Solid only while Past’s window is active on it. Then the hole returns |
| Future fall | Highlighted for Future, invisible to the others | If Present walks beneath it, it becomes a fallen obstacle |
| Crumble ground | Normal floor to Present and Past. Highlighted unsafe ground for Future | If Present steps on it, it becomes a fallen path |
| Present action | Lever, door, carry spot, or other interactable | Only Present can use it. Past’s window does not undo it |
| Lost item | A ghost only Past can see. It uses a sprite from the prop list, such as a toy. Future sees it only during Past’s open window | Future stands on it and clicks during that window. It stays real. Present can carry it |
| Socket | A sprite everyone can see, such as a stocking | Present delivers the carried item whose task id matches. The item stays on that sprite |

**Day goal.** The one thing that day is for, such as turning on the lights or lighting the tree. It is complete only when every task that day is done.

**Task.** A job toward that main goal, shown only to Future. Write it as a **clue**, not a script: what must be true when you’re done, or a riddle Present and Past must reason about — never “go here, press E on X.” Future-only map hints work the same way (symbols, tastes, warnings), not nameplates that finish the puzzle if read aloud. The party still talks; the talk has to include thinking. A task completes when Present does the matching action or delivery (including during a Past window). Completing one does not hide the others.

When every task on a day's board is done, that map collapses and the party must reach that day’s entrance. Day 1 and Day 2: reaching the entrance plays a curtain and loads the next day’s map; the previous map is gone. Day 3: reaching the entrance ends the play. Prologue has no collapse — finishing its teach loads Act 1.

Future can read the task while Present walks the living world, and Future is the only one who can see the highlighted danger. Past opens a wreck only after a wind-up, and only for a moment, so the party has to be ready to move. A ghost works the same way: Future can see it, and can make it real by standing on it, only during that window. After that the object stays, and Present carries it to the mark. Triggering a hazard is a setback, not a fail. It leaves a new wreck, and Past must spend another wind-up on it.

Puzzle studio pieces: fallen obstacle/path, future fall, crumble, lost item, socket, tool target (shovel→snow), assemble (multi-part), gate (unlocks when a task is done), future pick (apples), shard. Lost items and sockets share a task id. Assemble `needs` lists part task ids; shard `needs` lists prerequisites.

## Level Studio

An editor window, **Tools / Christmas / Level Studio**, for building a day without writing code. Sprite names and prop sizes are in [SPRITES.md](SPRITES.md).

Two layers share the same cell grid (cell `(0,0)` lines up in both):

| Layer | Where | What you paint |
| --- | --- | --- |
| Environment | Day scene Tilemaps under `LevelWorld` | Snow, road, snowy road, wooden floor, plus background and wall collision |
| Puzzle objects | `LevelDefinition` in Level Studio | Props from the sprite list (tree, buildings, and tables span more than one cell; smaller props sit inside one cell), plus Past wrecks, Future hazards, lost items, sockets, and the entrance |

**With the tilemap**

1. Open the day scene (Prologue / Day1 / Day2 / Day3).
2. Run **Tools / Christmas / Ensure Level Tilemaps** once if `LevelWorld` is missing — it adds Grid + Ground / Roads / Background / Collision without wiping Level Studio pieces.
3. Open **Window → 2D → Tile Palette**. Set Active Target to Ground, Roads, Background, or Collision and paint tiles there.
4. Walls that block Present go on **Collision**. When Collision exists, Level Studio Wall pieces are ignored at runtime.
5. Open **Tools / Christmas / Level Studio**, assign that day’s `LevelDefinition`, and paint on the same width×height grid. Prop sizes come from [SPRITES.md](SPRITES.md). Click the bottom-left cell of a large prop. Puzzle pieces stay one cell. Put a **Task id** on anything Present uses (e.g. `toy`) and add a matching task below.

**Tasks**

Each task is a text line Future reads, optionally with a place picture. Tie it to a piece by matching **task id**. A lost item and its socket share one task id. Present uses a sprite from the prop list, or carries a materialized object to that socket — there is no color-matching brush or tint.

**Also**

- Set Past’s wind-up time, open window, and collapse settings on the level asset.
- **Tools / Christmas / Build Game Content** regenerates default levels, placeholder art, and play scenes when they are missing.

## The play

**Prologue.** The story of the three spirits and the Christmas they have to save, followed by one small level. That level has a wreck for Past, one highlighted danger for Future, and a lost toy. Past shows it, Future stands on the ghost and makes it real, and Present carries the toy to the stocking. Finishing it loads Act 1. No collapse.

**Act 1 — Shard of Joy (Christmas market).** Outdoor market around a big tree:
- **Snow in the way.** Find the shovel (Past remembers it by the tool stall), remove the right snow mound from multiple snow mounds around the map (Future calls out which mounds are hollow/falling) to obtain snow.
- **Build the snowman.**
  - *Right snow* — from the safe snow mound once dug.
  - *Hat* — Future spots it and makes it real.
  - *Scarf* — forgotten by someone; Past can find it.
  - *Carrot* — buy from the market stall (Present living-world beat).
  - *Rocks* — Past sees where stones *used to be* and Future sees where other stones *are going to be*; Present picks both up for the snowman.
- **Christmas lights not working.** Past sees where to fix them (missing wiring/fuse to bring to the dark stalls).
- **Turn music on.** Multiple speakers in the square; Future sees which one actually works (broken ones show red X).
- **Falling snow (optional hazard).** Future sees snow/icicles about to drop and guides Present around them.
- Claim the **Shard of Joy** by the tree; the market collapses and the party runs back to the entrance.

**Act 2 — Shard of Generosity (orphanage).** Warm halls, dormitories, and a winter yard:
- **Hang stockings.**
  - *Stockings* — found in the closet; Future knows which peg each goes on.
  - *Candy* — there used to be candy; Past can find it and Present fills the stockings.
- **Children in the way.** Children block the upstairs hall until the stockings are hung, then step aside.
- **Find toys.** Return the lost toys to the kids — Past knows which toy belongs to which kid.
- **Feed the children.** Future can pick apples from the courtyard tree even though it is winter; Present brings them to the dining table.
- **Abandoned pet house.** Put food in the dry bowl; stray cats come to visit and unlock the **Shard of Generosity**. Then escape to the entrance.

**Act 3 — Shard of Love (cold mansion).** Cold rooms waiting to feel lived-in again:
- **Put up decorations.** Past finds them in the closet; Future sees where they go; Present hangs them.
- **Light up the fireplace.** Find wood (Past remembers the cellar stack) and matches (Future spots them in the study) and bring both to the hearth.
- **Tree (decorations locked away).**
  - *Find the key* — a set of random keys in the foyer/study; Future sees which ones are wrong (red X) so Present picks the right key and unlocks the ornament storage door.
  - *Old decorations* — Past sees which decorations were used on the tree before; bring them back to the tree.
- **Set the table.** Past sees where the chairs used to be; Future sees where the food goes; Present sets both at the dining table.
- **Gift for the child.** Past sees what the child used to have; Future sees which toys will last (fragile ones show red X); Present picks the lasting gift and puts it under the tree.
- Claim the **Shard of Love**; reaching the mansion entrance ends the play and opens the Epilogue.

There is no path back onto an earlier day. After Act 1 and Act 2 escape, a curtain names the next place.

## Escape (every act)

Each act ends the same way. When that day’s tasks are done, the lights drop and a collapse front moves from the goal area toward that map’s entrance. Floor behind the front is gone for everyone. Present runs. Past and Future follow.

The roles do not turn off. Paths that were only open during Past’s window are shut again, and new rubble falls in the way. Past still winds up and holds each gate just long enough for Present to cross. Future’s view stays grayscale, dangers stay highlighted, and Future still calls what to avoid on the party’s voice chat — including false shortcuts. The collapse front itself is visible to everyone. The hidden falls and crumble tiles are not.

If the front overtakes Present, the party is caught. The escape starts again from the moment that day’s goal was finished, with the tasks still done. Reaching the entrance ahead of the front leaves the day: Act 1 and Act 2 load the next map; Act 3 ends the play.
