# Sprint 03 – Roguelike Reels Loop, Level-Up Perks & Bankruptcy Run-Over

> **Sprint Goal:** Transform DoomDriver's phone distraction from a passive FOMO tax into a high-tension roguelike risk-reward loop. Watching full reels grants instant XP (with pause/resume progress and a Doomscroll Streak multiplier), triggering immediate 1-of-3 Level-Up perk drafts mid-drive. Rebalance `Doom Garage` into moderate permanent meta-upgrades, enforce a `+2` Overtime ride cap with debt-capable penalties, and implement end-of-day bankruptcy (`RunGameOver`).
> **Design Reference:** [`Docs/ROGUELIKE_REELS_PROGRESSION_DESIGN.md`](../ROGUELIKE_REELS_PROGRESSION_DESIGN.md)

---

## 👥 Team Composition & Responsibilities

| Role | Developer | Primary Sprint Responsibility |
| :--- | :--- | :--- |
| **Dev 1** | Run Lifecycle, Overtime Cap & Bankruptcy | Enforce `+2` Overtime delivery cap, enable negative wallet debt on penalties, and implement end-of-day `RunGameOver` bankruptcy screen + full run reset. |
| **Dev 2** | Reels Pause/Resume, Streak & FOMO Tuning | Update `ReelsManager` to pause/resume reel progress, emit completion events, build Doomscroll Streak multiplier, and expose FOMO playtest modes. |
| **Dev 3** | XP System, Run Progression & Draft UI | Build pure C# `RunProgressionState` & `ExperienceCalculator` (with EditMode tests), `RoguelikePerkDefinition` SOs, and mid-drive `LevelUpDraftUI` with smooth time-scale resume. |
| **Dev 4** | Roguelike Perk Implementations | Implement the balanced 5/5/5 run-only Level-Up perks across phone, navigation, driving, weather, and economy systems (including migrated `BumperArmor`). |
| **Dev 5** | Garage Meta Rebalance & Run HUD | Rebalance permanent `Doom Garage` upgrades, add shop balance/rent warning UI, and display live XP bar, Doomscroll Streak, Overtime slots, and debt status. |

---

## 🔗 Task Dependency Matrix

```mermaid
flowchart TD
    D2_1["Dev 2: Reels Pause/Resume & Events"] --> D2_2["Dev 2: Streak & FOMO Modes"]
    D2_1 --> D3_1["Dev 3: RunProgression & XP Math"]
    D3_1 --> D3_2["Dev 3: LevelUpDraftUI & Perk SOs"]
    D3_2 --> D4_1["Dev 4: Phone & Nav Perks"]
    D3_2 --> D4_2["Dev 4: Driving & Economy Perks"]
    D1_1["Dev 1: Overtime +2 Cap & Debt Wallet"] --> D1_2["Dev 1: RunGameOver & Reset"]
    D1_1 --> D5_2["Dev 5: Run HUD (XP, OT, Debt)"]
    D3_1 --> D5_2
    D5_1["Dev 5: Garage Meta Rebalance"] --> D4_1
```

---

## 📋 Detailed Trello Card Breakdown

*(Every card below is structured to copy-paste directly into Trello: Title, Description, Key Files, Definition of Done, and Checklist.)*

---

### 👤 DEV 1 – Run Lifecycle, Overtime Cap & Bankruptcy

#### 🏷️ Card 1.1: Overtime Ride Cap (`+2`) & Debt-Enabled Wallet

**Description:**
Cap daily Overtime in `ShiftManager` to a maximum of `+2` extra deliveries beyond `DailyQuota` (`DailyQuota + 2`) so players cannot infinitely grind Day 1. Update `WalletManager` and `DeliveryPenaltyManager` so crash and timeout penalties can push the player's balance below `0 €` into debt during an active day, giving them the remaining rides to recover before evening bills are settled.

Key Files:
* `Assets/_Game/Scripts/Core/Shift/ShiftManager.cs`
* `Assets/_Game/Scripts/Economy/WalletManager.cs`
* `Assets/_Game/Scripts/Economy/Rewards/DeliveryPenaltyManager.cs`
* `Assets/_Game/Scripts/Phone/Apps/ShiftPanelUI.cs`

Definition of Done:
Completing `DailyQuota + 2` deliveries automatically ends the shift into `EndShift()`, and failed deliveries deduct full penalties into negative wallet balance without silently failing.

**Checklist:**
- [ ] Add `maxOvertimeDeliveries = 2` to `ShiftManager` and expose `MaxDailyDeliveries` / `RemainingOvertimeDeliveries`
- [ ] Auto-trigger `ShiftManager.EndShift()` when `DeliveriesCompletedToday >= DailyQuota + maxOvertimeDeliveries`
- [ ] Add `WalletManager.DeductFundsAllowDebt(float amount)` (or `bool allowDebt = false` parameter on `DeductFunds`) allowing negative balances while keeping standard `DeductFunds` blocking unaffordable shop purchases
- [ ] Update `DeliveryPenaltyManager.SettleFailure()` to use debt-allowing deduction
- [ ] Update `ShiftPanelUI` Bonus/Overtime panel to show remaining Overtime slots (e.g. `OVERTIME: 1/2 LEFT`)

---

#### 🏷️ Card 1.2: End-of-Day Bankruptcy (`RunGameOver`) & Full Run Reset

**Description:**
Evaluate end-of-day solvency inside `ShiftManager.EndShift()` when deducting `DailyBills`. If the player finishes the day with `WalletBalance - DailyBills < 0` (unable to cover bills or still in debt), transition `GameManager` to a new `GameState.RunGameOver` state instead of `DaySummary`, present a run summary screen, and cleanly reset run-scoped progress while preserving permanent meta-upgrades and career highscores.

Key Files:
* `Assets/_Game/Scripts/Core/State/GameState.cs`
* `Assets/_Game/Scripts/Core/State/GameManager.cs`
* `Assets/_Game/Scripts/Core/Shift/ShiftManager.cs`
* `Assets/_Game/Scripts/Economy/WalletManager.cs`
* `Assets/_Game/Scripts/UI/Menus/RunGameOverUI.cs` *(new)*
* `Assets/_Game/Prefabs/UI/RunGameOverCanvas.prefab` *(new)*

Definition of Done:
Ending a shift with insufficient funds to pay `DailyBills` transitions to `GameState.RunGameOver`, unlocks the cursor, displays run statistics (days survived, total deliveries, level reached, perks collected), and clicking "Start New Run" resets Day to 1, Wallet to `50 €`, and clears active run perks without wiping `Doom Garage` meta-upgrades.

**Checklist:**
- [ ] Add `RunGameOver` to `GameState` enum and `OnRunGameOver` event to `GameManager`
- [ ] Update `ShiftManager.EndShift()` to check solvency (`WalletBalance >= DailyBills`) before opening `DaySummary`
- [ ] Add `WalletManager.ResetRunWallet()` restoring `initialBalance` (`50 €`) and persisting to `PlayerPrefs`
- [ ] Add `ShiftManager.ResetRun()` resetting `CurrentDay = 1`, daily counters, and active shift state while keeping career highscores (`BestDayReached`, `CareerTotalDeliveries`)
- [ ] Create `RunGameOverUI` and `RunGameOverCanvas.prefab` displaying bankruptcy cause, run summary stats, and "New Run" button with keyboard (`Enter`) support
- [ ] Ensure `GameManager.StartNewRun()` clears obstacles, repairs vehicle health to 100%, resets `RunProgressionManager`, and enters `DayBriefing`

---

### 👤 DEV 2 – Reels Pause/Resume, Streak & FOMO Tuning

#### 🏷️ Card 2.1: Reels Pause/Resume Progress & Completion Events

**Description:**
Refactor `ReelsManager` so XP is earned only upon completing a full reel rather than passively per second. When the player lowers the phone (`Space` released), pause `currentReelTimer` and preserve the current clip so reels can be finished in bursts between traffic and Y-forks without losing progress. Emit clean C# events for reel progress and reel completion.

Key Files:
* `Assets/_Game/Scripts/Phone/System/ReelsManager.cs`
* `Assets/_Game/Scripts/Phone/System/PhoneSystem.cs`
* `Assets/_Game/Scripts/Phone/System/HandController.cs`

Definition of Done:
Lowering the phone mid-reel pauses playback and timer without resetting progress; raising it again resumes the same reel from where it stopped; finishing a reel fires `OnReelCompleted` once and cleanly swipes to the next clip.

**Checklist:**
- [ ] Update `ReelsManager.SetActive(bool active)` to resume the paused `VideoPlayer`, `AudioSource`, and `currentReelTimer` instead of resetting `currentReelTimer = 0f` and picking a new clip every time
- [ ] Pick a new initial clip only on fresh delivery start or immediately after a reel finishes / swipes
- [ ] Expose `NormalizedReelProgress` (`currentReelTimer / reelDuration`) and `event Action<float> OnReelProgressChanged`
- [ ] Emit `event Action<bool> OnReelCompleted` (`withoutInterruption` flag indicating if completed in one continuous hold)
- [ ] Add a clean progress bar / ring visual on the phone screen material or overlay Canvas synced to `OnReelProgressChanged`
- [ ] Reset current reel progress cleanly when `DeliveryActive` ends (`OnOrderSelectionStarted` / `OnDeliveryCompleted` / `OnDeliveryFailed`)

---

#### 🏷️ Card 2.2: Doomscroll Streak Multiplier & FOMO Playtest Modes

**Description:**
Add a Doomscroll Streak multiplier that rewards finishing reels consecutively without lowering the phone (`1.0x → 1.25x → 1.5x → 2.0x`), resetting the streak (but not reel progress) when `Space` is released. Update `FomoPostProcessController` and `FomoMeter` with Inspector-configurable playtest modes so the team can tune or soften the current `-10` exposure blackout.

Key Files:
* `Assets/_Game/Scripts/Phone/System/ReelsManager.cs`
* `Assets/_Game/Scripts/Phone/Fomo/FomoMeter.cs`
* `Assets/_Game/Scripts/Phone/Fomo/FomoPostProcessController.cs`
* `Assets/_Game/Scripts/Core/World/CameraShake.cs`
* `Assets/_Game/Scripts/Phone/System/PhoneSystem.cs`

Definition of Done:
Continuous reel watching builds up to a `2.0x` streak with visual/audio juice and resets cleanly on phone release; `FomoPostProcessController` supports switching between Soft Dimming, Restlessness Shake, and Off modes directly in the Inspector for playtesting.

**Checklist:**
- [ ] Track `CurrentStreakCount` and `StreakXpMultiplier` (`1.0x`, `1.25x`, `1.5x`, `2.0x`) when reels finish uninterrupted
- [ ] Reset streak back to `1.0x` on phone release (`SetScrolling(false)`) with `event Action<int, float> OnStreakChanged`
- [ ] Add visual/audio feedback hooks on reel completion (phone border pulse, `+XP` floating text, pitch-escalating dopamine chime)
- [ ] Add `FomoFeedbackMode` enum (`SoftDimming`, `RestlessnessShake`, `XpOnlyDisabled`) serialized on `FomoPostProcessController` / `FomoMeter`
- [ ] Cap `SoftDimming` `postExposure` floor (e.g. `-2.0f` instead of `-10f`) so low FOMO never causes pitch-black blind crashes
- [ ] Implement subtle steering/camera micro-shake in `RestlessnessShake` mode when FOMO drops below threshold (e.g. `< 25%`)

---

### 👤 DEV 3 – XP System, Run Progression & Draft UI

#### 🏷️ Card 3.1: Pure C# Run Progression, XP Curve & EditMode Tests

**Description:**
Create the run-scoped XP, leveling, and active perk tracking backend following `AGENTS.md` SoC rules. Keep all XP thresholds, streak math, and weighted 1-of-3 perk drafting logic in pure C# classes covered by EditMode unit tests, bridged to the scene via a thin `RunProgressionManager` MonoBehaviour.

Key Files:
* `Assets/_Game/Scripts/Core/Progression/ExperienceCalculator.cs` *(new)*
* `Assets/_Game/Scripts/Core/Progression/RunProgressionState.cs` *(new)*
* `Assets/_Game/Scripts/Core/Progression/RunProgressionManager.cs` *(new)*
* `Assets/_Game/Scripts/Core/Progression/PerkRarityDefinition.cs` *(new)*
* `Assets/_Game/Scripts/Core/Progression/RoguelikePerkDefinition.cs` *(new)*
* `Assets/_Game/Scripts/Editor/Tests/RunProgressionTests.cs` *(new)*

Definition of Done:
Completing reels grants immediate XP scaled by the Doomscroll Streak, crossing XP thresholds increments `CurrentLevel` and raises `OnLevelUpTriggered` with 3 distinct candidate perks rolled via extensible rarity drop chances (including upgradeable `Lv 1 → Lv 2` offers up to each perk's `maxLevel`), all pure C# math passes EditMode tests, and `RunGameOver` resets the run state to Level 1.

**Checklist:**
- [ ] Create `PerkRarityDefinition` `ScriptableObject` (ID, DisplayName, DropWeight/Chance, CardColor, FrameStyle) so designers can tune drop rates or add new rarities without code changes
- [ ] Create `RoguelikePerkDefinition` `ScriptableObject` (ID, Title, Description, Icon, PerkType, Rarity reference, `maxLevel`, and configurable per-level value increments / explicit `levelValues[]` array) under `Assets/_Game/Data/Perks/`
- [ ] Implement pure C# `ExperienceCalculator` (configurable base XP per level & scaling curve, handles multi-level overflow cleanly)
- [ ] Implement pure C# `RunProgressionState` tracking `CurrentLevel`, `CurrentXp`, `XpToNextLevel`, `OwnedPerks` (current level per perk), and rarity-weighted 3-card drafting without duplicates (excluding maxed perks and falling back cleanly if a rarity pool is exhausted)
- [ ] Create `RunProgressionManager` subscribing to `ReelsManager.OnReelCompleted` and exposing `OnXpChanged`, `OnLevelUpTriggered`, and `OnPerksChanged`
- [ ] Reset `RunProgressionState` on `GameManager.OnRunGameOver` (and expose `HasPerk` / `GetPerkLevel` / `GetPerkValue` query API)
- [ ] Write EditMode unit tests in `RunProgressionTests.cs` verifying XP scaling, streak multipliers, rarity drop-weight distribution, upgradeable perk caps, and full reset

---

#### 🏷️ Card 3.2: Mid-Drive Level-Up 1-of-3 Draft UI & Smooth Time Resume

**Description:**
Build the immediate mid-drive Level-Up selection popup (`LevelUpDraftUI`) triggered when `RunProgressionManager.OnLevelUpTriggered` fires. Pause gameplay cleanly, display 3 perk cards selectable via mouse or keyboard (`1/2/3`, `A/D` + `Enter`), apply the chosen perk immediately, and smoothly ramp `Time.timeScale` back to `1.0` over `0.6s` so the player can react to upcoming traffic and Y-forks.

Key Files:
* `Assets/_Game/Scripts/UI/HUD/LevelUpDraftUI.cs` *(new)*
* `Assets/_Game/Prefabs/UI/LevelUpDraftCanvas.prefab` *(new)*
* `Assets/_Game/Scripts/Core/State/PauseController.cs`
* `Assets/_Game/Data/Input/InputSystem_Actions.inputactions`

Definition of Done:
Leveling up mid-delivery immediately freezes the world, shows 3 readable perk cards, allows instant selection by mouse or keyboard, resumes driving with a smooth `0.6s` time-scale ease-in, and does not conflict with the `ESC` pause menu or cursor lock state.

**Checklist:**
- [ ] Create `LevelUpDraftCanvas.prefab` with 3 perk card slots (Icon, Rarity color/badge, Title, dynamic next-level Effect text, Upgrade badge `Lv 1 → Lv 2` when owned, hotkey label `1 / 2 / 3`)
- [ ] Subscribe `LevelUpDraftUI` to `RunProgressionManager.OnLevelUpTriggered`, set `Time.timeScale = 0f`, unlock/show cursor, and mute/duck driving audio cleanly
- [ ] Support New Input System keyboard selection (`1/2/3`, `A/D` or `Left/Right` + `Enter/Space`) alongside mouse hover/click
- [ ] Prevent `PauseController` (`ESC`) from opening pause menu over an active Level-Up draft
- [ ] Implement unscaled coroutine ramping `Time.timeScale` from `0.2f` to `1.0f` over `0.6s` after card selection and re-locking cursor for `DeliveryActive`
- [ ] Handle queued multi-level-ups gracefully if a single large XP burst crosses 2 levels

---

### 👤 DEV 4 – Roguelike Perk Implementations (`Algorithm Perks`)

#### 🏷️ Card 4.1: Phone, Utility & Protection Roguelike Perks

**Description:**
Create the `PerkRarityDefinition` and `RoguelikePerkDefinition` assets for the phone, utility, and protection perks (Common, Rare, and Epic) and integrate them into gameplay systems, including migrating `BumperArmor` out of permanent meta-upgrades.

Key Files:
* `Assets/_Game/Data/Perks/` *(new ScriptableObject assets)*
* `Assets/_Game/Scripts/Phone/System/HandController.cs`
* `Assets/_Game/Scripts/Phone/System/ReelsManager.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleHealth.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleCollisionHandler.cs`
* `Assets/_Game/Scripts/UI/HUD/DashboardNavigationUI.cs`
* `Assets/_Game/Scripts/Navigation/RouteController.cs`
* `Assets/_Game/Scripts/Environment/Obstacles/ObstacleData.cs`

Definition of Done:
All phone, utility, and protection perks listed below respect their configured `maxLevel` and per-level increments, function reliably when drafted/upgraded during a run, and cease to apply after `RunGameOver`.

**Checklist:**
- [ ] **Peripheral GPS** *(Common, Max Lv 1)*: Display a compact corner HUD turn arrow + distance countdown whenever the phone is raised over the dashboard
- [ ] **No-Penalty Reroute** *(Common, Max Lv 1)*: Reduce missed-turn penalty in `RouteController` from `-5.00 €` to `0 €`
- [ ] **Fast-Forward Algorithm** *(Rare, Max Lv 3)*: Reduce `ReelsManager.reelDuration` per level (`-20% / -35% / -50%` configurable) for faster XP farming
- [ ] **Bumper Armor** *(Rare, Max Lv 2, migrated)*: Absorb `1` collision per delivery (`2` at Lv 2) without HP loss or speed penalty (replaces permanent `UpgradeManager` behavior)
- [ ] **Picture-in-Picture (PiP)** *(Epic, Max Lv 1)*: Shrink and move the phone to a translucent corner view during `DeliveryActive` scrolling for clear center-road vision (replaces old Phone Mount)
- [ ] **Algorithm Overdrive** *(Epic, Max Lv 1)*: Scale Doomscroll Streak faster (`1.0x → 1.5x → 2.0x → 3.0x XP`) and add a `1.5s` grace window on phone release so dodging obstacles does not break the streak
- [ ] **Cone Crusher** *(Epic, Max Lv 1)*: Non-traffic obstacles (cones, trash, light barricades) shatter harmlessly on impact with zero HP damage and zero slowdown (traffic cars still deal damage)

---

#### 🏷️ Card 4.2: Driving, Weather & Economy Synergy Perks

**Description:**
Implement the stat-scaling, weather, and risk-reward economy perks across Common, Rare, and Epic tiers that create distinct roguelike builds ("Speed Greed", "Doomscroll Tycoon", "Storm Courier") and make higher-day quotas survivable.

Key Files:
* `Assets/_Game/Data/Perks/` *(new ScriptableObject assets)*
* `Assets/_Game/Scripts/Economy/Rewards/DeliveryRewardCalculator.cs`
* `Assets/_Game/Scripts/Core/Shift/ShiftManager.cs`
* `Assets/_Game/Scripts/Core/World/WorldSpeedController.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleMovement.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleHealth.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleCollisionHandler.cs`
* `Assets/_Game/Scripts/Environment/Weather/WeatherManager.cs`
* `Assets/_Game/Scripts/Environment/Weather/WindshieldRainEffect.cs`

Definition of Done:
Driving, weather, and economy perks read their current level values from `RunProgressionManager`, integrate cleanly with `DeliveryRewardCalculator`, `ShiftManager`, and `WeatherManager` (zero per-frame allocations), and show accurate breakdowns on `DeliverySummaryUI`.

**Checklist:**
- [ ] **Rain-X Windshield** *(Common, Max Lv 1)*: Clear rain occlusion intensity in `WindshieldRainEffect` and add a `+15%` bad-weather delivery tip when raining
- [ ] **Heavy Foot** *(Common, Max Lv 3)*: Increase vehicle top speed and acceleration by `+8%` per level (`+8% / +16% / +24%`)
- [ ] **Reinforced Frame** *(Common, Max Lv 3)*: Immediately heal `+20 HP` on pickup/upgrade and increase Max HP by `+15` per level
- [ ] **Monetized Brainrot** *(Rare, Max Lv 3)*: Grant `+0.50 €` per level (`+0.50 / +1.00 / +1.50 €`) directly to `WalletManager` / shift earnings on every `ReelsManager.OnReelCompleted`
- [ ] **Post-Reel Adrenaline** *(Rare, Max Lv 2)*: Trigger strictly on **full reel completion** (`OnReelCompleted`, never on phone release) — grant `4s` (`6s` at Lv 2) of `+20%` speed boost and slowed delivery timer
- [ ] **Thermal Hot-Bag** *(Rare, Max Lv 2)*: Boost `TimeTip` payout by `+30%` (`+50%` at Lv 2), but add `-2.00 €` extra damage penalty per collision during the delivery
- [ ] **Tax Write-Off** *(Epic, Max Lv 2)*: Reduce tonight's mandatory `DailyBills` by `25%` (`40%` at Lv 2)
- [ ] **VIP Express** *(Epic, Max Lv 1)*: Finishing a delivery with `> 35%` time remaining doubles `TimeTip` and awards an instant XP burst equal to 1 full reel
- [ ] Add optional **Viral / Gold Reel** hook in `ReelsManager` (stub/disabled by default for MVP, ready for post-playtest content spice)

---

### 👤 DEV 5 – Garage Meta Rebalance & Run HUD

#### 🏷️ Card 5.1: Rebalance `Doom Garage` Permanent Meta-Upgrades

**Description:**
Rebalance `UpgradeManager` and `CourierUpgradeItem` assets so `Doom Garage` contains **exclusively permanent meta-upgrades and cosmetics** (retiring permanent `BumperArmor`, `PhoneMount`, and `EnergyShot` / consumables so the boundary between permanent Garage upgrades and run-only Level-Up Perks stays crystal clear). Add clear budget warnings in `ShopAppUI` so players see how much cash buffer remains for tomorrow's bills.

Key Files:
* `Assets/_Game/Scripts/Economy/Upgrades/UpgradeType.cs`
* `Assets/_Game/Scripts/Economy/Upgrades/UpgradeManager.cs`
* `Assets/_Game/Scripts/Economy/Upgrades/CourierUpgradeItem.cs`
* `Assets/_Game/Scripts/Phone/Apps/ShopAppUI.cs`
* `Assets/_Game/Scripts/Phone/Apps/ShopItemView.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleHealth.cs`
* `Assets/_Game/Scripts/Player/Vehicle/VehicleMovement.cs`
* `Assets/_Game/Resources/Upgrades/`

Definition of Done:
`BumperArmor`, `PhoneMount`, and consumables (`EnergyShot`) are removed from the `Doom Garage` catalog; balanced tiered permanent stat upgrades (`EngineTune`, `SportSuspension`, `ReinforcedChassis`, `FocusTraining`) and cosmetics (`CoconutFreshener`, `RacingStripes`) persist across runs; `ShopAppUI` displays remaining buffer vs. next day's bills.

**Checklist:**
- [ ] Remove `BumperArmor` shield, `PhoneMount` shake reduction, and `EnergyShot` consumable logic from `UpgradeManager` (append new `UpgradeType` entries at the end of the enum per `UpgradeType.cs` comment rules)
- [ ] Add balanced permanent meta-upgrades (Tier 1–3 modest increments): `EngineTune` (`+5%` max speed), `SportSuspension` (`+8%` steering responsiveness), `ReinforcedChassis` (`+10` Max HP), `FocusTraining` (`-8%` FOMO drain)
- [ ] Keep cosmetics (`CoconutFreshener`, `RacingStripes`) functional and persistent across runs
- [ ] Update `ShopAppUI` to display `"Remaining after purchase: €XX • Tomorrow's bills: €YY"` before confirming or hovering an item
- [ ] Update `UpgradeInventoryTests.cs` to reflect the rebalanced permanent-only catalog

---

#### 🏷️ Card 5.2: Run HUD (XP Bar, Doomscroll Streak, Overtime & Debt Status)

**Description:**
Build clean, zero-allocation HUD widgets communicating the new roguelike state to the player: live Level & XP progress bar during driving, active Doomscroll Streak badge on the phone, remaining Overtime ride counter (`3/3 + 1/2 OT`), and clear red warning styling whenever `WalletBalance` is negative or below today's `DailyBills`.

Key Files:
* `Assets/_Game/Scripts/UI/HUD/RunProgressionHUD.cs` *(new)*
* `Assets/_Game/Scripts/UI/HUD/GameUIController.cs`
* `Assets/_Game/Scripts/Phone/Apps/ShiftPanelUI.cs`
* `Assets/_Game/Scripts/Phone/Apps/DriverProfileWidget.cs`
* `Assets/_Game/Scripts/Economy/WalletManager.cs`

Definition of Done:
Player always sees current Level/XP bar and active streak while driving/scrolling without per-frame string allocations; phone lobby clearly warns when the player is in debt or short of today's bills and shows exact remaining Overtime deliveries.

**Checklist:**
- [ ] Create `RunProgressionHUD` subscribing to `RunProgressionManager.OnXpChanged` and `ReelsManager.OnStreakChanged` (only updates `TMP_Text` when integer values change)
- [ ] Add Level-Up & Streak juice animations (bar fill tween, streak multiplier pop `x1.5!`)
- [ ] Update `WalletManager` display widgets (`DriverProfileWidget`, `ShiftPanelUI`) to format negative debt balances cleanly in red (e.g. `-€12.50 (DEBT)`)
- [ ] Show a clear warning badge on `ShiftPanelUI` when `WalletBalance < DailyBills` (`Bankruptcy Risk! Earn €XX more`)
- [ ] Display remaining Overtime deliveries (`OT: 1/2`) on `ShiftPanelUI` once `DailyQuota` is met

---

## 🛠️ Future / Post-MVP Polishing Pool (Optional Cards)

These cards are intentionally deferred until after core Sprint 03 playtesting:

- **Future Card A – Dual-Currency Economy Split:** If 1-currency (`€`) spending on permanent `Doom Garage` upgrades proves too swingy during playtesting, split into Run Cash (`€` for bills, penalties, and repairs) and Meta Currency (*Courier Stars* earned per survived day/run for permanent `Doom Garage` unlocks).
- **Future Card B – Bonus Reel Types ("Spice"):** Add rare *Gold/Viral Reels* (`5s`, `2x XP` + cash tip) and voluntary *Adrenaline Reels* (`3x XP` + speed surge) in `ReelsManager` — strictly positive/risk-reward, zero punishing spam reels.
- **Future Card C – Active Run Perks Pause Summary:** Add a compact "Active Perks" icon row to `PauseMenuUI` so players can inspect their current build mid-run.
