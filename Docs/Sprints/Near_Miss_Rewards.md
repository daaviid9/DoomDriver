# Near-Miss Rewards (Skill Bonus for Close Dodges)

Until now the player was only ever punished (damage, missed-turn fines). Near-misses reward driving skill: dodging an obstacle at the last moment, with only a tight gap left, pays a small euro bonus and gives instant HUD feedback, **without changing the economy balance** (the bonus is capped per delivery).

## What Counts as a Near-Miss

Everything is judged at **bumper contact**: the moment the front of the player's car reaches the rear of the obstacle along the road (interpolated between frames). That moment is the same for a short car and a long bus, so vehicle length and frame rate do not change the result. The player's width is taken from the collider's local size, so body roll does not affect it.


All of the following must be true. This is what stops ordinary driving from counting:

| # | Rule | Why |
|---|---|---|
| 1 | **Threat:** the obstacle's rear was ahead of the player's front within the reaction window (`speed × 1.2 s` of bumper distance) while the player's body **overlapped** it on X. | Only dodging something you would actually have hit counts. Traffic in the next lane is never a threat. Obstacles never move sideways, so "threat, then a clean pass" proves the player steered away. |
| 1b | **Late dodge:** the player must still have been on that collision course at most 0.6 s before bumper contact. | An ordinary early lane change, or a slow drift next to a car, does not count. Only a last-moment dodge does. |
| 2 | **Tight gap:** at bumper contact, the side-to-side gap between the body edges is between 0 and 0.45 m. | Dodging with a 2 m margin is just normal driving. |
| 3 | **Tier:** a gap of 0.2 m or less is **RAZOR** (×2), a gap of 0.45 m or less is **CLOSE** (×1). | More skill earns more. |
| 4 | **Speed:** forward speed at contact is at least 10 m/s (cruise is 12 m/s). | Crawling past obstacles, or braking hard to avoid them, does not count. |
| 5 | **No scripted turns:** nothing counts during `VehicleMovement.IsTurnManeuverActive`. Edge obstacles (curbs) never count. | Only the player's own steering is rewarded. |
| 6 | **Once per obstacle and per spawn group:** a barricade wall counts as one dodge. | No double payouts. |
| 7 | **A collision breaks the streak.** An obstacle you hit is destroyed and never evaluated. | Clean driving is part of the reward. |
| 8 | **Cap:** at most 20% of the order's base payout per delivery. Near-misses past the cap still show a "MAX BONUS" popup. | Keeps the balance intact. |
| 9 | **Paid only on a successful delivery** (it appears as a line in the Delivery Summary). | Crash or run out of time and you lose it. That is part of the tension. |

Streak: each consecutive near-miss adds +25% to the bonus, up to ×2 (4 steps). The streak resets after 6 s without a near-miss or on any collision.

All numbers are tunable in **`Assets/_Game/Data/Gameplay/NearMissConfig.asset`**.

## Architecture

| Component | Responsibility |
|---|---|
| `NearMissRules` (pure C#) | Lateral gap, threat test and pass evaluation into a tier. |
| `NearMissScoreKeeper` (pure C#) | Streak, timeout, tier multiplier and per-delivery cap (`decimal` money). |
| `NearMissConfig` (ScriptableObject) | All tunables. |
| `NearMissDetector` (player car) | Each frame, walks `ObstacleSpawner.ActiveObstacles`, marks threats and evaluates passes. Fires `OnNearMissDetected`. Adds no colliders and does no per-frame `GetComponent`. |
| `NearMissTracker` (player car) | Runs the ScoreKeeper. Resets on `OnDeliveryStarted` and breaks the streak on `VehicleCollisionHandler.OnObstacleHit`. Fires `OnNearMiss(award, type)`. |
| `NearMissPopupUI` (HUD canvas) | Tier-colored "+€0.50 CLOSE CALL! x3" popup and a light `CameraShake`. |
| `DeliveryRewardCalculator` → `DeliveryResult.NearMissBonus/NearMissCount` | Adds the bonus to `NetEarnings`. `DeliverySummaryUI` shows the optional `NearMissRow`. |

`ObstacleSpawner` now stamps every spawn with `ObstacleData.SpawnGroupId` and `LateralHalfExtent` (the half-width of the root hit collider), measured once at spawn.

Tests (EditMode): `NearMissRulesTests`, `NearMissScoreKeeperTests`, `DeliveryResultNearMissTests`.

## Setup in Unity (once)

1. Open `EnviromentScene` and wait for compilation.
2. **DoomDriver → Gameplay → Near-Miss → 1. Wire Near-Miss System In EnviromentScene**. This adds `NearMissDetector` and `NearMissTracker` to the car (the object holding `VehicleCollisionHandler`), assigns the config, links `DeliveryRewardCalculator`, and creates `NearMissPopup` on the HUD canvas. Check the Console for warnings, then **save the scene**.
3. **DoomDriver → Gameplay → Near-Miss → 2. Add Near-Miss Row To Delivery Summary Prefab**. This clones the missed-turns row into `NearMissRow` in `DeliverySummaryPanel.prefab`.
4. Optionally move or resize `NearMissPopup` on the HUD canvas.

## Tuning Tip

Turn on **`NearMissDetector → Log Evaluations`** and make a Development Build. Every dodged threat then logs its gap and speed, for example `gap=0.41m speed=14.2m/s -> Close`. Use these logs to adjust `closeGap`/`razorGap`/`lateDodgeSeconds` if near-misses feel too rare or too common.
