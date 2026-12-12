# Kindness and Love playtest guide

These are spoiler maps. They show pickup locations, hazards, cats and shards together for layout review. Players see them as their role, task and position allow. Coordinates start at the bottom left.

Open the corresponding scene under `Assets/Scenes` and select the asset of the same name under `Assets/Levels` in **Tools / Christmas / Level Studio**. Both previous boards are preserved under `Assets/Levels/Archive`. Use a fresh room after reordering tasks because saved completion flags follow their positions in the list.

## Act 2 · Kindness

[View the 24 × 21 orphanage map](Day2-map.png)

1. Past reveals the star stocking at (3,5). Future restores it and Present hangs it by the fire at (9,6). Future restores the moon at (5,3) alone. Bring it to the window peg at (14,6). The children step out of the hall once both stockings are up.
2. Reveal the berry sweet at (18,5) for the star dish at (9,4), then the mint at (21,5) for the moon dish at (14,4). The dishes sit below the stockings.
3. Return Ivy’s train (2,16) to the window bed (9,17), Pip’s bear (5,16) to the middle bed (12,17), and Robin’s kite (4,18) to the stove bed (15,17). Try the wrong bed before placing the train. Present should keep it.
4. Future can restore the winter apple at (18,10) without Past. Past holds the lintel at (18,14) and Present serves the apple at (19,17).
5. Reveal the food at (10,11) and feed the cats at (4,12). Restore Kindness together at (4,11). Head east through the beam at (7,11), then south at (11,11) to the entrance at (11,1).

## Act 3 · Love

[View the 24 × 22 mansion map](Day3-map.png)

1. Hang the garland from (3,5) on the arch at (8,6), then the stocking from (5,3) on the stair at (14,6).
2. Bring wood (12,5) and then matches (19,11) to the hearth (12,11). The rooms warm up as the party restores them.
3. Future restores the one uncrossed key in the southeast room. The working key varies by run and stays the same on reload. Carry it to storage at (7,11) and press E to open the door. The front hall drops on the left at (8,4) and the right at (14,4). The east lintel at (18,8) is a shortcut Past can hold.
4. Take the spare chair from storage (2,10) to the window side (1,17), then supper (4,19) to the stove side (6,17).
5. Compare the drawing at (19,17), Past’s memory of wheels and Future’s warning. Take the train with a bell (21,16) to (12,15). Test the wagon, handbell and fragile car as well. If a toy does not fit, step away from the destination and put it down with E.
6. Bring the family ornaments (4,11) to the tree at (12,16). Restore Love together at (10,18). Step east to column 11, then run south through the beam at (11,14) and past the hearth to (11,1).

## What to check with players

- Only Future should see the active clue. Attempt later actions early. Check that later ghosts, keys and choice markers stay hidden. Red warnings for actual hazards should appear as Present approaches.
- Have Present walk one step past an item and stop. Try the approach from each direction. Past holds the clock and Future presses Q when the item glows. Check both solo tap-F and three-player holds.
- Future calls out the red crosses. Walk around them. Past holds the beams, including the dining lintel and the east lintel, and again during the escape.
- At each shard, check that only Past sees it initially. Future restores it during the hold. Present takes it to start the chase.
- Hit a hazard with an item in hand. The party returns to the entrance, the item returns to its starting state, finished work stays done, and a wreck remains for Past.
- Miss a passage window. Check that the player can recover on nearby floor. During escape, deliberately get caught and retry from the shard. Confirm the final card stays up until the host returns the team to the room.

| Direct escape | Steps | Estimated run with one hold | Front reaches entrance |
|---|---:|---:|---:|
| Kindness | 17 | 5.05 s | 8.94 s |
| Love | 18 | 5.23 s | 11.28 s |

These estimates use 5.4 cells per second, a 0.7-second wind-up and 1.2 seconds for reaction and turning. The front can catch the party earlier in the route. The tightest modeled margin on each direct path is about 1.7 seconds. Actual coordination, network delay and completion times still need a live playtest.
