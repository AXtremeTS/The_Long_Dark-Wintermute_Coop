# Episode 1 co-op plan and test routes

This map comes from the serialized NodeCanvas mission graphs in the installed Windows WINTERMUTE 2.25 build. Scope graphs by episode and stage. Later episodes reuse short graph names. Do not copy another player's entire mission save, inventory, local timers or character condition.

| Route | Local prerequisite and action | Group boundary to check |
|---|---|---|
| Opening and hangar | Stage0 opens the crash intro, then the airfield flashback. Share discovery credit while keeping voice triggers personal. The stove raises a full-burn event. Cooking, water and the tiredness checks are local. | Hold scripted bed time skip until all beds are eligible and used. Wait at phone pickup and the airfield video. Everyone loads the necessary cargo and chooses optional supplies before the jacket and crash video. |
| Crash bowl | Recover from the shard, treat the wound, shelter, make a cave fire and sleep. Check food and supplies from the plane. | Wait at scripted cave sleep, then the exit to the climb. Compare post-crash timeline and wakeup on both clients. |
| Trail to Milton | Follow the scarf, case, camp and tower clues. Check the blocked exit, wildlife tutorials and approach to the town. | Confirm both players reach the transition into Milton. Avoid forcing optional discoveries. |
| Grey Mother | Host starts interactions and chooses responses. Soup, journal updates, relationship, map and weather changes can be separate subgraphs. | Compare dialogue state and available topics. Check each unlock before proceeding. |
| Supplies and tunnel | Fill the wood bin and fridge, visit the gas station and investigate the tunnel. Check both possible objective orders. | Synchronize the tunnel cinematic. Verify supply totals and mission flags on each PC. Team conditions aggregate fuel hours and pantry calories. Test partial deposits, withdrawals and save restoration. |
| Farm and bank | Enter the farmhouse, meet Hobbs, check both decision paths, find the key and code and recover the deposit box item. | Compare the prisoner dialogue and consequences. Confirm the bank quest item is delivered once. |
| Grave and departure | Complete Lily's grave and rope objectives, visit the park, descend and check the broken rope event. | Wait before leaving Milton and entering the cave. Verify the cave cinematic, scene load and exit. |
| Finale | Follow the cave exit to the encounter with Jeremiah. | Wait at the bear sequence and final mission boundary. Check the end save on each PC. |
| Optional and parallel events | Bank keys, caches, extra supplies, clothing, rabbits, plants, flare gun, Methuselah, scripted wolves and exploration dialogue. | Keep optional exploration local. Compare rewards, wildlife, injuries and mission journal separately. |

## Verification order

1. Use isolated profiles. Repeat every boundary once with the guest ahead and once with the host ahead. Delay a third player. No early scene change or repeated playback.
2. Save before each transition and cold-load with different inventory, health and clothing. Check the local scene name and mission flags before and after. Do not commit checkpoints while waiting for a graph transition.
3. Test disconnect, stale messages, a cancelled interaction and a missed prerequisite. A disconnected guest must leave. Recover using the last matching committed checkpoint.
4. Compare both branches at the farm, optional cargo combinations, alternate objective orders, and late completion of optional tasks. A successful opening test does not certify these routes.

The map describes test targets, not a completed playthrough. The runtime holds selected mandatory transitions when the corresponding local graph reaches them. It does not merge arbitrary mission variables, optional branches, wildlife, containers or all dialogue outcomes.
