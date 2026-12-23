# AGENTS.md – DoomDriver: Project & Architectural Manual

> **Purpose of this document:** This file serves as permanent context, an architectural guide, and a binding reference point for all AI agents and human developers working on the **DoomDriver** project. Follow the principles and structure described here for every subsequent prompt and development step.

---

## 1. Project Overview & High Concept

* **Project name:** DoomDriver
* **Genre:** First‑Person Courier Simulation / Psychological Driving Hazard
* **Core Direction:** Mission‑based courier loop (*Bolt Food / Wolt* style), where the driver battles digital addiction to their phone (scrolling DoomTok reels, FOMO syndrome) while navigating city streets and managing daily shift quotas and bills.

### Main Gameplay Loop:
1. **Day Briefing & Lobby (`DayBriefing` / `OrderSelection`):**
   * The player sits in a parked car (`WorldSpeedController.CurrentSpeed == 0f`).
   * On the phone (`PhoneOSController`), they clock in and select from available delivery orders (varying in route length, reward, difficulty, and time limit).
2. **Active Delivery (`DeliveryActive`):**
   * The world moves (`WorldMover` driven by `WorldSpeedController`).
   * The player steers smoothly along X (`VehicleMovement`) and controls speed (`W` / `S`).
   * Dashboard GPS (`DashboardNavigationSource` / `DashboardNavigationUI`) guides the player through upcoming turns and Y-forks.
   * **Near-Miss Rewards:** Dodging a real threat with a tight gap at speed (`NearMissDetector` → `NearMissTracker`) pays a capped euro bonus on successful delivery. See `Docs/Sprints/Near_Miss_Rewards.md`.
   * **FOMO Distraction:** `FomoMeter` drains continuously. Holding `Space` raises the phone (`HandController`), plays reels (`ReelsManager`), and refills FOMO at the cost of road visibility.
   * **Navigation & Traffic:** Missing a turn triggers *Recalculating* (`RouteController` + `RoutePlanQueue`), extending the route and applying financial penalties. Traffic cars drive in the player's direction, change lanes with blinkers, split at Y-forks (`TrafficManager`) and make way when the player flashes the high beams (`F`, `HighBeamFlasher`); roadworks and curb clutter are static (`ObstacleSpawner`). Colliding with any of them (`VehicleCollisionHandler`, `VehicleHealth`) reduces car HP and final reward.
3. **Evaluation (`DeliveryCompleted` / `DeliveryFailed` / `DaySummary`):**
   * `DeliveryProgressTracker` signals completion (`OnTargetDistanceReached`); `DeliveryRewardCalculator` computes base fee, tips, overtime bonuses, and damage/missed-turn deductions.
   * Failures (`VehicleCrash` or `TimeExpired`) are processed by `DeliveryPenaltyManager` and displayed by `DeliveryFailurePanelUI` subclasses (`DeliveryFailedUI`, `DeliveryExpiredUI`).
   * At the end of the shift (`DaySummary`), daily bills are settled and the player can buy upgrades (`UpgradeManager`, `ShopAppUI`) before advancing to the next day.

---

## 2. Architecture & Tech Stack

* **Engine & Render Pipeline:** Unity 2022.3+ / Unity 6, **Universal Render Pipeline (URP)**.
* **Input System:** Unity **New Input System** (`InputSystem_Actions`).
* **Text & UI:** **TextMeshPro (TMP)**, URP Post‑Processing Volumes (`Vignette`, `ColorAdjustments`, `DepthOfField`).
* **Video & Audio:** Unity `VideoPlayer` with `RenderTexture` for the phone screen, `AudioSource` for engine, collisions, GPS cues, wipers, and reels audio.

### Directory Structure (`Assets/_Game/`):
```
Assets/_Game/
├── Audio/                 # SFX for engine, collisions, GPS beeps, UI
├── Data/
│   ├── Input/             # InputSystem_Actions (.inputactions and generated C# class)
│   ├── Gameplay/          # NearMissConfig.asset (near-miss detection & reward tunables), TrafficConfig.asset (traffic density, speeds, lane changes, forks)
│   ├── Orders/            # ScriptableObjects or order definitions
│   └── Tutorial/          # TutorialStepsConfig.asset (ScriptableObject)
├── Materials/             # Interior, screen, road, obstacle, windshield glass materials
├── Models/                # 3D models (car cockpit, steering wheel, dashboard, city)
├── Prefabs/
│   ├── Cars/              # Traffic models (Ambulance, Police, Taxi, Car_1...)
│   ├── Core/              # GameManager, AudioManager
│   ├── Environment/       # Road segments (straight, intersection, Y-fork)
│   ├── Navigation/        # GPS display, navigation cues
│   ├── Obstacles/         # Cones, barriers, trash
│   ├── Phone/             # Hand with phone, PhoneOSCanvas prefab
│   └── Player/            # Car interior, steering wheel, camera
├── Reels/                 # .mp4 videos and matching .mp3 tracks
├── RenderTextures/        # RenderTextures for phone and dashboard screens
├── Scenes/
│   ├── LoadingScreenMenu  # Main menu / loading scene
│   ├── EnviromentScene    # Main game scene (Lobby + Driving)
│   └── _Tests/            # Isolated test scenes
├── Scripts/
│   ├── Audio/             # AudioManager
│   ├── Core/              # State/ (GameManager, GameState, PauseController, GameDebugHotkeys), Shift/ (ShiftManager, DailyShiftBriefing, DispatcherMessageGenerator, DeliveryProgressTracker), Tutorial/ (TutorialManager, TutorialStepsConfig), World/ (WorldMover, WorldSpeedController, CameraShake)
│   ├── Economy/           # WalletManager, Orders/ (DeliveryOrder, OrderDifficultyProfile, OrderManager), Rewards/ (DeliveryResult, DeliveryFailureResult, DeliveryRewardCalculator, DeliveryPenaltyManager), Upgrades/ (CourierUpgradeItem, UpgradeType, UpgradeInventory, UpgradeManager)
│   ├── Editor/            # Editor setup tools & Tests/ (EditMode unit tests)
│   ├── Environment/       # Road/ (EnvironmentSpawner, RoadChunk, RoutePlanQueue, DeliveryFinishLineSpawner, ScrollTexture), Obstacles/ (ObstacleData, ObstacleSpawner, ForkCrashBarrier), Traffic/ (pure: TrafficSimulation, TrafficCar, TrafficVehicleClass, LaneReservationMap, RoadLanes, CarFollowing, LaneChangePlanner, LaneChangeManeuver, ForkTrafficPath, RoadworkPlanner, TurnSignalPattern; Unity: TrafficManager, TrafficSpawner, TrafficVehicle, VehicleSignalLights, TrafficConfig), Weather/ (WeatherManager, WeatherPreset, AtmosphereWeatherReceiver, RoadWetnessReceiver, VehicleWindshieldWeather, WindshieldRainEffect, WindshieldWiperController)
│   ├── Navigation/        # RouteController, WorldTurnExecutor, TurnTrigger, DashboardNavigationSource
│   ├── Phone/             # System/ (PhoneSystem, HandController, ReelsManager, PhoneScreenAccessPolicy), Fomo/ (FomoMeter, FomoPostProcessController, PhoneCameraFocusController), OS/ (PhoneOSController, PhoneInputNavigator, IPhoneNavigable, PhoneDisplay, PhoneClockUI, PhonePopupUI, PhoneUIStyle, NotificationManager, AppIconView, AppTopBar), Apps/ (CourierAppUI, OrderCardView, ShiftPanelUI, DailyGoalWidget, DriverProfileWidget, ShopAppUI, ShopItemView)
│   ├── Player/            # Vehicle/ (VehicleMovement, VehicleInputReader, HighBeamFlasher, VehicleCollisionHandler, CollisionDamageRules, VehicleHealth, BodyBounds), NearMiss/ (NearMissRules, NearMissScoreKeeper, NearMissConfig, NearMissDetector, NearMissTracker), Visuals/ (SteeringWheelVisual, VehicleBodyRoll, VehicleAudio, VehicleVFX, DashboardGauges), Upgrades/ (CosmeticUpgradeInstaller, CosmeticUpgradeView)
│   ├── UI/                # HUD/ (GameUIController, DeliveryTimerUI, UIHealthBar, DashboardNavigationUI, NearMissPopupUI), Delivery/ (DeliverySummaryUI, DeliveryFailurePanelUI, DeliveryFailedUI, DeliveryExpiredUI), Menus/ (LoadingScreenManager, PauseMenuUI, TutorialUI), Effects/ (ButtonHoverScale, FloatingUI, PhoneActionButton, PulseOutlineColor, UIMouseParallax, VHSOverlay)
│   └── _Tests/            # Isolated demo/test scripts
└── Settings/              # URP assets, post‑process profiles
```

---

## 3. Game State Machine

Driven by `GameManager`:
```mermaid
stateDiagram-v2
    [*] --> DayBriefing
    DayBriefing --> OrderSelection : Shift started
    OrderSelection --> DeliveryActive : Player confirms order on phone
    DeliveryActive --> DeliveryCompleted : Target distance reached
    DeliveryActive --> DeliveryFailed : Car destroyed (0 HP) / Time expired
    DeliveryCompleted --> OrderSelection : Return to Lobby (or DaySummary if quota met)
    DeliveryFailed --> OrderSelection : Return to Lobby
    OrderSelection --> DaySummary : Clock out / End Shift
    DaySummary --> DayBriefing : Advance to Next Day
```

---

## 4. Binding Architectural Rules (SoC & Component Design)

Every agent and developer **must** follow these rules when writing or refactoring code:

1. **Strict Separation of Concerns (SoC) & Small Components:**
   * One component = one clear responsibility. Never combine gameplay/math logic, input reading, camera manipulation, post-processing, and UI rendering in a single `MonoBehaviour`.
   * **Examples to follow:**
     * `PhoneSystem` coordinates state; `FomoMeter` tracks FOMO math; `PhoneCameraFocusController` handles FOV/tilt; `FomoPostProcessController` handles URP `Volume` overrides.
     * `VehicleMovement` handles lateral kinematics and maneuvers; `VehicleInputReader` reads input; `SteeringWheelVisual` and `VehicleBodyRoll` handle visuals.
     * `WeatherManager` interpolates `WeatherStateSnapshot`; `AtmosphereWeatherReceiver`, `RoadWetnessReceiver`, and `VehicleWindshieldWeather` apply visuals to their respective targets.
     * `TrafficSimulation` (pure C#) makes every driving decision; `TrafficManager` samples the scene and steps it; `TrafficSpawner` pools cars; `TrafficVehicle` applies the pose; `VehicleSignalLights` blinks.
     * `DeliveryProgressTracker` tracks distance/time; `DeliveryRewardCalculator` calculates `DeliveryResult`.
     * `RouteController` handles navigation/GPS/outcomes; `WorldTurnExecutor` runs the physical world pivot coroutine; `RoutePlanQueue` manages the pure C# chunk queue.

2. **No God Objects & No Runtime `AddComponent` Wiring:**
   * **Never** use a central manager (such as `GameManager`) to dynamically `AddComponent` unrelated systems onto one `GameObject`.
   * Scene managers should be organized cleanly under a `Managers` parent object grouped by domain (`Core`, `World`, `Navigation`, `Economy`, `Shift`, `Weather`, `UI`).
   * Keep Editor-only debug hotkeys isolated (e.g., `GameDebugHotkeys`), never inside core state machines.

3. **Data-Driven Configuration (`ScriptableObject`) & DRY:**
   * Store designer-tunable content (tutorial copy, weather presets, upgrade items, difficulty profiles) in `ScriptableObject` assets under `Assets/_Game/Data/` rather than hardcoding text or large `switch` blocks in C#.
   * Never duplicate `MonoBehaviour` logic across similar UI panels or systems — extract a shared base class (e.g., `DeliveryFailurePanelUI` for `DeliveryFailedUI` and `DeliveryExpiredUI`) or a pure C# helper.

4. **Avoid Fragile Scene Lookups & Unused Singletons:**
   * **Never** use `GameObject.Find("...")` or `GameObject.FindGameObjectsWithTag("...")` for runtime gameplay logic. Prefer `[SerializeField]` Inspector references, `GetComponent<T>()` on the same object, or tracked `List<T>` collections (e.g., `ObstacleSpawner.activeObstacles`, `TrafficManager.ActiveHazards`, `EnvironmentSpawner.ActiveChunks`).
   * Do not create new `static Instance` singletons unless a system genuinely needs global access. Any singleton **must** clear `if (Instance == this) Instance = null;` in `OnDestroy()`.

5. **Decoupled Event-Driven Communication:**
   * Systems communicate via C# `event Action<...>` (e.g., `FomoMeter.OnFomoChanged`, `WeatherManager.OnWeatherUpdated`, `DeliveryProgressTracker.OnTargetDistanceReached`, `VehicleHealth.OnHealthChanged`), never by directly mutating another system's UI or internal state.

---

## 5. Coding Conventions & Performance Rules

1. **Unity New Input System:** Always use `InputSystem_Actions`. No legacy `Input.GetKey()` or `Input.GetAxis()`.
2. **Encapsulation & Inspector:** Prefer `[SerializeField] private` over public fields. Expose read-only data via C# properties.
3. **Zero Per-Frame Allocations & Lookups:**
   * **Never** call `GetComponent<T>()`, `FindFirstObjectByType<T>()`, `FindObjectOfType<T>()`, or `GameObject.Find()` inside `Update()`, `FixedUpdate()`, or `LateUpdate()`. Cache references in `Awake()` or `Start()`.
   * Avoid allocating strings every frame in UI (e.g., `PhoneClockUI` updates `TMP_Text` only when the minute changes; `GameUIController` updates distance text only when integer meters change).
4. **Pure C# Logic for Testability:** Keep pure algorithms and calculations (e.g., `RoutePlanQueue`, `DeliveryRewardCalculator.Calculate`, `PhoneScreenAccessPolicy`) free of `MonoBehaviour` / scene dependencies so they can be covered by EditMode unit tests.
5. **`.meta` Files & Prefab-First Workflow:** Every new `.cs` or `.asset` file must be committed together with its `.meta` file. Place reusable component setups on prefabs in `Assets/_Game/Prefabs/` rather than relying on runtime `AddComponent`.
6. **Null Safety:** Always null-check external references and singleton `Instance` properties before accessing them.

---

## 6. Sprints & Project Management

Specific tasks for each sprint, team assignments, and acceptance criteria are archived in:
📁 **[`Docs/Sprints/`](Docs/Sprints/)**
