# Kindness and Love playtest guide

These notes give the solutions. The live Studio preview shows the current props. Older map images in this folder show the first art pass. In play, each spirit sees different clues. Coordinates start at the bottom left.

Open the corresponding scene under `Assets/Scenes` and select the asset of the same name under `Assets/Levels` in **Tools / Christmas / Level Studio**. Both previous boards are preserved under `Assets/Levels/Archive`. Use a fresh room after reordering tasks because saved completion flags follow their positions in the list.

## Act 2 · Kindness

1. Past reveals the old stocking (3,5) and remembers where it was mended. Present hangs it on the post by the hearth (9,6). Future restores the new stocking (5,3) for the post by the hat (14,6). Both hangings open the hall.
2. Take the red sweets (18,5) to the bowl under the old stocking (9,4) and the yellow sweets (21,5) to the bowl under the new stocking (14,4). Try both orders.
3. Return Ivy’s red parcel (2,16) to the bed by the hat (9,17), Pip’s teddy (5,16) to the middle (12,17), and Robin’s yellow parcel (4,18) to the bed by the fireplace (15,17). A wrong bed should leave the gift in hand.
4. Future can restore the bowl of winter apples at (18,10) without Past. Past holds the crate at (18,14) and Present serves the fruit at (19,17).
5. Reveal the food at (10,11) and feed the cats at (4,12). Restore Kindness together at (4,11). Head east through the crate at (7,11), then south at (11,11) to the entrance at (11,1).

## Act 3 · Love

1. Hang the wreath from (3,5) on the west rail at (8,6), then the stocking from (5,3) on the east rail at (14,6).
2. Bring the firewood crate (12,5) and the match packet (19,11) in either order to the hearth (12,11). The rooms warm up as the party restores them.
3. Future restores the one uncrossed key packet in the southeast room. The working key varies by run and stays the same on reload. Carry it to storage at (7,11) and press E to open the gate. The front hall drops on the left at (8,4) and the right at (14,4). The east crate at (18,8) is a shortcut Past can hold.
4. Take Grandma’s scarf (2,10) from storage to the seat by her hat (1,17). Bring supper (4,19) to the stand by the kitchen fire (6,17).
5. Present reads the wish for a bow at the stocking (19,17). Past remembers red. Future sees the damaged red parcel (21,19). Take the good red parcel (21,16) to the scarf under the tree (12,15). The yellow parcel (18,16) and ornament (18,19) should have no cross and fail delivery.
6. Bring the family ornament (4,11) to the tree at (12,16). Restore Love together at (10,18). Step east to column 11, then run south through the crate at (11,14) and past the hearth to (11,1).

## What to check with players

- Only Future should see the active clue. Attempt later actions early. Check that later ghosts, keys and choice markers stay hidden. Red warnings for actual hazards should appear as Present approaches.
- Have Present walk one step past an item and stop. Try the approach from each direction. Past holds the gold mark and Future presses Q when the item glows. Check both solo tap-F and three-player holds.
- Future calls out the red crosses. Walk around them. Past holds the fallen crates at the dining room and the east shortcut, then again during the escape.
- At each shard, check that only Past sees it initially. Future restores it during the hold. Present takes it to start the chase.
- Hit a hazard with an item in hand. The party returns to the entrance, the item returns to its starting state, finished work stays done, and the hazard rearms.
- Miss a passage window. Check that the player can recover on nearby floor. During escape, deliberately get caught and retry from the shard. Confirm the final card stays up until the host returns the team to the room.

| Direct escape | Steps | Estimated run with one hold | Front reaches entrance |
|---|---:|---:|---:|
| Kindness | 17 | 5.05 s | 8.94 s |
| Love | 18 | 5.23 s | 11.28 s |

These estimates use 5.4 cells per second, a 0.7-second wind-up and 1.2 seconds for reaction and turning. The front can catch the party earlier in the route. The tightest modeled margin on each direct path is about 1.7 seconds. Actual coordination, network delay and completion times still need a live playtest.
