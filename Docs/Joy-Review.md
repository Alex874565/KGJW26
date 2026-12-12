# Joy playtest sheet

Open Assets/Scenes/Day1.unity and select Assets/Levels/Day1.asset in Tools / Christmas / Level Studio. The 24 x 20 grid starts at the bottom left. The scene keeps its existing snow floor. Walls and fences on the board provide collision because the scene Collision map is empty. The previous board is Assets/Levels/Archive/Day1-market-backup.asset.

[View the 24 × 20 market map](Day1-map.png). This review overlay shows all pickups, hazards and the shard together.

## Intended solution

1. Enter at (11,1). Past holds the beam at (11,3). Cross north between the bandstand tables. The same opening is required on the way home.
2. Past remembers stripes at the lost shovel (5,8). Future restores it during the hold. Present compares the open stall (6,15) with two striped stalls (11,14) and (17,15). Future sees the eastern drift is unsafe. Dig the middle one to uncover the snowman.
3. The hat (20,13), scarf (8,17), carrot (17,11) and two buttons (20,10) and (13,12) can be brought to the snowman at (12,17) in any order. Past reveals the scarf, the carrot and the first pebble. Future alone can restore the hat and the second pebble. The west side of the fir, at (8,12) and (9,12), will drop. Don't cut between the fir and the cat at (15,11).
4. Restore the lights (5,5) and hang them at (9,6). Only then should Future see broken speakers at (8,4) and (12,4). Past winds the working speaker at (15,4) while Present starts the music.
5. Past reveals Joy, Future restores it and Present takes it at (13,10), also the retry cell. Run south to (13,8), west to (11,8), then south through the beam. The 11-cell route takes about 2.04 seconds at full speed plus 0.7 seconds for the hold. The front reaches the entrance center after 8 seconds at 2.5 cells/s. Turning, acceleration and latency add time.

## Three-client checks still needed

- Try both wrong drifts with the shovel. Check the same gold pulse on all three, retention on rejection and removal of the middle drift only.
- Approach each pickup from four directions. Check voice coordination, private clues and dropped-item recovery near fences.
- Miss a beam hold and retry. Check the 1.8-second window, escape reset with all 11 task flags complete and transition to Day 2.
- Trigger a hazard while carrying the scarf. Confirm the hat stays delivered and the scarf returns to ghost form. Check prop readability and whether first-time teams finish in 6–9 minutes. Compare the striped awnings with the open stall.
