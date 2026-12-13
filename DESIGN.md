# Christmas Carol co-op

A 2D top-down puzzle for three players online. The party meets in a room, chooses characters, and plays through a prologue, three acts, and an ending. Each act is one day on its own map. Present walks and does the living-world work. Past and Future follow. The ending is on the last map: it darkens and collapses, and the party has to get back to the entrance they used that day.

Present is the only walker. Past and Future follow the path behind Present. In split screen each camera follows its own spirit.

## Roles

**Present** sees the world in color. WASD or the arrow keys move the party. E uses a nearby action or picks up one real item. With an item in hand, E tries the nearest available destination or puts the item down on safe ground. A rejected choice leaves it in hand. Only Past sees missing items before the reveal. Only Future sees approaching hazards.

**Past** aims at one gold mark at a time. A wind-up opens a short window to hold a wreck aside, reveal a missing item, or wind a music box. Past sees lost objects and their memories. Future can restore a ghost during the reveal.

**Future** sees the world in grayscale. A full-color card shows one clue for the first unfinished task. Future tells the team the clue over their own voice chat. The card can change when Present picks up the item. Future sees red crosses on nearby dangers and on unsafe choices for the active task. Present walks one step past an item and stops so Future can settle over it. Future presses Q or left-clicks to restore the object underfoot. A ghost also needs Past to hold it open. Each player can right-click to place one map ping. Only Future’s ping can set off a danger.

```mermaid
flowchart TD
  TaskList[Future sees the current clue]
  FuturePlans[Future figures the tasks out and tells the party]
  PresentWalks[Present walks the safe path and does living-world tasks]
  PastFixes[Past winds up and holds a wreck open for a moment]
  HazardHits[Present walks under a fall or onto crumble ground]
  Wreck[Return to the entrance and retry the active task]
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

- **Present** moves the group and presses E to use a prop, pick up a real object, put it down, place it on a pressure plate or deliver it.
- **Past** aims at a gold mark and holds left click or F to reveal a ghost, move a wreck or wind a music box. A wreck is spent only after Present walks through the open gap. If the window closes unused, Past can try again. A pressure link can still open the passage.
- **Future** uses Q or left click to restore an eligible object underfoot. Right-clicking an armed danger triggers the fall.

Future sees nearby dangers in red. Wait until Present is clear before triggering a fall. The wreck can press a plate or become a crossing for Past to open. Getting hit sends the party back to the entrance and rearms the hazard during ordinary play. Future also sees broken props and unusable keys. An intact gift or safe drift can still be the wrong answer.

**Controls vs puzzles.** The HUD shows what you can do *right now* (Pick up, Place, Dig, Use, Hold · Freeze, Q · Make real, G · Ping). Pieces in range that accept your current action get the same soft gold pulse — it never marks which object is the “right” answer. Puzzle knowledge stays with Future’s tasks, Future-only hints, and your voice chat.

## Puzzle rules

Each day has one board. The server owns the state. Hazards check Present’s position on the server.

| Piece | What the party sees | What it does |
| --- | --- | --- |
| Fallen obstacle | A snow pile or crate visible to everyone | Past can hold it aside. The shove is spent after Present walks through. A linked plate can reopen it. |
| Fallen path | A blocked crossing | Past can move it aside. Spent after Present walks through. A linked plate can also clear the crossing. |
| Future fall | Future sees the danger first | Future can drop it from safety. A hit on Present resets the party. |
| Crumble ground | Future sees a cross first | Future can trigger the collapse. The wreck can weigh down a plate. |
| Pressure plate | A brass floor switch with a diamond that lights up | A matching connection ID controls gates and passages. |
| Present action | Lever, door, carry spot, or other interactable | Only Present can use it. Past’s window does not undo it |
| Lost item | A ghost only Past can see. It uses a sprite from the prop list, such as a toy. Future sees it only during Past’s open window | Future stands on it and clicks during that window. It stays real. Present can carry it |
| Socket | A bed, bowl, post or other destination | Present delivers the carried item whose task ID matches |
| Wind-up music box | Future sees crosses on the two broken parcels | Past winds the working box while Present starts the music |
| Shuffled Future pick | Only Future sees the candidates and crossed-out decoys | Future restores the working item and Present delivers it to the matching gate |
| Shard | Past sees a ghost ornament once the prerequisites are complete | Past reveals it, Future makes it real and Present takes it to begin the flee |

**Day goal.** The one thing that day is for, such as turning on the lights or lighting the tree. It is complete only when every task that day is done.

**Task.** The first unfinished task leads, and Future reads its clue. Tasks that share a wave are available together, so the party can choose the order. Anything outside that wave waits. Several destinations can accept an attempt so the party still needs to compare memories, landmarks and warnings. Delivering the final part credits its assembly immediately. The next clue then replaces the current one.

When every task on a day's board is done, that map collapses and the party must reach that day’s entrance. Day 1 and Day 2: reaching the entrance plays a curtain and loads the next day’s map; the previous map is gone. Day 3: reaching the entrance ends the play. The prologue teaches the escape with a briefing before its countdown starts.

A hazard sends the party back to the entrance. Items for the current task return to their starting positions and any ghost must be restored again. Completed deliveries and open gates persist. A dropped or lost key keeps its original draw. The fallen spot does not stay down. It can fall again the next time Present walks into it. If a timed passage closes on Present, the party steps back to nearby safe ground.

Puzzle studio pieces: fallen obstacle/path, future fall, crumble, lost item, socket, tool target (shovel→snow), assemble (multi-part), gate (unlocks when a task is done), future pick (apples), shard. Lost items and sockets share a task id. Assemble `needs` lists part task ids; shard `needs` lists prerequisites.

## Level Studio

An editor window, **Tools / Christmas / Level Studio**, for building a day without writing code. Sprite names and prop sizes are in [SPRITES.md](SPRITES.md).

Two layers share the same cell grid (cell `(0,0)` lines up in both):

| Layer | Where | What you paint |
| --- | --- | --- |
| Environment | Day scene Tilemaps under `LevelWorld` | Snow, road, snowy road, four wooden floors, rugs and wall collision |
| Puzzle objects | `LevelDefinition` in Level Studio | Props, wrecks, hazards, pickups, sockets, assemblies and the entrance. Each has a footprint and its own artwork scale. |

**With the tilemap**

1. Open the day scene (Prologue / Day1 / Day2 / Day3).
2. Run **Tools / Christmas / Ensure Level Tilemaps** once if `LevelWorld` is missing — it adds Grid + Ground / Roads / Background / Collision without wiping Level Studio pieces.
3. Open **Window → 2D → Tile Palette**. Set Active Target to Ground, Roads, Background, or Collision and paint tiles there.
4. Paint walls on **Collision**. A Level Studio Wall still blocks movement unless that cell already has a collision tile.
5. Open **Tools / Christmas / Level Studio**, assign the day’s `LevelDefinition` and choose a brush. Click the bottom-left cell to place it. Shift-click to adjust the footprint and art scale. Hold Alt over the board to compare the size with Present. See [SPRITES.md](SPRITES.md) for examples. Add objectives in **Tasks** and set the matching **Task ID** on their pieces.

**Level Studio**

Use **B** to paint, **V** to select, **E** to erase and **F** to fit the board. Drag to move a piece. The **Objects** and **Plates** layers let you edit either piece on a shared cell. **Piece → Use as brush** copies the selected settings. **Level** holds story, dimensions, timings and escape settings. The slider under the board previews completed tasks.

Story lines can be tagged `You:`, `Holly:`, `Musical:`, or `Narrator:` (Narrator has no name label). Enter shows the full line or advances; hold Enter for three seconds to skip.

**Pressure plates**

To build a one-door stall with a counterweight puzzle, try this setup in a test level.

1. Paint a **Fallen obstacle** across the entrance. Set **Connection ID** to `stall`, **Require** to **All plates**, **When pressed** to **Open**, and enable **Keep exit open**. Past can move the pile once to enter. After the plates reopen it and Present crosses to the opposite side, it stays open.
2. Inside, paint two **Pressure plates** with ID `stall`. Leave **Stay pressed** off. Place them far enough from the entrance that Present has to step off to leave.
3. Set the first plate to accept Present and loose items. Add a **Lost item** with **Looks like** set to **Crate**. Leave **Task ID** and **Only during task** empty so it remains usable throughout the day. Past reveals it, Future restores it and Present uses **E** to pick it up, place it on the plate or take it back. Enable **Starts real** for a simpler puzzle. A **Clue landmark** can sit on the same cell as a plate; it does not press until Present puts the matching object down in its drop ring.
4. Set the second plate to accept fallen obstacles. Switch to **Objects** and paint a **Future fall** on that plate. Leave the fall’s connection ID blank. Future can right-click the danger from safety to drop its weight onto the plate. Past can temporarily lift a fallen weight. A linked target cannot itself weigh down a plate.
5. In **Links**, toggle each plate to test the combination. Open targets fade on the board. The preview assumes the snow has fallen. Use the task slider for gate prerequisites. Test the actual route in Play, including a missed crossing and a return visit.

Use **Any plate** to let several switches open the same exit. **Close** reverses the response. **Stay pressed** latches an individual plate on first contact. Linked gates also require their usual task conditions. Use automatic collision for moving targets. Keep the controls and a recoverable weight accessible inside the room.

**Tasks**

Arrange tasks in play order with **Up** and **Down**. Give related tasks the same wave number to offer them together. Wave 0 waits its turn. Put prerequisites before the assembly or shard that needs them. Link a pickup and its destination by task ID. Use **Choice group** to let the player try other destinations. Use **Only during task** to associate a decoy or private clue with a step. Future sees **Future's clue** or a picture. Leave **While carrying** empty to keep the same clue until the step is complete. Use it when taking an item changes the question, as with the shovel. Task positions are stored as bits in existing saves, so use a new room when testing a reordered board.

For a key puzzle, give every **Future pick** the same task ID and enable **Shuffle choice** on each. Put that ID on the **Gate**. Leave **Needs** empty unless it has additional prerequisites. An automatic gate uses **Needs** alone. For music, put the task ID on the working **Wind-up music box**. Give each broken box **Fragile** and the same **Only during task** value. A wrong gift or drift can omit **Fragile** to keep it unmarked. Its missing or different task ID still prevents delivery.

**Tutorial prompts** are on in the prologue. In the acts, a clue should give the team something to infer from a memory, object or landmark. Keep control instructions in the contextual prompts. Players decide where to look and which route to take.

**Also**

- Set Past’s wind-up time, open window, and collapse settings on the level asset.
- **Tools / Christmas / Build Game Content** creates missing levels and play scenes. **Rebuild Level Recipes** overwrites all four board assets. Use **Wire Prop Art** or **Wire Tile Art** for artwork changes.

## The play

**Prologue.** The story of the three spirits and the Christmas they have to save, followed by one small level. That level has a wreck for Past, one highlighted danger for Future, and a lost toy. Past shows it, Future stands on the ghost and makes it real, and Present carries the toy to the stocking. After a short escape briefing, the party runs back to the entrance wreath to start Act 1.

**Act 1 — Shard of Joy at the Christmas market**

- Past remembers the parcel by the lost shovel. Present compares the colors by the three drifts. Future marks the unsafe west and east drifts. Dig the safe mound, then pack the snowman in the north plaza.
- Bring the hat, scarf, nose and two button stones to the snowman in any order. Past reveals the scarf, the nose the cat stole and the larger button. Future restores the hat and the smaller button.
- Hang the missing ornament in the stage wreath to light the tree. Future identifies the working red music box. Past winds it and Present starts the dance.
- Restore Joy beside the tree and run for the entrance wreath.

**Act 2 — Shard of Kindness at the orphanage**

- Past remembers mending one stocking beside the fireplace. Future restores the youngest child’s stocking, which belongs by the hat. Either can go up first. Both stockings clear the hall.
- Bring the two parcels of sweets from the pantry. Past remembers who liked berry drops and who liked lemon drops. Set each parcel in the bowl below its stocking.
- All three gifts are mixed up at once. Past remembers the owners and Future knows which beds they chose. Present matches Ivy’s red parcel to the hat bed, Pip’s teddy to the middle bed and Robin’s yellow parcel to the fireplace bed.
- Future finds a bowl of winter apples. Past holds the fallen crate so Present can serve breakfast. Feed the strays, restore Kindness beside them and flee.

**Act 3 — Shard of Love at the mansion**

- Hang the wreath and stocking on the entrance rails in either order. Bring the firewood crate and match packet to the central fireplace in either order. Stay in the middle of the front hall.
- Future identifies the one usable key packet among four. Present brings it to the storeroom gate. The correct packet is shuffled for each run.
- Take Grandma’s scarf from storage and mark the seat near her hat. Serve supper beside the kitchen fire.
- Present reads the wish in the playroom stocking. Past remembers red, the wish asks for a bow and Future sees one damaged parcel. Bring the intact red parcel to the scarf under the tree.
- Retrieve the family ornament from storage, light the tree, restore Love and flee.

There is no path back onto an earlier day. After Act 1 and Act 2 flee, a curtain names the next place.

## Flee (every act)

Each act ends the same way. When that day’s tasks are done, the lights drop and a collapse front moves from the goal area toward that map’s entrance. Floor behind the front is gone for everyone. Present runs. Past and Future follow.

The flee clock counts down to the front reaching the entrance. Present can be caught sooner. A warm glow and falling sparks show the threat even above the top of the screen. The bright moving edge marks the real boundary in each camera. The sides pulse faster as time runs out or the front approaches Present.

Present’s camera pushes in briefly, pulls back and looks ahead while running. Past and Future keep steadier framing for aiming. **Flee Camera Motion** on the Feel asset scales the movement. Set it to zero to keep standard framing with the warning effects and timer. Solo pause freezes the flee clock. In co-op the chase continues.

Past can still open wrecks. Future calls out the safe lane. The collapse front is visible to everyone and keeps moving while Past holds a crate aside.

If the front catches Present or the party hits a hazard during the flee, retry starts at the shard with completed tasks intact. Reaching the entrance loads the next map on Days 1 and 2. Day 3 ends with the epilogue and the host can take everyone back to the room.
