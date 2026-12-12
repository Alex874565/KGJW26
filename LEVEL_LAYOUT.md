# Christmas Carol Co-op — Level Layout Specification
Companion to DESIGN.md | Game jam scope | Draft for Cursor

## Instruction to Cursor
Read DESIGN.md, SPRITES.md and existing Level Studio, LevelDefinition, tilemap and puzzle scripts before implementing. Build the following graybox layouts using existing tools and mechanics. Do not redesign the game, add new abilities, change networking or overwrite existing authored levels without preserving a copy. Implement Act 1 first and stop for review before building Acts 2–3. Expose timings and positions in the existing editor; do not hardcode puzzle-specific logic where existing data can express it.

## Design target
Each act must contain a short reasoning puzzle, a cooperative timing/positioning challenge and an escape through a recognizable layout. Avoid repetitive fetch quests: keep item deliveries short, keep meaningful landmarks visible, and use walls to create choices rather than a maze for its own sake. Only Present moves; Past and Future trail behind. All tasks remain visible to Future. Use existing task IDs, dependencies, interactions and hazards.

## Drawing conventions
These diagrams are topology sketches, not exact tile coordinates. Each line is a traversable corridor; blank space between branches is blocked by walls/buildings. Room boxes denote playable zones. W = existing wreck, H = Future-only hazard, G = task gate, E = entrance, * = shard. Each junction needs enough room for the entire party to turn and reverse. Cursor should measure actual collider size, follower offset, interaction range and open window before converting diagrams to tiles.

### Standard spatial rules
- Begin with 3-tile-wide corridors and 5×5-cell rooms as provisional dimensions; widen where follower formation requires it.
- Wrecks must span the intended passage (no walking around the collider).
- Hazards must have a recognizable safe bypass or be recoverable after triggering. Never put an unavoidable hazard on the only path.
- At each ghost, provide a safe stopping position for Present such that Future overlaps the ghost while Past can still activate it. Test all approach orientations.
- A temporary passage must remain open long enough for intended crossing at normal speed, including interaction and network latency.
- Avoid putting objects directly on hazard tiles, sockets in chokepoints, or decorative props over clue-bearing landmarks.
- When all tasks are complete, trigger the original collapse flow. Preview each escape route and ensure it is feasible given Past's wind-up and reset timing.

## Act 1 — Shard of Joy: Market
A compact ring around a central Christmas tree, with a north snowman plaza and south entrance.

```text
              [SNOWMAN PLAZA]
              /              \
        [Snow mounds]       [Hat + scarf]
             | W1             | H1
        [Shovel stall]------[TREE *]------[Stones ghost]
             |                |                |
             H2             [Carrot]           W2
             |                |                |
             +--------[SPEAKER/LIGHTS]--------+
                              |
                              E
```

Topology intent: west and east market lanes form a loop via the plaza and southern junction. The tree is a landmark, not a blocking chokepoint. W1 and W2 are independent reversible wrecks. H1/H2 are short hazard segments with safe space before them; do not cover the entire ring with hazards.

| Zone | Pieces | Purpose |
|---|---|---|
| South junction | Entrance, lights, speaker | Early orientation; final return path |
| West stall | Shovel | Tool retrieval |
| NW snow area | Correct snow mound and visual decoy mounds if supported | Future clue identifies the correct target |
| North plaza | Snowman assembly | Central delivery hub for nearby components |
| NE stall | Hat, scarf | Two short retrieval trips |
| East stall | Lost stones | Past/Future materialization |
| Central stall | Carrot | Easy nearby component |
| Tree | Shard of Joy | Requires all day tasks |

### Intended play
1. At entry, Future reads the task list and points out the market landmarks. Present locates the shovel.
2. Future identifies the correct mound from a clue (e.g. snow beside the stall with a distinctive existing prop); Present clears it. Past holds W1 if taking the western shortcut.
3. Build the snowman near the north plaza. Present transports each component individually; place hat, scarf and carrot within a short walk from assembly.
4. To recover stones, Past exposes their ghost while Present positions Future on it. Put safe stopping space beyond the ghost, not inside H1.
5. Present turns on speaker and lights. All prerequisite tasks unlock the shard by the tree.
6. Escape: return south through the market junction. Place one escape wreck on the direct lane and one clearly avoidable future hazard at the alternative lane, if existing escape configuration supports it.

### Why this is a puzzle
The snow mound clue requires observation, the ring creates meaningful route choices, and the ghost requires all three players to coordinate. Do not make players cross the same wreck for every snowman component.

## Act 2 — Shard of Generosity: Orphanage
A small building with a gated hall, two bedrooms, playroom, dining room and kitchen. Use an internal loop to avoid repeated corridor trips.

```text
      [Bedroom A]-----[North hall]-----[Bedroom B]
          | W1              | H1            |
      [Playroom]------------+---------[Dining room]
      Lost toys                          Children
          |                                 |
          +-----------[G: children]---------+
                            |
        [Stockings]-----[Entry hall]-----[Kitchen]
                                          Candy / bowl *
                            |
                            E
```

### Puzzle sequence
- First stocking: place the stocking and its task source in the initial accessible area. Completing it opens the existing children gate. No prerequisite lies beyond the closed gate.
- Stockings/candy: recover candy via Past and Future in or near the kitchen and fill the relevant stockings. Keep the two rooms close.
- Toy matching: use existing toy sprites and room hints. Future sees hints such as a child who likes journeys or cuddly animals; Present describes visible toys and room props. Every toy has exactly one logically supported destination. Use the existing matching task ID system. Use two or three toys depending on current assets.
- Position the playroom ghost pickup near its doorway with a safe maneuvering area. Do not require Past to hold W1 and reveal a ghost simultaneously.
- Winter apples: locate existing Future-pick pieces near the dining room or a small courtyard connected to the north hall. Present feeds children after the existing pick interaction.
- Pet bowl: keep kitchen accessible from entry hall; completing it and the other prerequisite tasks reveals the shard via the existing cats sequence.
- Escape: from shard to entrance through entry hall; if this is too short, place the shard in an adjoining north room only if consistent with existing cat presentation. Add a short timed obstruction or an unsafe shortcut during collapse, not an unavoidable dead end.

### Why this is a puzzle
The party interprets asymmetric room clues, restores objects together and decides delivery order. The gate provides a clear progression rather than arbitrary maze navigation.

## Act 3 — Shard of Love: Mansion
A compact house with a central hall and a west/east loop. The fireplace is the narrative and visual anchor; the entrance remains recognizable from the hall.

```text
       [Storage]------[Fireplace room]------[Study]
        Firewood            |             Lost matches
          | W1              | H1               |
       [Dining room]----[Main hall]-----[Drawing room]
        Empty chair         |             Decorations
          |                 |                 W2
          +-------------[Vestibule]----------+
                            |
                         Door / E
```

### Puzzle sequence
1. Future's clue identifies that the house needs warmth. Present locates the fireplace and its existing requirements.
2. Firewood from storage and matches from study are brought to the fireplace in separate trips using the existing assembly/prerequisite handling. Past reveals the lost matches; Future materializes them. Place the ghost and wreck separately.
3. The direct north route is short but has a visible-to-Future hazard; the loop offers a safe route or a Past-assisted shortcut. Ensure every item can reach the fireplace without mandatory hazard activation.
4. Decorations use existing pieces, preferably close to the fireplace or drawing room. Do not add a new decoration system simply to fill space.
5. Empty chair, door and spirit cutscene remain the existing love beats. If not implemented, reserve their locations and report missing functionality instead of inventing new gameplay requirements.
6. Place shard at fireplace or the existing story endpoint. Escape uses previously learned corridors, requiring Future to call a safe lane and Past to open a wreck before the party reaches the entrance.

## Escape design checklist (all acts)
- Front progresses from goal area toward entrance; verify every planned safe route stays ahead of it.
- Escape starts with tasks completed and can restart from that state.
- Confirm entrance is reachable, no dependency points back into collapsed space, and existing one-window limit is respected.
- Measure time: walking + required channels + interaction margin. Set collapse duration above that time with a reasonable playtest margin.
- Never rely on the party moving faster than actual controller speed or a future character moving independently.

## Implementation and validation
1. Inspect existing assets and scripts; identify exact existing piece types and task IDs. List unsupported proposed interactions instead of inventing replacements silently.
2. Save current level assets/scenes or create graybox variants using the established project workflow.
3. Build Act 1 tilemap collision and Level Studio pieces; maintain shared cell origin. Use neutral floor and clear landmarks; defer art.
4. Validate task prerequisites as an acyclic dependency graph, with every required target reachable before its gate unlocks. Check every item/socket pair.
5. Test all three actual clients: Present movement/interaction, Past channel and expiry, Future ghost hit and hazard information, carrying limits, and escape reset.
6. Report altered files, exact level dimensions, numbered coordinates for key pieces, and any unverified assumptions. Pause for designer approval.
7. Only then repeat for Act 2 and Act 3.

## Designer review prompts
- Can the players explain why a route or destination is correct, rather than brute-force guessing?
- Does each role have meaningful input at least once per major objective?
- Are repeated walks shorter than the interesting interactions?
- Did a hazard create a recoverable mistake rather than a softlock?
- Is the return route understandable without verbal walkthrough?
- Can the designer adjust walls, piece positions, clue text and timing in Unity without changing code?

These are initial layout proposals, not playtested levels. The designer should choose clue wording and adjust map scale after seeing the graybox. Existing DESIGN.md takes precedence for mechanics.
