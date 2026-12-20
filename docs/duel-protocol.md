# Duel policy protocol v1

A scripted Red Alert duel can select the `external` bot for either or both map slots. The trainer listens on IPv4 loopback before starting OpenRA. OpenRA opens a TCP connection for each external slot and keeps it through successive episodes in the same process. For two external slots, the trainer must serve both connections independently so the game loop can synchronously query each policy.

The 24 x 24 clear arena starts a stock Flak Truck in Multi0 at cell (9, 12) and a stock V2 Launcher in Multi1 at (14, 12). Fog is off and the map is fully explored. The duel-auto bot issues no orders. Its unit uses the stock AI stance, AttackAnything. Destroying the opposing unit wins. Reaching the tick limit with both units alive gives a draw.

## Duel Dodge

Use `Launch.Map=duel-dodge` with `Launch.Bots=Multi0:external,Multi1:duel-auto` for the sustained dodge task. The 24 x 24 arena has dry land in columns 1 through 10 and water in columns 11 through 24. Fog is disabled. Multi0 controls a stock Tesla Tank and Multi1 controls a stock Cruiser. A unit death ends the match. If both units survive until the tick limit, the match is a draw. The example's 3000-tick limit also works for this map.

The map script draws from the seeded world RNG. The tank starts at x=9 or 10, y=5 through 20. The cruiser starts at x=16 and at most one row above or below the tank. It holds fire for 6 through 36 ticks and then uses its stock AI stance, `AttackAnything`. Its two turrets start at body-relative facings 0 and 384, so their two-shell bursts can arrive separately. The map uses the stock unit and weapon rules.

For a trainer using protocol v1:

- Select the tank's ground weapon `TTankZap` by name or supported target. It has range 7168 world units and a 120-tick reload. Once fired, it applies damage on its first effect tick. The cruiser's `8Inch` shells take time to travel and keep their launch-time destination.
- Read the own actor's `terrain` patch to mask moves onto water. A two-cell offset selects an entry directly in the 5 x 5 patch. The action indices and coordinate units are unchanged.
- Consume the variable-length `projectiles` list. The cruiser has two turrets and each fires a two-round burst, so an encoder that retains only two bullets can discard incoming shells. Each observation contains every currently visible Bullet. A decision at interval 2 spans two simulation ticks.

## Duel Mirror

Use `Launch.Map=duel-mirror` for a symmetric Flak Truck duel. The 24 x 24 clear arena starts a stock Flak Truck at (9, 12) for Multi0 and at (16, 13) for Multi1. The positions and opposite body facings are related by a 180-degree rotation around the playable area's center. Both slots use the same stock unit, weapon, and faction rules. Fog is off and the map is fully explored. If only one unit survives, its slot wins. Simultaneous destruction gives each slot a loss in the engine result and end frame. Reaching the tick limit with both units alive gives a draw in the end frame. You can select `duel-auto` for either slot to let the unit use stock auto-targeting without issuing orders.

Build OpenRA and install Red Alert assets in the support directory. To compare two external policies, start a listener for each slot before launching the match. Each listener handles observations and episode-end frames on its own connection. Run this example from the repository root in PowerShell.

```powershell
$env:OPENRA_POLICY_PORT_Multi0 = '47001'
$env:OPENRA_POLICY_PORT_Multi1 = '47002'
$support = Join-Path $PWD 'Support/rl'
dotnet bin/OpenRA.dll Game.Mod=ra Game.Platform=Null "Engine.EngineDir=$PWD" "Engine.SupportDir=$support" Launch.Map=duel-mirror Launch.Spectate=true Launch.Bots=Multi0:external,Multi1:external Launch.Unthrottled=true Launch.Seed=123 Launch.MaxTicks=3000 Launch.Episodes=2 "Launch.ResultFile=$support/mirror.jsonl" "Launch.SyncTrace=$support/mirror.csv"
```

Scripted matches that record a result on this map end on the same simulation tick as the victory condition, including when the game runs in a window. For live observation, omit both `Game.Platform=Null` and `Launch.Unthrottled=true`. Keep `Launch.Spectate=true` and add `Graphics.Mode=Windowed Graphics.WindowedSize=1280,800 Launch.SpectatorControls=true`. The observer starts with an overview of the playable area and can switch between 1×, 2×, 4×, 8×, 16×, 20×, 40×, and MAX in the sidebar. Saved replays offer the same speeds plus pause and resume. MAX uses the minimum tick interval (1 ms); actual throughput depends on the host. In Red Alert, the speaker button toggles the same audio setting as the mute hotkey. These controls change wall-clock pacing only. The lobby game speed, simulation ticks, and external-policy decision cadence stay fixed.

Use fresh output paths for a repeat and keep the build, map, seed, tick settings and per-slot action sequence fixed when comparing sync traces. For policy comparisons, repeat the same seed set with the policies assigned to the opposite slots and interpret each result relative to policy assignment.

## Economy Easy

Use `Launch.Map=economy-easy` with `Launch.Bots=Multi0:external,Multi1:normal` to continue the economy task against a defended outpost. Multi0 starts with zero credits, a construction yard, a power plant, a refinery, and an idle harvester. The seed selects the harvester's starting cell and the outpost's location. Multi1 starts with a damaged power plant, a barracks, a rifle infantry defender, and 100 credits. The normal bot can spend those credits to train one more rifle infantry. The outpost has no source of income or repair. Stock conquest ends when either side loses all required units and structures, with short game disabled.

## Economy Timing and Economy Invest

Both maps use `Launch.Bots=Multi0:external,Multi1:normal`. On `economy-timing`, Multi0 must harvest and build a barracks. A seed selects a nearby exposed outpost or a distant outpost with two rifle infantry guards. The outpost's barracks periodically receives funds for native rifle production, and standard conquest counts units and buildings.

On `economy-invest`, Multi0 starts with a harvester, refinery, barracks, war factory, and 500 credits. The war factory can build a second harvester for 500 credits, which is also the price of five rifle infantry. Multi1 starts with no credits and uses its own harvester's income for native rifle production. The seed selects whether the opponent starts with a damaged barracks or a repaired barracks guarded by five rifle infantry. Surviving rifles start advancing toward the opposing base 30 game seconds in, and new rifle infantry follow. Short-game conquest counts required buildings. An external tick cap can stop a game sooner. Vary `Launch.MaxTicks` on the same seeds to compare one opening across time horizons.

## Economy Mirror

Use `Launch.Map=economy-mirror` with `Launch.Bots=Multi0:external,Multi1:external` for head-to-head economy training. Each Soviet slot starts with 500 credits, a full-health power plant, refinery, barracks, war factory, and one harvester. The map reflects the bases and ore across the center line, with an equally long route from each harvester to the nearest ore and back to its refinery's south dock. Both slots can spend their starting cash on a second harvester or five rifle infantry. Production, harvesting, and short-game conquest run through the engine, with no scripted reinforcements or income. Start an external-policy listener per slot as in Duel Mirror. Choose `normal` for an AI-controlled slot, and use `Launch.MaxTicks` to cap an episode.

## Economy League

Each side starts with 4,000 credits and the same Soviet construction yard, power plant, barracks, refinery, and harvester. Infantry production is available immediately. The building queue can produce a war factory for 2,000 credits. Place the completed factory to unlock the vehicle queue. Harvesting, placement, build times, prerequisites, power, and short-game conquest use the engine's normal rules.

Use a map directory name from the table as `Launch.Map` with `Launch.Bots=Multi0:external,Multi1:external`. Both slots share the map's locked visibility settings. The full-vision maps are fully explored with fog disabled. The fog maps require scouting and reveal only what the player's actors can see. Each pair shares the same terrain, ore, neutral obstacles, and bases. The maps mirror playable geometry across the center column. Native pathing and frame order can still produce side differences, so pair each comparison with a swap of policy assignments.

| Split | Full vision | Fog and unexplored terrain | Playable area |
| --- | --- | --- | --- |
| Development | `economy-league-crossroads` | `economy-league-crossroads-fog` | 35 × 27 |
| Development | `economy-league-basin` | `economy-league-basin-fog` | 37 × 29 |
| Final evaluation | `economy-league-fork` | `economy-league-fork-fog` | 39 × 31 |
| Final evaluation | `economy-league-ridge` | `economy-league-ridge-fog` | 41 × 29 |

Reserve both Fork and Ridge layouts for final evaluation, including their full-vision variants. To record the engine's map UID, set `ENGINE_DIR` to the repository root and run `dotnet bin/OpenRA.Utility.dll ra --map-hash mods/ra/maps/<map-directory>`. The UID can also be supplied directly as `Launch.Map`.

`economy-league-two-routes-fog` is a standalone 51 × 47 scouting map with the same Economy League start. A central forest separates the main approach near row 16 from the southern flank near row 34. At the center column, the clear approaches are separated by 13 forest cells, beyond the sight range of ground scouts. Both sides start with a harvester next to starter ore and have access to ore along both approaches. Terrain, ore, and starting movement-blocking footprints mirror across column 26. Structures keep their stock orientation, targeting offsets, and production exit selection. Defender deployments follow the players' orders during the match.

## FFA League

Free-for-all league maps are generated, not shipped. With `ENGINE_DIR` set to the repository root, run `dotnet bin/OpenRA.Utility.dll ra --generate-league-map SEED OUTPUT_DIR [--size=96] [--players=4] [--count=1]`. `--count=N` generates seeds `SEED` to `SEED+N-1` in one process. Each seed prints one JSON line: `{"seed":..,"tileset":"..","size":[96,96],"players":4,"valid":true,"reasons":[],"spawns":[[x,y],..],"directory":".."}`. A valid map is written as an unpacked directory `OUTPUT_DIR/ffa-<seed>` (`map.yaml`, `map.bin`, `map.png`, `map.ftl`), replacing any existing directory of that name; `directory` is null for invalid maps. The exit code is 0 for valid and invalid maps. The output is byte-identical for the same seed.

- Generation uses the `classic` generator with `Seed`, `Players`, `Symmetry` set to `<players>Rotations`, a square map of `--size` cells, and every other option at its default. The tileset is `[TEMPERAT, SNOW, DESERT][SEED mod 3]`.
- Spawns become `HomeLocation`s of `Multi0`..`Multi3` and the `mpspawn` actors are removed. Players are assigned clockwise around the map centre, starting from the top-left diagonal. Every player is Playable, Required, locked to the Soviet faction, and an enemy of all others.
- Each player receives `fact`, `powr`, `barr`, `proc` (`FreeActor: False`) and one `harv`. Each building takes the first top-left cell, nearest to the spawn within 10 cells (ties by row, then column), whose footprint lies on its buildable terrain without resources or other actors. Buildings after the yard keep one free cell from other base footprints. Refinery candidates are ordered by distance to the nearest resource cell first. The harvester takes the nearest tracked-passable free cell below the refinery.
- The `Rules:` overlay matches `economy-league-crossroads-fog`: 4,000 credits, pay-up-front queues, fog on, explored map off, short game, no crates, no time limit, no starting units, the external policy bot with economy, and the refinery footprint override.
- A map is invalid when generation fails, a base cannot be placed, any pair of spawns lacks a 4-connected path of `tracked`-passable terrain that avoids blocking actor cells and other players' base buildings, or a spawn has no ore or gem cell within 15 cells (Euclidean). `reasons` lists `generation-failed:<message>`, `spawn-count:<n>`, `base-placement:<slot>`, `disconnected:<slot>-<slot>`, `no-resources:<slot>` or `water:<n>`.
- `--terrain-set=water-free` sets the classic `TerrainType` to `[Plains, Parks, Woodlands, Overgrown, Rocky, Mountains][SEED mod 6]` and rejects a map with `water:<n>` when any map cell still has `Water` terrain. Each report adds `terrain` (the chosen type, null without the option) and `waterCells`. Without the option the map files are unchanged.

When `OPENRA_STRUCTURE_LABELS` names a file, a scripted match appends one JSON line per playable player every 600 world ticks: `{"tick":..,"player":"Multi0","structures":[["fact",x,y],..],"killsCost":..,"deathsCost":..,"buildingsKilled":..,"unitsKilled":..}`. Structures and cells match `finalState`. The log is evaluation-only, is never sent to policies, and does not affect the simulation.

Scripted result files add evaluation-only fields to each player entry. They are never sent to policies.

- `eliminatedTick`: world tick when the player lost, or null.
- `assetValue`: cash plus stored resources plus the `Valued` cost of the player's live in-world actors at result time.
- `produced`: `{"tick":..,"type":".."}` for each unit the player's production structures created, in order. Buildings placed from the building queue and free actors are not included.
- `firstEnemyBuildingDamageTick`: first tick an actor of this player applied positive damage to an enemy building, or null.

The fields come from the passive `ScriptedMatchStatistics` player trait. Players without it report null ticks, `assetValue` 0 and an empty `produced` list.

## Launching a duel

Build OpenRA and install Red Alert assets in the support directory. Start your trainer on port 47001, then run the following from the repository root in PowerShell. Create the support directory first and choose unused output file names for a fresh run.

```powershell
$env:OPENRA_POLICY_PORT_Multi0 = '47001'
$support = Join-Path $PWD 'Support/rl'
dotnet bin/OpenRA.dll Game.Mod=ra Game.Platform=Null "Engine.EngineDir=$PWD" "Engine.SupportDir=$support" Launch.Map=duel-arena Launch.Spectate=true Launch.Bots=Multi0:external,Multi1:duel-auto Launch.Unthrottled=true Launch.Seed=123 Launch.MaxTicks=3000 Launch.Episodes=2 "Launch.ResultFile=$support/duel.jsonl" "Launch.SyncTrace=$support/duel.csv"
```

The bridge runs in scripted launch mode, which requires at least one of `Launch.Episodes`, `Launch.ResultFile`, or `Launch.MaxTicks`. Choose `external` for the slot that the trainer will control and use `duel-auto` for the arena's autonomous opponent. With `Launch.Episodes=2 Launch.Seed=123`, OpenRA uses seeds 123 and 124. Batch results append one JSON object per episode to the result file. A run without `Launch.Episodes` writes one JSON object and replaces that result file. The optional trace appends `worldTick,syncHash` rows without a header or episode column. The world tick restarts for each episode. Compare traces from clean output files with the same build, map, settings, seeds, and sequence of accepted actions. External policy randomness and wall-clock timings are outside engine determinism. Use a fresh process or a distinct output path per concurrent run. Give each process its own support directory and policy port.

To watch a match later, add `Launch.RecordReplay=<file>.orarep` to a single local match (no `Launch.Episodes` above 1). The engine records the match through the local server as a normal replay and moves it to that path when the match ends. Recording only observes the order stream, so results, sync hashes, and accepted actions are unchanged. Open the file with the same engine build, for example with `Launch.Replay=<file>.orarep`; the client must have the played map installed.

| Environment variable | Meaning | Default |
| --- | --- | --- |
| `OPENRA_POLICY_PORT_Multi0`, `OPENRA_POLICY_PORT_Multi1` | Trainer port for that map slot | `OPENRA_POLICY_PORT` |
| `OPENRA_POLICY_PORT` | Fallback trainer port | Required if no slot override |
| `OPENRA_POLICY_INTERVAL` | World ticks between observations | `2` |
| `OPENRA_POLICY_TIMEOUT_MS` | Wall-clock timeout in milliseconds for connecting, exchanging one action, or sending an end message | `5000` |

Messages are UTF-8 JSON objects terminated by a newline. The connection opens on the first world tick and observations are sent at positive multiples of the interval. A trainer replies to each observation with exactly one action message. OpenRA waits for the reply before advancing. Each connection numbers episodes starting at 1. Ticks and actor IDs are local to an episode. Each episode concludes with an `end` message, which requires no reply. An episode that finishes before the first scheduled observation can begin with `end`.

## Observation

The snapshot is taken during the policy bot's trait tick, after actor activity ticks and before the current tick advances effects. Receipt of an action queues standard OpenRA orders for the normal order-processing frame. Its effects may become visible in a later observation. The example shows the own actor entry from a duel observation. Tick numbers are simulation ticks; the wall-clock budget applies to each policy exchange.

```json
{
  "kind": "observation",
  "version": 1,
  "slot": "Multi0",
  "episode": 1,
  "tick": 2,
  "map": {"left": 1, "top": 1, "right": 25, "bottom": 25},
  "actors": [
    {
      "id": 5, "type": "ftrk", "own": true, "x": 9728, "y": 12800, "z": 0,
      "cellX": 9, "cellY": 12, "hp": 15000, "maxHp": 15000, "facing": 768, "idle": true, "speed": 113,
      "legalActions": ["noop", "stop", "move", "attack"],
      "weapons": [
        {"name":"FLAK-23-AA","range":8192,"minRange":0,"reloadDelay":10,"fireDelay":0,"burst":1,"burstRemaining":1,"active":true,"projectileSpeeds":[],"damageWarheads":[{"damage":1200,"versus":{},"falloff":[100,37,14,5,0],"range":[0,213,426,639,852]}]},
        {"name":"FLAK-23-AG","range":6144,"minRange":0,"reloadDelay":10,"fireDelay":0,"burst":1,"burstRemaining":1,"active":true,"projectileSpeeds":[],"damageWarheads":[{"damage":2000,"versus":{"None":40,"Wood":10,"Light":60,"Heavy":10,"Concrete":20},"falloff":[100,37,14,5,0],"range":[0,213,426,639,852]}]}
      ]
    }
  ],
  "projectiles": [],
  "rejectedOrders": []
}
```

- `map` gives the playable bounds. Right and bottom are exclusive. Cells use the rectangular RA grid.
- `actors` lists live actors with health and a position, ordered by actor ID. It includes all own actors and currently visible enemy actors. Enemies must pass the querying player's shroud and the actor's visibility rules. Each actor has `id`, ruleset actor `type`, `own`, `owner` (the owning map player name such as `Multi2`), world position `x`/`y`/`z`, `cellX`/`cellY`, `hp`, `maxHp`, `facing`, `idle`, `speed` and `weapons`. Facing is in 1/1024 of a full turn, speed is world units per tick, and a cell spans 1024 world units. Facing can be null for actors without facing. `idle` and `speed` are null for enemy actors and `speed` is null for own actors without ground movement.
- For an owned actor, `legalActions` lists command kinds supported by its active movement and attack traits. The engine validates the destination or target of each order separately. Enemy `legalActions` is null.
- `terrain` is an additive v1 field available on own actors with ground movement. It is null for other actors and may be absent on older v1 engines. Its 25 integers describe the 5 by 5 area centered on `cellX`/`cellY`, with row-major offsets from (-2, -2) through (+2, +2). The offset (`dx`, `dy`) is at index `(dy + 2) * 5 + (dx + 2)`. The values are `0` for outside the playable map, `1` for unexplored or currently fogged cells, `2` for terrain blocked for this actor, and `3` for passable terrain. Terrain is evaluated on the ground layer using this actor's locomotor and ignores occupancy by other actors. An unknown cell may still accept a move order. For explored destinations the bridge checks only the destination's terrain passability. OpenRA then finds a path, which can go around intervening obstacles.
- Each weapon reports its ruleset `name`, `range`, `minRange`, `reloadDelay`, `fireDelay`, `burst`, `burstRemaining`, `active`, configured bullet `projectileSpeeds`, and `damageWarheads`. Distances are in world units and delays are in ticks. Enemy range is the static configured value and enemy `fireDelay`, `burstRemaining` and `active` are null. Each damage warhead exposes base `damage`, armor percentages in `versus`, and `falloff` percentages at the listed world-distance `range` values for spread damage, or null falloff and range for other damage types. Damage is ruleset data before per-shot and target modifiers.
- `projectiles` lists visible in-flight Bullet projectiles. Each entry has `own`, world position `x`/`y`/`z`, displacement over the last projectile tick as `velocityX`/`velocityY`/`velocityZ`, destination `targetX`/`targetY`/`targetZ`, and `ticksRemaining` until the current flight segment ends if it continues without collision. Destination and remaining time are null when the destination is outside current visibility.
- `rejectedOrders` lists rejected orders from the previous action as `{ "index": 0, "reason": "invalid-target" }` using zero-based indices into that action's `orders`. A new episode starts with no rejections.

## Action

```json
{"kind":"action","version":1,"episode":1,"tick":2,"orders":[{"actor":5,"action":"move","x":10,"y":12}]}
```

The action header echoes the observation version, episode and tick. Send an empty `orders` array to leave all units on their current orders. A single action can contain up to 512 orders and 65,536 bytes before the terminating newline.

| Action | Fields besides `actor` | Effect |
| --- | --- | --- |
| `noop` | None | Leaves the actor's activity alone. |
| `move` | `x`, `y` | Orders a mobile actor to a playable cell. The bridge checks terrain passability on explored cells and defers the path and traffic checks to OpenRA. A move into unexplored terrain requires a locomotor that supports it. |
| `attack` | `target` | Issues a regular attack against an observed, still-visible enemy that the actor can target. OpenRA can move the unit into range and handles aiming, reload and firing. |
| `stop` | None | Cancels the current order. The unit's normal stance and automatic targeting still apply. |

Orders are processed in array order. The first valid order for an owned live actor is accepted. A subsequent valid order for that actor in the same action is rejected as `duplicate-actor`. The engine reports other rejected commands as `invalid-actor`, `invalid-action`, `invalid-cell`, `cannot-move`, `invalid-target` or `cannot-attack`. An absent, incorrectly typed, or out-of-range order field is handled as a rejected order when that field is required by its action. Rejected commands leave the actor's orders untouched. Malformed JSON, an invalid message envelope, an oversized reply, disconnect, or timeout ends the scripted run with an error result.

## Economy extension

A map can enable the v1 economy extension with `EnableEconomy: true` on the external `PolicyBot` trait. An enabled observation adds the top-level `economy` object. The object is absent on maps that leave the option off.

- `cash` and `resources` report the current balance split between cash and stored resources. `earned` and `spent` are cumulative player economy counters over the episode.
- `harvesterDeliveries` lists `actor` and `delivered` for each owned active harvester. `delivered` is the cumulative number of resource units the harvester has unloaded during its lifetime. The list omits enemy, destroyed, and disabled harvesters. This counter measures units. Economy income depends on the resource prices and refinery rules, so use the player's `earned` counter to measure credits.
- `resourceCells` lists currently visible `{ "x": 11, "y": 15 }` cells containing a resource that an owned active harvester can collect. An owned active harvester adds `harvest` to its `legalActions`.
- `queues` lists owned active production queues. Each queue has `actor` (the queue holder's actor ID), `type` (ruleset queue name), `buildable` (actor type names that meet the current prerequisites, affordability and queue, item and build limits), `current` (the current item name, or null), `ready` (the current item's completion flag), and `placementCells` (legal `{ "x": 8, "y": 6 }` top-left cells for a completed building). Classic queues use the player actor as `actor`. That ID is available in this list and does not require an entry in `actors`.

| Action | Fields besides `actor` | Effect |
| --- | --- | --- |
| `harvest` | `x`, `y` | Orders an owned harvester to start collecting at a visible, compatible resource cell. Normal harvesting, transport, and deposit run as engine activities. |
| `produce` | `queue`, `item` | Queues one actor type on the named owned active queue. The bridge requires current prerequisites and the full production cost in the balance. The queue enforces its regular limits, payments, build time, and exit rules when the order resolves. |
| `place` | `queue`, `item`, `x`, `y` | Orders placement of the named completed building at its visible top-left cell. Its entire footprint must be visible and current placement rules must allow it. The engine rechecks placement when processing the order. |

| `cancel` | `queue`, `item` | Cancels one queued instance of the item on the named queue, as the native bot does. Unqueued items report `cannot-cancel`. |
| `support` | `item`, `x`, `y` | Activates the player's support power whose key is `item` at the cell. `actor` is the player actor ID. Unknown or disabled keys report `invalid-item`; powers that are not ready report `cannot-support`. |
| `power_down` | None | Toggles the building's `PowerDown` order, issued as the native bot issues it (no subject, the building as a grouped actor). Otherwise `cannot-power-down`. |
| `sell` | None | Sells a sellable building. Otherwise `cannot-sell`. |
| `dock` | None | Sends a harvester to its closest dock, chosen as the native harvester bot does when attacked. Otherwise `cannot-dock`. |
| `rally` | `x`, `y` | Sets the building's rally point to an in-map cell. Otherwise `invalid-cell` or `cannot-rally`. |

In token mode, owned actors list `power_down`, `sell`, `dock`, and `rally` in `legalActions` when they would be accepted, each queue adds `queued` (queued item names in order, each cancellable), and `economy` adds `supportPowers`, a list of `{ "key": "SovietSpyPlane", "ready": true }` for the player's enabled powers. Captured bot orders add `grouped` actor IDs for grouped orders such as `PowerDown`.

Whenever an observation carries `botOrders`, it also carries `botSquads`, a label-only snapshot of the same player's native squad manager: `squads` lists each squad with units as `{ "id", "type", "state", "targetActor", "x", "y", "scoutX", "scoutY", "units" }`, and `basePool` lists the idle base units not yet assigned to a squad. `id` is stable for a squad within a game, `state` is the squad state class name, `x` and `y` give the target cell, `scoutX` and `scoutY` the last scouting cell, and fields without a value are `null`. Without enabled squad management both lists are empty. Reading it never changes bot behavior; it is intended only as training labels.

Affordability and limits reflect the snapshot at the time of the decision. Production orders on different queue holders can compete for the same funds. Native order processing decides which orders can start, and payment timing follows the queue rules.

Queue commands (`produce`, `place`, `cancel`, `support`) are exempt from the one-order-per-actor rule, so several of them may target the shared classic queue holder in one action; an exact repeat (same actor, action, queue, item and cell) is rejected as `duplicate-actor`. Invalid queue selectors and unknown item names report `invalid-queue` and `invalid-item`. Unsupported harvesters or resource types, unavailable production orders, and buildings that are unavailable for placement report `cannot-harvest`, `cannot-produce`, or `cannot-place`. Invalid or invisible target cells report `invalid-cell`.

## Episode end

```json
{"kind":"end","version":1,"slot":"Multi0","episode":1,"tick":119,"reason":"gameover","outcome":"win","rejectedOrders":[]}
```

`reason` is `gameover`, `timeout` for the world tick limit, or `error`. Outcome is from the external slot's perspective and can be `win`, `loss` or `draw`. The end frame carries any outstanding order rejections. A failed connection may close without receiving an end frame. The scripted result file records engine-side errors.

On economy-enabled maps, a `gameover` or `timeout` end frame includes `finalObservation`, a complete observation with the same episode, end tick, and visibility limits. Its actors and economy reflect the end-of-frame state. The trainer uses this snapshot for terminal accounting and sends no action. End frames for errors and maps without the economy extension omit the field.

## Protocol tests

Run the codec and action-shape tests with `dotnet test OpenRA.Test --filter FullyQualifiedName~DuelPolicyProtocolTest`.
