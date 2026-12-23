# DEV 5 – Run HUD (XP Bar, Doomscroll Streak, Overtime & Debt Status) & UX Polish

> **Sprint Reference:** [Sprint 03 – Card 5.2](./Sprint_03_Roguelike_Reels_and_Progression.md#️-card-52-run-hud-xp-bar-doomscroll-streak-overtime--debt-status)  
> **Branch:** `feature/run-progression-hud`

---

## 1. Overview

This feature set implements the live roguelike progression HUD and courier lobby financial/overtime indicators, together with key navigation, phone UX, and driving feel improvements:

1. **Run Progression HUD (`RunProgressionHUD.cs` & `RunProgressionHUD.prefab`):**
   - Live **Level & XP progress bar** (`LVL X`, `current / next XP`) visible during `DeliveryActive`.
   - Active **Doomscroll Streak badge** (`STREAK x1.25!`, `x1.5!`, `x2.0!`) with tilted placement beside the XP bar and scale-pop / flash juice animations.
   - **Zero per-frame allocations:** caches integer `lastLevel`, `lastXp`, `lastXpToNext`, `lastStreakCount`, and `lastMultiplierHundredths`; `TMP_Text` strings are only rebuilt when integer values change.
   - Reliable bar fill via `ApplyBarFill()` driving `RectTransform.anchorMax.x` when no fill sprite is assigned, paired with smooth fill tweening.
   - **0.5s Streak Release Grace Window** (`ReelsManager.streakReleaseGraceSeconds` & `ReelPlaybackTracker`): releasing `Space` briefly to glance at the road preserves the active Doomscroll Streak and uninterrupted reel state.

2. **Wallet Debt, Bankruptcy Warning & Overtime UI (`WalletManager`, `DriverProfileWidget`, `ShiftPanelUI`, `GameUIController`):**
   - Pure static helpers on `WalletManager`:
     - `FormatBalance(float amount, bool includeDebtTag = true)`
     - `IsAtBankruptcyRisk(float walletBalance, float dailyBills)`
     - `CalculateBankruptcyShortfall(float walletBalance, float dailyBills)`
   - Negative wallet balances render cleanly in red (`-€12.50`, without overflowing `(DEBT)` suffix in compact phone pills) on `DriverProfileWidget` and `ShiftPanelUI`.
   - `ShiftPanelUI` displays a **`BankruptcyWarningBadge`** directly below the active Shift Card (above `YOUR APPS`) inside `HomeScreenPanel`'s `VerticalLayoutGroup` whenever `WalletBalance < DailyBills` (`Bankruptcy Risk! Earn €XX.XX more`), collapsing automatically when covered.
   - Overtime counter displayed both on `ShiftPanelUI` (`3/3 • OT: 0/2`) and `GameUIController` (`Day X • 3/3 + 1/2 OT`), and the delivery distance HUD (`0 / 500 m`) is hidden outside `DeliveryActive`.

3. **Phone Home Screen Keyboard Navigation & Layout Cleanup:**
   - Added [`PhoneNavigableButton.cs`](../../Assets/_Game/Scripts/Phone/OS/PhoneNavigableButton.cs) (`IPhoneNavigable`) so all Shift Card CTA buttons (`START SHIFT`, `OPEN QUICK-BITE`, `CLOCK OUT`, `Advance to Day X`) are fully navigable with `WASD` / Arrow keys / `Enter` / `Space` alongside mouse hover/click.
   - Added `PhoneOSController.RefreshHomeNavigation(int preferredIndex)` so focus resyncs cleanly whenever the active shift card changes.
   - Disabled the dark `BottomNavBar` background `Image` in `PhoneOSCanvas.prefab` so it no longer overlaps the bottom app subtitle (`Doom Bank`) while keeping `BackButton` intact.

4. **GPS Destination Awareness, Toggleable Side Boundary Damage & Earlier Traffic Prepopulation:**
   - **GPS Destination & Arrival:** Added `DashboardNavigationSource.Maneuver.Destination`. `RouteController.UpdateUpcomingManeuverGPS()` compares upcoming intersection / queued turn distances against `DeliveryProgressTracker.RemainingDistance` so intersections past the finish line are ignored and the GPS displays **`Destination ahead`** with exact meters to goal. Upon `GameState.DeliveryCompleted`, `DashboardNavigationUI` displays green **`Arrived!`** / **`0 m`**.
   - **Toggleable Side Boundary Damage:** Added `GameManager.EnableSideBoundaryDamage` (`enableSideBoundaryDamage = false` by default, plus `SetSideBoundaryDamageEnabled(bool)` for future game modes). When disabled, `VehicleCollisionHandler` ignores `ObstacleType.Edge` collisions (no damage, bump jump, or slowdown) and `VehicleMovement` clamps smoothly at `minRoadX` / `maxRoadX` without curb bounce, camera shake, or crash SFX. *(Changed by [Moving Traffic](./Moving_Traffic.md): the toggle now covers only the road edge itself; clutter lying at the curb always deals light damage.)*
   - **Earlier Initial Traffic:** `ObstacleSpawner` pre-populates initial obstacles from `initialSafeClearance` (`65 m`, configurable in Inspector) up to `spawnDistanceForward` (`160 m`) on delivery start while respecting intersection safety zones.
   - **Editor Console Cleanup:** Removed `[InitializeOnLoadMethod]` from `YForkPrefabBuilder.cs` to stop repeated startup log spam.

---

## 2. Key Files

| File | Role |
| :--- | :--- |
| `Assets/_Game/Scripts/UI/HUD/RunProgressionHUD.cs` | Zero-allocation XP bar, Level-Up & Doomscroll Streak HUD widget |
| `Assets/_Game/Prefabs/UI/RunProgressionHUD.prefab` | Prefab-first HUD layout wired to `GameUIController` in `EnviromentScene` |
| `Assets/_Game/Scripts/Economy/WalletManager.cs` | Pure static balance formatting & bankruptcy risk helpers |
| `Assets/_Game/Scripts/Phone/Apps/DriverProfileWidget.cs` | Red negative balance display with cent-level caching |
| `Assets/_Game/Scripts/Phone/Apps/ShiftPanelUI.cs` | Bankruptcy warning badge, Overtime counter, keyboard-navigable CTAs |
| `Assets/_Game/Scripts/Phone/OS/PhoneNavigableButton.cs` | `IPhoneNavigable` adapter for Shift Card buttons |
| `Assets/_Game/Scripts/Phone/OS/PhoneOSController.cs` | `RefreshHomeNavigation()` for dynamic Home Screen CTA buttons |
| `Assets/_Game/Prefabs/Phone/PhoneOSCanvas.prefab` | Disabled dark `BottomNavBar` background `Image` |
| `Assets/_Game/Scripts/Phone/System/ReelsManager.cs` | `0.5s` streak release grace timer |
| `Assets/_Game/Scripts/Phone/System/ReelPlaybackTracker.cs` | Interruption tracking aligned with streak grace window |
| `Assets/_Game/Scripts/UI/HUD/GameUIController.cs` | Wired `RunProgressionHUD`, Overtime HUD formatting, hide distance outside driving |
| `Assets/_Game/Scripts/Navigation/DashboardNavigationSource.cs` | Added `Maneuver.Destination` |
| `Assets/_Game/Scripts/Navigation/RouteController.cs` | Suppress turns past destination; publish exact meters to finish |
| `Assets/_Game/Scripts/UI/HUD/DashboardNavigationUI.cs` | `Destination ahead` label and `Arrived!` / `0 m` completion state |
| `Assets/_Game/Scripts/Core/State/GameManager.cs` | `EnableSideBoundaryDamage` gameplay modifier toggle |
| `Assets/_Game/Scripts/Player/Vehicle/VehicleCollisionHandler.cs` | Respects `GameManager.EnableSideBoundaryDamage` for `ObstacleType.Edge` |
| `Assets/_Game/Scripts/Player/Vehicle/VehicleMovement.cs` | Smooth road-edge clamp when side boundary damage is disabled |
| `Assets/_Game/Scripts/Environment/Obstacles/ObstacleSpawner.cs` | Initial traffic prepopulation from `initialSafeClearance` (65 m) |
| `Assets/_Game/Scripts/Editor/YForkPrefabBuilder.cs` | Silenced automatic `[InitializeOnLoadMethod]` log spam |
