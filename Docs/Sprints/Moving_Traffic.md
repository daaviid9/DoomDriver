# Moving Traffic, Roadworks & Curb Clutter

Cars used to be parked obstacles that slid towards the player with the road. Now they drive: they keep their distance, signal and change lanes, and split at Y-forks. Static obstacles remain, as roadworks that close lanes and as clutter at the curb.

## What the Player Sees

| Situation | Behavior |
|---|---|
| **Cruise** | All three lanes drive in the player's direction, about one car per 22 m, at most 12 at once. Every car has its own speed by size: small cars 9–11 m/s, pickup and ambulance 8–9.5, bus and trucks 6.5–8. At 12 m/s you catch a car every ~8 s, at top speed about every second. A driver stuck behind a slower one looks for a gap to overtake. |
| **Three cars abreast** | The front car speeds up until a gap opens, and no car joins a row that would fill all three lanes. |
| **High beams (`F` / left shoulder)** | The car ahead in your lane, within 40 m, signals briefly and moves to a neighbor lane that has room. If it is boxed in, it speeds up instead, and so do the cars it is stuck behind. On a fork it only speeds up. Cooldown 1 s. |
| **Lane change** | Blinker for 1.5 s, then a 2.2 s merge. A car merges into your lane only if at least 15 m **and** 2.5 s to contact remain afterwards, and never next to you. The rules are the same whether the phone is up or down. |
| **Roadworks** | A warning sign, barriers and cones close the left or right lane for 12–20 m, never the center one. Cars look for a gap 70 m ahead; one that finds none stops behind the site with hazard lights. |
| **Curb clutter** | Cones and trash bags stick out from the curb to 4.35 m from the road center. Hugging the edge costs 15 HP; centered in the lane you pass. |
| **Y-fork** | The left lane goes left, the right lane goes right, the center lane splits; all signal. Cars close in front of you speed up so they never hide the fork. Both branches have traffic before you choose, so a wrong turn looks the same as a right one. |
| **During the scripted turn** | The car ahead pulls away until you have 14 m of room, so you never come out of the turn inside it. Traffic cannot hurt you, because you cannot steer. |
| **Finish line** | No roadworks in the last 60 m, no voluntary lane changes in the last 40 m, no cars spawned beyond it. |

**Crash damage** grows with closing speed: 25 HP up to 5 m/s, 100 HP from 15 m/s. One roadwork site counts as one crash.

## Architecture (`Scripts/Environment/Traffic/`)

| Component | Responsibility |
|---|---|
| `TrafficSimulation`, `TrafficCar` (pure C#) | All driving decisions: spacing, lane changes, forks, spawn rules. Steps every car once per frame without allocating. |
| `LaneReservationMap`, `RoadLanes` (pure) | Who occupies which lane from where to where: cars, player and static obstacles. Used by both spawners. |
| `CarFollowing`, `LaneChangePlanner`, `LaneChangeManeuver`, `ForkTrafficPath`, `RoadworkPlanner`, `TurnSignalPattern` (pure) | One rule each. |
| `TrafficConfig` (`Data/Gameplay/TrafficConfig.asset`) | All tunables. |
| `TrafficManager` (Managers/World) | Samples player, road, fork and obstacles, steps the simulation and places the cars. Runs before `WorldMover`. |
| `TrafficSpawner` | Pools the car GameObjects. |
| `TrafficVehicle`, `VehicleSignalLights` (car prefabs) | Size class (`TrafficVehicleClass`), pose, speed for collisions and near-misses, blinkers and brake lights. |
| `HighBeamFlasher` (player car) | Reads the button from `VehicleInputReader`, flashes the headlights, raises `OnFlashed`. `TrafficManager` passes it to `TrafficSimulation.FlashHighBeams`. |
| `ObstacleSpawner` | Static obstacles only. `ObstacleData.Placement` on each prefab decides how a prop is used. |

Cars have no `WorldMover`: their Z changes by `(car speed − player speed) × dt`. On a fork they are placed relative to the fork chunk, so they turn with the world. `WorldTurnExecutor.OnTurnStarted` / `OnTurnCompleted` mark the hand-over. The player's turn curve is tighter than the cars' path, so during the turn `TrafficManager` projects the player onto that path each frame; counting travelled meters instead made the player overlap the car ahead.

Rules to keep when tuning: car speeds and `minMergeSpeed` stay above the player's minimum speed (5 m/s), or a car in an open lane becomes unavoidable.

## Setup in Unity (once)

1. Open `EnviromentScene`, leave Play Mode and wait for compilation.
2. **DoomDriver → Gameplay → Traffic → Set Up Moving Traffic**. It creates `TrafficConfig.asset` and `TurnSignalAmber.mat`, prepares the car and obstacle prefabs (the Desert props get a hitbox), adds `HighBeamFlasher` to the player car, wires the scene and saves it. Running it again keeps tuned values.
3. Commit the changed prefabs, the new assets with their `.meta` files, and the scene.

Until this has run, the Console shows a warning and no cars or obstacles spawn.

**New cars:** put the prefab with `ObstacleData` into `Prefabs/Cars` and run the menu item again. The size class is guessed from the model; change `Vehicle Class` on the prefab if it is wrong.

**New props:** put the prefab into the map's `Obstacles` folder, reload the maps on `EnvironmentSpawner`, and run the menu item again. Up to 0.9 m wide becomes curb clutter, up to 3 m a lane blocker; names with `Cone` or `Sign` become markers and warning signs. Change `Placement` on the prefab to override it. The road chunks use the same prefabs as decoration, so on the prefab `WorldMover` stays switched off and the tag stays `Untagged`; `ObstacleSpawner` turns both on for the props it spawns. Otherwise the decoration drives through the buildings.

## Tests (EditMode)

`TrafficLaneModelTests`, `TrafficDrivingRulesTests`, `CollisionDamageRulesTests`, new cases in `NearMissRulesTests`, and `TrafficSimulationTests`, which simulates whole drives with roadworks and forks at 5, 12 and 28 m/s and checks that cars never overlap each other, roadworks or the turning player. `Turn_RightBehindACar_NeverEndsUpInsideIt` tailgates a car into the turn with the real turn geometry, and `WeavingPlayer_IsRarelyHeldUp` measures how long a normal driver is stuck behind traffic.
