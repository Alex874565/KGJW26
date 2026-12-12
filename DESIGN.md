# Christmas Carol co-op

A 2D top-down puzzle for three players online. The party meets in a room, chooses characters, and plays through a prologue, three acts, and an ending. Each act is one day on its own map. Present walks and does the living-world work. Past and Future follow. The ending is on the last map: it darkens and collapses, and the party has to get back to the entrance they used that day.

Present is the only walker. Past and Future follow the path behind Present. In split screen each camera follows its own spirit.

## Roles

**Present** sees the world in color. WASD or the arrow keys move the party. E uses a nearby action or picks up one real item. With an item in hand, E tries the nearest available destination or puts the item down on safe ground. A rejected choice leaves it in hand. Only Past sees missing items before the reveal. Only Future sees approaching hazards.

**Past** aims at one clock at a time. A wind-up opens a short window to hold a wreck aside, reveal a missing item, or power a speaker. Past sees lost objects and their memories. Future can restore a ghost during the reveal.

**Future** sees the world in grayscale. A full-color card shows one clue for the first unfinished task. Future tells the team the clue over their own voice chat. The card can change when Present picks up the item. Future sees red crosses on nearby dangers and on unsafe choices for the active task. Present walks one step past an item and stops so Future can settle over it. Future presses Q or right-clicks the glowing item to make it real. A ghost also needs Past to hold it open. Each player has one map ping (G or middle mouse). Ping a danger to share the X with Past so Past can freeze it while Present crosses.

```mermaid
flowchart TD
  TaskList[Future sees the current clue]
  FuturePlans[Future figures the tasks out and tells the party]
  PresentWalks[Present walks the safe path and does living-world tasks]
  PastFixes[Past winds up and holds a wreck open for a moment]
  HazardHits[Present walks under a fall or onto crumble ground]
  Wreck[Return to the entrance and leave a new wreck]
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

**Movement.** One tile is one world unit. Present accelerates to 4.48 tiles per second for short moves. After two continuous tiles the pace increases smoothly, reaching 5.4 by the fourth tile. Stopping or turning sharply resets that build-up. Flees use the full pace from the first move. Diagonals have the same speed as straight travel. On the 24-tile-wide acts a clear 21-tile crossing takes about four seconds.

Tune **Short Move Pace**, **Short Move Tiles**, acceleration, braking and turn acceleration on the Feel asset. Present’s camera looks slightly ahead. In narrow panes Future’s camera also keeps Present in view to give the player time to call out hazards. Past’s aim stays centered on Past.

- **Present** moves the group and presses E to use a prop, pick up one real object, put it down or deliver it. G or middle mouse places that player's one ping.
- **Past** aims at a clock and holds left click or F for beams and ghosts. Solo and the two-role player can tap F to latch until the window ends or tap again to release. A pinged danger freezes with F alone — no mouse aim. G or middle mouse places Past's one ping.
- **Future** uses Q to restore an eligible object underfoot. Right-click selects a specific eligible object. G or middle mouse places Future's one ping — on a danger, that shares the X so Past can freeze it.

Future sees nearby dangers in red. A ping on one shares the X with Past; Past freezes it so Present can cross. Present can also walk around unmarked hazards. A triggered hazard becomes a wreck that Past can reopen. Broken props and wrong choices keep their private crosses.

**Controls vs puzzles.** The HUD shows what you can do *right now* (Pick up, Place, Dig, Use, Hold · Freeze, Q · Make real, G · Ping). Pieces in range that accept your current action get the same soft gold pulse — it never marks which object is the “right” answer. Puzzle knowledge stays with Future’s tasks, Future-only hints, and your voice chat.

## Puzzle rules

Each day has one board. The server owns the state. Hazards check Present’s position on the server.

| Piece | What the party sees | What it does |
| --- | --- | --- |
| Fallen obstacle | Visible to everyone | Open only while Past’s window is active on it. Then it blocks again |
| Fallen path | A visible hole | Solid only while Past’s window is active on it. Then the hole returns |
| Future fall | Future sees the danger first. Marking it shares the X | Unless frozen by Past, it falls when Present walks underneath |
| Crumble ground | Future sees cracks first. Marking shares the X | Unless frozen by Past, it gives way under Present |
| Present action | Lever, door, carry spot, or other interactable | Only Present can use it. Past’s window does not undo it |
| Lost item | A ghost only Past can see. It uses a sprite from the prop list, such as a toy. Future sees it only during Past’s open window | Future stands on it and clicks during that window. It stays real. Present can carry it |
| Socket | A bed, plate, peg or other destination | Present delivers the carried item whose task ID matches |
| Speaker | Future sees crosses on broken units | Past restores power while Present starts the music |
| Shuffled Future pick | Only Future sees the candidates and crossed-out decoys | Future restores the working item and Present delivers it to the matching gate |
| Shard | Past sees it after the prerequisites are complete | Past reveals it, Future makes it real and Present takes it to begin the flee |

**Day goal.** The one thing that day is for, such as turning on the lights or lighting the tree. It is complete only when every task that day is done.

**Task.** The first unfinished task leads, and Future reads its clue. Tasks that share a wave are available together, so the party can choose the order. Anything outside that wave waits. Several destinations can accept an attempt so the party still needs to compare memories, landmarks and warnings. Delivering the final part credits its assembly immediately. The next clue then replaces the current one.

When every task on a day's board is done, that map collapses and the party must reach that day’s entrance. Day 1 and Day 2: reaching the entrance plays a curtain and loads the next day’s map; the previous map is gone. Day 3: reaching the entrance ends the play. Prologue has no collapse — finishing its teach loads Act 1.

A hazard sends the party back to the entrance. Items for the current task return to their starting positions and any ghost must be restored again. Completed deliveries and open gates persist. A dropped or lost key keeps its original draw. The fallen spot does not stay down. It can fall again the next time Present walks into it. If a timed passage closes on Present, the party steps back to nearby safe ground.

Puzzle studio pieces: fallen obstacle/path, future fall, crumble, lost item, socket, tool target (shovel→snow), assemble (multi-part), gate (unlocks when a task is done), future pick (apples), shard. Lost items and sockets share a task id. Assemble `needs` lists part task ids; shard `needs` lists prerequisites.

## Level Studio

An editor window, **Tools / Christmas / Level Studio**, for building a day without writing code. Sprite names and prop sizes are in [SPRITES.md](SPRITES.md).

Two layers share the same cell grid (cell `(0,0)` lines up in both):

| Layer | Where | What you paint |
| --- | --- | --- |
| Environment | Day scene Tilemaps under `LevelWorld` | Snow, road, snowy road, wooden floor, plus background and wall collision |
| Puzzle objects | `LevelDefinition` in Level Studio | Props, wrecks, hazards, pickups, sockets, assemblies and the entrance. Each has a footprint and its own artwork scale. |

**With the tilemap**

1. Open the day scene (Prologue / Day1 / Day2 / Day3).
2. Run **Tools / Christmas / Ensure Level Tilemaps** once if `LevelWorld` is missing — it adds Grid + Ground / Roads / Background / Collision without wiping Level Studio pieces.
3. Open **Window → 2D → Tile Palette**. Set Active Target to Ground, Roads, Background, or Collision and paint tiles there.
4. Walls that block Present go on **Collision**. When Collision exists, Level Studio Wall pieces are ignored at runtime.
5. Open **Tools / Christmas / Level Studio**, assign the day’s `LevelDefinition` and choose a brush. Click the bottom-left cell to place it. Shift-click to adjust the footprint and art scale. Hold Alt over the board to compare the size with Present. See [SPRITES.md](SPRITES.md) for examples. Give each usable prop a **Task id** and add the matching task below.

**Tasks**

Arrange tasks in play order with **Up** and **Down**. Give related tasks the same wave number to offer them together. Wave 0 waits its turn. Put prerequisites before the assembly or shard that needs them. Link a pickup and its destination by task ID. Use **Choice group** to let the player try other destinations. Use **Only during task** to associate a decoy or private clue with a step. Future sees **Line** or a picture. Leave **While carrying** empty to keep the same clue until the step is complete. Use it when taking an item changes the question, as with the shovel. Task positions are stored as bits in existing saves, so use a new room when testing a reordered board.

For a key puzzle, give every **Future pick** the same task ID and enable **Shuffle working choice** on each. Put that ID on the **Gate**. Leave **Needs** empty unless it has additional prerequisites. An automatic gate uses **Needs** alone. Put the music task ID on the working **Speaker** and give each broken speaker **Fragile** and the same **Only during task** value.

**Tutorial prompts** are on in the prologue. In the acts, a clue should give the team something to infer from a memory, object or landmark. Keep control instructions in the contextual prompts. Players decide where to look and which route to take.

**Also**

- Set Past’s wind-up time, open window, and collapse settings on the level asset.
- **Tools / Christmas / Build Game Content** regenerates default levels, placeholder art, and play scenes when they are missing.

## The play

**Prologue.** The story of the three spirits and the Christmas they have to save, followed by one small level. That level has a wreck for Past, one highlighted danger for Future, and a lost toy. Past shows it, Future stands on the ghost and makes it real, and Present carries the toy to the stocking. Finishing it loads Act 1. No collapse.

**Act 1 — Shard of Joy at the Christmas market**

- Uncover the snowman. Past remembers stripes, Present can read the awnings and Future sees the unsafe drift.
- Return the hat, scarf, carrot and two stone buttons, in any order. Past reveals the scarf, the carrot the cat hid, and the first pebble. Future restores the hat and the second pebble. The west side of the fir will drop. The fence gap there is Past’s shortcut.
- Bring the lights back to the bandstand. Future identifies the working speaker, Past restores its power and Present starts the dance.
- Restore Joy beside the fir and run for the market gate.

**Act 2 — Shard of Kindness at the orphanage**

- The star and moon stockings are both out. Past reveals the star, Future restores the moon, and either can be hung first. Hanging both clears the hall.
- Both sweets are in the pantry. Put each on the plate beneath its stocking.
- All three toys are mixed up at once. Past remembers the owners and Future knows their sleeping arrangements. The playroom door and the upstairs door each have a weak side.
- Future picks the apples. Past holds the dining lintel so Present can bring them in. Then feed the strays, restore Kindness beside the cats, and flee.

**Act 3 — Shard of Love at the mansion**

- Hang the garland and the stocking in either order. The logs and the matches can be brought to the hearth in either order. Stay in the middle of the front hall. The east lintel is a shortcut Past can hold.
- Future finds the usable brass key. Present brings it to the storeroom and unlocks the door.
- Retrieve Grandma’s chair from storage. Give her a view of the snow and keep supper warm.
- Choose a gift using the drawing, Past’s memory of wheels and Future’s warning about the fragile toy.
- Return for the ornaments and decorate the tree. Restore Love, then flee to the mansion entrance for the epilogue.

There is no path back onto an earlier day. After Act 1 and Act 2 flee, a curtain names the next place.

## Flee (every act)

Each act ends the same way. When that day’s tasks are done, the lights drop and a collapse front moves from the goal area toward that map’s entrance. Floor behind the front is gone for everyone. Present runs. Past and Future follow.

The flee clock counts down to the front reaching the entrance. Present can be caught sooner. A warm glow and falling sparks show the threat even above the top of the screen. The bright moving edge marks the real boundary in each camera. The sides pulse faster as time runs out or the front approaches Present.

Present’s camera pushes in briefly, pulls back and looks ahead while running. Past and Future keep steadier framing for aiming. **Flee Camera Motion** on the Feel asset scales the movement. Set it to zero to keep standard framing with the warning effects and timer. Solo pause freezes the flee clock. In co-op the chase continues.

Past can still open wrecks. Future calls out the safe lane. The collapse front is visible to everyone and keeps moving while Past holds a beam.

If the front catches Present or the party hits a hazard during the flee, retry starts at the shard with completed tasks intact. Reaching the entrance loads the next map on Days 1 and 2. Day 3 ends with the epilogue and the host can take everyone back to the room.
