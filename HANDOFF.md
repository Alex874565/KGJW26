# KGJW26 Christmas Carol level design handoff

**Status on 12 December 2026 — design review.** We reviewed the Unity project and proposed layouts and solutions for all three acts. The proposals have not been implemented or playtested. The next step is to compare Joy with the current Day 1 board. Wait for the designer’s go-ahead before implementation, then start with Act 1 and pause for review before changing Acts 2 and 3.

**Design goal.** Three people should need to talk and make decisions together. Aim for moderate difficulty, with one memorable deduction in each act, short carries, recoverable mistakes and a familiar escape route. Increase the amount of reasoning across acts while keeping movement and timing forgiving.

## How to resume

Open KGJW26 in Unity 6000.0.70f1. This file summarizes our conversation. The original [layout brief](LEVEL_LAYOUT.md) came from Downloads. Read it alongside [DESIGN.md](DESIGN.md), [SPRITES.md](SPRITES.md) and the current Unity files. The later proposals below reflect the designer’s updated brief.

Open [the three level maps](Docs/Level-Maps.html) in a browser. Select an act, then switch between Layout, Past, Present, Future and Escape. The maps show proposed room connections and role information. Check exact coordinates against the scene before placing pieces.

### Prompt for a new Codex conversation

> Read HANDOFF.md and the linked design files. Continue the Christmas Carol co-op level review from where we stopped. Compare the latest Act 1 proposal with Assets/Levels/Day1.asset and Assets/Scenes/Day1.unity, preserve existing work, and flag missing mechanics. Keep the project at design review until I ask for implementation.

## Conversation history

**First request.** Review the existing Unity project and Act 1, check for softlocks and ensure meaningful work for all three players. The designer asked, “Present your proposed layout and intended solution before implementing anything.”

**First proposal.** During the review the working Day 1 board changed from a linear street to a market ring. The earlier linear version was in `Assets/Levels/Archive/Day1-linear-backup.asset`. We kept the ring, separated crowded pickups, restored two stone sets in the proposal, and placed a shared wreck on the way out. The first sketch grouped all three mounds in the northwest and put the working speaker in the west.

**Revised brief.** The designer supplied the required story beats for all three locations and emphasized, “They must be fun and collaborative. Not easy or boring and not too hard either”. The latest sketch spreads the snow mounds across the northern market and places the working speaker in the east. Use the three act descriptions below for the latest proposal. Names, clues, routes and target durations are still open for playtesting.

## The three roles

Present is the only walker. Present positions the party, operates stalls and devices, and carries one item at a time. Past sees lost objects and can hold one ghost or wreck at a time. Future interprets clues, sees danger and materializes an item while standing over it. Future can also pick certain objects without Past. The team coordinates by voice.

## Act 1 Joy

**Christmas market · 24 × 20 · target 6–9 minutes.** The central tree connects a western tool stall, northern snowman plaza, eastern produce and hat stalls, and a southern bandstand. Keep a safe route around the snow and optional falling loads.

**Snow.** Past finds a shovel under a striped awning. Future knows good snow was sheltered like the shovel. Present compares three drifts. The open stall has firm snow, the east striped stall has hollow snow and the central striped stall has firm snow. Future rules out the east. Present digs at the central stall. This provides the snow and opens a shortcut to the plaza. Only the correct mound may consume the shovel.

**Snowman.** Future finds the hat. Past reveals the forgotten scarf by a bench. Present buys the carrot. Past remembers old stones near the grocer and Future sees new stones by the tree. Present collects both sets. Accept the pieces in any order and keep the finished snowman out of the walking lane.

**Celebration.** Past locates the wiring break. Present repairs the lights and switches on the east speaker, the only one Future sees will work. The snowman, lights and music unlock Joy. Run south from the tree through the bandstand. Past holds the same beam the team crossed on entry.

## Act 2 Generosity

**Orphanage · 24 × 21 · target 8–12 minutes.** Stockings from the closet belong at the mantel. Future knows the star stays warm by the fire and the moon watches the snow by the window. Past finds the missing pantry sweets. Present hangs and fills the stockings. Hanging both opens the children’s hallway permanently. All opening objectives are accessible downstairs.

**The children changed beds.** Past remembers Ivy’s train, Pip’s bear and Robin’s kite. Future knows Pip sleeps in the middle and Ivy watches the snow. Present reads the room and returns the train to the window bed, the bear to the middle and the kite to the stove. Keep the destinations visually neutral so the team has to compare clues. A wrong delivery leaves the toy recoverable.

**The last guest.** Present positions Future to pick winter apples in the yard, then serves them in the dining room. Past finds food for the abandoned pet house. Filling the bowl brings the stray cats. Once every objective is complete, collect Generosity there and escape across the fallen beam through the open hall and mantel.

## Act 3 Love

**Mansion · 24 × 22 · target 10–15 minutes.** The house warms as the team restores it. Past finds decorations in the closet, Future identifies their destinations and Present hangs them. Past remembers the firewood, Future finds dry matches in the study and Present lights the hearth. A fallen shelf gives Past a timed shortcut.

**Tree and dinner.** Future distinguishes a usable key among four shuffled keys. Only ornament storage depends on it. Past recognizes the family ornaments and the former chair positions. Future determines where food belongs. Present decorates the tree and sets the table.

**The gift.** Past remembers a toy that rolled. Present finds a drawing of a bell. Future sees the bell car will break. The choices are a wooden train with a bell, the fragile bell car, a plain wagon and a handbell. Every pair of clues leaves two choices. All three identify the train. Place it under the tree, take Love once the house is restored and escape past the hearth to the foyer.

## What still needs work

- [Level Studio](Assets/Scripts/Editor/LevelStudioWindow.cs) edits [LevelDefinition](Assets/Scripts/Puzzle/LevelDefinition.cs) assets on the same grid as the scene tilemaps. Preserve existing boards and use separate graybox copies for experiments. [Rebuilding recipes](Assets/Scripts/Editor/ContentBuilder.cs) can overwrite authored assets. [Painting tilemaps](Assets/Scripts/Editor/PaintLevelTilemaps.cs) can affect multiple scenes.
- [LevelDirector](Assets/Scripts/Puzzle/LevelDirector.cs) handles interactions and task completion on the server. [GameFlow](Assets/Scripts/Flow/GameFlow.cs) synchronizes state and retries. [PieceView](Assets/Scripts/Puzzle/PieceView.cs) handles piece visibility and collision. [Stage](Assets/Scripts/Flow/Stage.cs) displays Future’s task clues.
- At review time, [Day 1](Assets/Levels/Day1.asset) had one `rocks` task. Split it into two independent tasks, then update the snowman requirements. Digging and buying the carrot currently credit tasks directly. A wrong mound must never accept the shovel. All tasks, including the shard, must complete for collapse to begin.
- [Day 2](Assets/Levels/Day2.asset) and [Day 3](Assets/Levels/Day3.asset) already contain many of the requested pieces. Check how clues are actually shown. The `futureHint` field was stored but had no visible runtime display in the reviewed version. Toy sockets, pickup highlights and a single ghost amid visible decoys can reveal answers. Private memories, key shuffling, the cat arrival and gradual visual changes still need review.

### Recovery and playtest notes

- Falling or triggering a hazard currently reloads the day on retry. Collapse retries retain completed tasks. Keep hazards avoidable. The runtime drops an item in front of Present, so check that dropped items can be recovered near walls and closed wrecks.
- Reserve a clear 3 × 3 area for positioning Future. For a northward approach to a ghost at (x, y), try stopping Present at (x − 1, y + 1). Test all four directions. Past must release one hold before starting another. Never require a ghost reveal while holding a passage open.
- At review time, Present moved at up to 5.4 cells/s. The Act 1 wind-up was 0.7 s, the open window 1.4 s and collapse speed 1.15 cells/s. A speed of 2.5 was suggested for testing the shorter market escape. The actual collapse starts above the top row. Put the retry cell on open floor near the shard.

The schematic maps passed basic reachability checks. Still test the real colliders, last-part delivery in different orders, missed holds, wrong choices, escape resets and difficulty with three clients. The designer is handling Git separately.
