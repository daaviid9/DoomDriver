# Near-Miss Rewards (Skill Bonus for Close Dodges)

Until now the player was only ever punished (damage, missed-turn fines). Near-misses reward driving skill: dodging an obstacle at the last moment, with only a tight gap left, pays a small euro bonus and gives instant HUD feedback, **without changing the economy balance** (the bonus is capped per delivery).

## What Counts as a Near-Miss

**Idea:** the obstacle was right in front of you (your car's width projected straight ahead hits its hitbox), you got out of its way without hitting it, and you did it late. The metric is **time**: how many seconds before **bumper contact** (the moment your front bumper reaches the obstacle's rear) you fully left its path. Time is fair at every speed and does not depend on vehicle length. The exact moments are interpolated between frames, so frame rate does not affect the result either.

| # | Rule | Why |
|---|---|---|
| 1 | **On your path:** inside the reaction window (`closing speed × 1.2 s` to bumper contact; closing speed = your speed minus the obstacle's), your straight-ahead path overlapped the obstacle's hitbox by **at least 0.5 m**. | Traffic in another lane, or a mere graze, is never a threat. |
| 2 | **Clean escape:** you fully left the path (no overlap at all) and were not overlapping at bumper contact. Coming back onto the path cancels the escape, and only the last one counts. | Any overlap at contact is a crash, not a near-miss. |
| 3 | **Late:** you left the path at most **0.25 s** before contact (**CLOSE**, ×1) or at most **0.12 s** before (**RAZOR**, ×2). | Getting out of the way earlier is just normal driving. |
| 4 | **Speed:** your own speed is at least 10 m/s at contact (cruise is 12 m/s). | Crawling past obstacles, or braking hard to avoid them, does not count. |
| 5 | **No scripted turns:** nothing counts during `VehicleMovement.IsTurnManeuverActive`. Edge obstacles (curbs) never count. | Only the player's own steering is rewarded. |
| 5b | **You dodged, not the car:** your own sideways movement opened at least half of the overlap. | A traffic car that merges out of your lane by itself is not your skill. |
| 6 | **Once per obstacle and per spawn group:** a barricade wall counts as one dodge. | No double payouts. |
| 7 | **A collision breaks the streak.** An obstacle you hit is destroyed and never judged. | Clean driving is part of the reward. |
| 8 | **Cap:** at most 20% of the order's base payout per delivery. Near-misses past the cap still show a "MAX BONUS" popup. | Keeps the balance intact. |
| 9 | **Paid only on a successful delivery** (it appears as a line in the Delivery Summary). | Crash or run out of time and you lose it. That is part of the tension. |

Your car's width is taken from the collider's local size, so body roll does not change it.

Streak: each consecutive near-miss adds +25% to the bonus, up to ×2 (4 steps). The streak resets after 6 s without a near-miss or on any collision.

All numbers are tunable in **`Assets/_Game/Data/Gameplay/NearMissConfig.asset`**.

## Architecture

| Component | Responsibility |
|---|---|
| `NearMissRules` + `NearMissApproach` (pure C#) | Path overlap, bumper gap, frame interpolation and a per-obstacle state machine that returns a tier plus a verdict (`Counted`, `NeverOnPath`, `Collision`, `EscapedTooEarly`, `TooSlow`, `ObstacleYielded`). |
| `NearMissScoreKeeper` (pure C#) | Streak, timeout, tier multiplier and per-delivery cap (`decimal` money). |
| `NearMissConfig` (ScriptableObject) | All tunables. |
| `NearMissDetector` (player car) | Each frame, walks `ObstacleSpawner.ActiveObstacles` and `TrafficManager.ActiveHazards`, marks threats and evaluates passes. Fires `OnNearMissDetected`. Adds no colliders and does no per-frame `GetComponent`. |
| `NearMissTracker` (player car) | Runs the ScoreKeeper. Resets on `OnDeliveryStarted` and breaks the streak on `VehicleCollisionHandler.OnObstacleHit`. Fires `OnNearMiss(award, type)`. |
| `NearMissPopupUI` (HUD canvas) | Tier-colored "+€0.50 CLOSE CALL! x3" popup and a light `CameraShake`. |
| `DeliveryRewardCalculator` → `DeliveryResult.NearMissBonus/NearMissCount` | Adds the bonus to `NetEarnings`. `DeliverySummaryUI` shows the optional `NearMissRow`. |

Every spawn (static props and pooled traffic cars) gets a unique `ObstacleData.SpawnId` and a `SpawnGroupId`; the hitbox size is measured once. Approaches are tracked by `SpawnId`, so a recycled car starts fresh.

Tests (EditMode): `NearMissRulesTests`, `NearMissScoreKeeperTests`, `DeliveryResultNearMissTests`.

## Setup in Unity (once)

1. Open `EnviromentScene` and wait for compilation.
2. **DoomDriver → Gameplay → Near-Miss → 1. Wire Near-Miss System In EnviromentScene**. This adds `NearMissDetector` and `NearMissTracker` to the car (the object holding `VehicleCollisionHandler`), assigns the config, links `DeliveryRewardCalculator`, and creates `NearMissPopup` on the HUD canvas. Check the Console for warnings, then **save the scene**.
3. **DoomDriver → Gameplay → Near-Miss → 2. Add Near-Miss Row To Delivery Summary Prefab**. This clones the missed-turns row into `NearMissRow` in `DeliverySummaryPanel.prefab`.
4. Optionally move or resize `NearMissPopup` on the HUD canvas.

## Tuning Tip

Turn on **`NearMissDetector → Log Evaluations`** (on Player). Every obstacle that got onto your path then logs its result, for example:
`Car: left path 0.38s before contact (razor<=0.12, close<=0.25), gap at contact 0.61m, speed 13.2m/s (min 10.0) -> Counted Close`.
Use these logs to adjust `closeEscapeSeconds`, `razorEscapeSeconds` and `minPathOverlap` in `NearMissConfig`.

## Near-Miss Perks (run-scoped Algorithm Perks)

| Perk | Rarity / Lv | Effect | Asset values |
|---|---|---|---|
| **Adrenaline Junkie** | Rare, 3 | Near-miss bonus and the per-delivery cap fraction +25 / 50 / 75 % | `levelValues` = % |
| **Clip Farming** | Common, 3 | 5 / 10 / 15 XP per near-miss, RAZOR x2 (`RunProgressionManager.GrantXp`) | `levelValues` = XP, `secondaryLevelValues` = RAZOR XP multiplier |
| **Daredevil** | Epic, 1 | First collision per delivery that hits an active streak does not break it ("STREAK SAVED!"); streak timeout +50 % | `levelValues` = timeout %, `secondaryLevelValues` = shields |
| **Razor's Edge** | Rare, 2 | RAZOR multiplier +1 / +2 (x2 -> x3 / x4) | `levelValues` = added multiplier |

* `NearMissPerkModifiers` (pure, tested) holds the math; `NearMissPerkSource` reads it from `RunProgressionManager` (missing manager = no perks).
* `NearMissTracker` re-applies perks on delivery start and on `OnPerksChanged` / `OnProgressionReset`, so a perk drafted mid-delivery applies at once without losing the streak.
* `NearMissXpGranter` (on Player) grants the Clip Farming XP; the popup shows `+N XP` under the bonus.
* Setup: **DoomDriver > Gameplay > Near-Miss > 3. Add Near-Miss Perks To Draft Pool** (adds the 4 assets to `perkCatalog` and the XP granter to the car, then saves the scene).
