# Christmas Carol co-op

A 2D top-down puzzle for three players online. The party meets in a room, chooses characters, and plays through a prologue, three acts, and an ending. Each act is one day on its own map. Present walks and does the living-world work. Past and Future follow. The ending is on the last map: it darkens and collapses, and the party has to get back to the entrance they used that day.

Present is the only one who walks. Past and Future stay on fixed slots behind Present. Every camera follows Present.

## Roles

**Present** sees the world in color. Present moves and uses levers, doors, objects, and the tree. Present cannot clear rubble, and cannot see a collapse before it happens.

**Past** works on what already fell. The power winds up, stays active for a short window, then ends. During that window a fallen beam is held aside, or a collapsed path is solid. When the window ends, the wreck comes back. Present has to cross or use the opening before it closes. Past does not rewind a button press, and one wind-up cannot hold the whole street open.

**Future** sees the world in grayscale. Dangers are the exception: a loose load that will fall, and floor that will crumble, are drawn highlighted so they read against the gray. The task list is full color. Each task is a text line about what Present must do, or a picture of where the party needs to be. Future figures the task out and tells the others. Present and Past never see the list. Future can ping a warning the others can see. If Present still triggers a hazard, it happens for everyone, and that new wreck is Past’s job on a fresh wind-up.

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

- Present: interact
- Past: wind-up. A short channel, then the fix stays up only for a brief window
- Future: ping. A short-lived warning the whole party can see

Future’s grayscale view is only on that client. Hazard sprites stay saturated. The task panel is not grayscale. Voice is how Future relays the task or describes a picture.

## Puzzle rules

Each day has one board. The server owns the state. Hazards check Present’s position on the server.

| Piece | What the party sees | What it does |
| --- | --- | --- |
| Fallen obstacle | Visible to everyone | Open only while Past’s window is active on it. Then it blocks again |
| Fallen path | A visible hole | Solid only while Past’s window is active on it. Then the hole returns |
| Future fall | Highlighted for Future, invisible to the others | If Present walks beneath it, it becomes a fallen obstacle |
| Crumble ground | Normal floor to Present and Past. Highlighted unsafe ground for Future | If Present steps on it, it becomes a fallen path |
| Present action | Lever, door, carry spot, or other interactable | Only Present can use it. Past’s window does not undo it |

**Day goal.** The one thing that day is for, such as ringing the bell or lighting the tree. It is complete only when every task that day is done.

**Task.** A job toward that main goal, shown to Future for the whole day. It is a text line about a normal object (“ring the bell”) or a picture of the place the party must reach. The task completes when Present does that action or reaches the pictured spot, including crossing during a Past window. Completing one does not hide the others.

When every task on a day's board is done, a curtain card names the next day and that day's own map loads. The previous map is gone. After the third day, the escape begins on that map instead of another curtain.

Future can read the task while Present walks the living world, and Future is the only one who can see the highlighted danger. Past opens a wreck only after a wind-up, and only for a moment, so the party has to be ready to move. Triggering a hazard is a setback, not a fail. It leaves a new wreck, and Past must spend another wind-up on it.

Pieces that need no new code: fallen obstacle, fallen path, future fall, crumble ground, switch, door, goal.

## Level Studio

An editor window, **Tools / Christmas / Level Studio**, for building a day without writing code.

Two layers share the same cell grid (cell `(0,0)` lines up in both):

| Layer | Where | What you paint |
| --- | --- | --- |
| Environment | Day scene Tilemaps under `LevelWorld` | Ground, roads, background, wall collision |
| Puzzle objects | `LevelDefinition` in Level Studio | Bell, door, feast, tree, house, interactables, Past wrecks, Future hazards, entrance, picture spots |

**With the tilemap**

1. Open the day scene (Prologue / Day1 / Day2 / Day3).
2. Run **Tools / Christmas / Ensure Level Tilemaps** once if `LevelWorld` is missing — it adds Grid + Ground / Roads / Background / Collision without wiping Level Studio pieces.
3. Open **Window → 2D → Tile Palette**. Set Active Target to Ground, Roads, Background, or Collision and paint tiles there.
4. Walls that block Present go on **Collision**. When Collision exists, Level Studio Wall pieces are ignored at runtime.
5. Open **Tools / Christmas / Level Studio**, assign that day’s `LevelDefinition`, and paint puzzle pieces on the same width×height grid. Put a **Task id** on interactables (e.g. `bell`) and add a matching task below.

**Tasks**

Each task is a text line Future reads, optionally with a place picture. Tie it to a piece by matching **task id**. Present uses a normal object (bell, door, interactable) — there is no color-matching brush or tint.

**Also**

- Set Past’s wind-up time, open window, and collapse settings on the level asset.
- **Tools / Christmas / Build Game Content** regenerates default levels, placeholder art, and play scenes when they are missing.

## The play

**Prologue.** The story of the three spirits and the Christmas they have to save, followed by one small level. That level has one text task, one wreck for Past, and one highlighted danger for Future. Finishing it loads Act 1.

**Act 1, Day 1.** Its own map. Main goal: ring in Christmas Eve. Future’s tasks are a picture of the footbridge and a line to ring the bell. The beam and the bridge only stay open during Past’s short window. Future also calls one highlighted crate and one crust of snow.

**Act 2, Day 2.** A different map. Main goal: get the feast into the hall. Tasks name the living-world objects Future must relay. Rubble still has to be held open by Past. Highlighted tiles will give way if Present steps on them, and the new hole needs another wind-up.

**Act 3, Day 3.** A different map again. Main goal: light the tree. Tasks mix pictures of where to stand with a line to light the tree. Almost every approach has a highlighted fall or crumble. One gap must be restored, briefly, before Present can light the tree.

A curtain card plays between these, then the next map loads. There is no path back onto an earlier day.

## The ending

Lighting the tree completes Act 3. Then that map collapses, and the party still has to get back to the entrance of Day 3. Earlier days are already gone. Reaching the entrance ends the play.

The lights drop. A collapse front moves from the tree toward that map’s entrance. Floor behind the front is gone for everyone. Present runs. Past and Future follow.

The roles do not turn off. Paths that were only open during Past’s window are shut again, and new rubble falls in the way. Past still winds up and holds each one just long enough for Present to cross. Future’s view stays grayscale, dangers stay highlighted, and Future still calls what to avoid. The collapse front itself is visible to everyone. The hidden falls and crumble tiles are not.

If the front overtakes Present, the party is caught. The escape starts again from the moment the tree was lit, with the tasks still done. Reaching the entrance ahead of the front ends the play.
