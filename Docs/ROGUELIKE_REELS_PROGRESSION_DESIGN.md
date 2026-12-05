# DoomDriver – Roguelike Progression, Reels XP & Run-Over Design

> **Document Purpose:** Design and architectural specification for transforming the phone reels mechanic from a passive "FOMO tax" into a full **roguelike risk-reward loop** featuring XP, mid-drive level-up powerups, capped Overtime, and a clear end-of-day run-loss condition.  
> **Status:** Design proposal ready for implementation and playtesting (builds on `Docs/WORKDAY_LIFECYCLE_GUIDE.md` and architectural rules in `AGENTS.md`).

---

## 1. Core Vision: From "Annoying Tax" to Greed (Risk vs. Reward)

In the current version (`FomoMeter` + `ReelsManager`), the phone acts purely as a negative obligation: FOMO constantly drains (`-8/s`), `FomoPostProcessController` darkens the screen, and the player holds `Space` solely to regain visibility.

The new design flips the player's psychology:
* **Watching reels = the primary source of XP and power (perks).**
* Escalating difficulty across days (higher `DailyQuota`, higher `DailyBills`, denser traffic) ensures that **without level-up powerups, the player cannot survive economically or mechanically by Day 3–4**.
* The player raises the phone **voluntarily out of greed** (*"Just 1 more second before this Y-fork so I finish this reel!"*), aligning the player's actual emotion with the game's core theme of smartphone addiction.

---

## 2. Reels, XP System & Doomscroll Streak

### 2.1 Core XP Rule
* XP is **not awarded passively per second** while holding `Space`.
* The full XP reward is granted **only when the player finishes watching the current reel** (e.g., `3.0 s` based on the configured reel duration/timer).
* This prevents mindless `0.2 s` `Space` tapping — the player must genuinely commit attention to the phone.

### 2.2 Progress Pause & Resume When Lowering the Phone
To prevent harder days with heavy traffic and frequent `RoadChunk_YFork` intersections from feeling frustrating:
* When the player releases `Space` (lowers the phone), **the current reel's progress simply pauses** rather than resetting (`ReelsManager` retains both `currentReelTimer` and the active clip).
* Raising the phone again resumes playback from where it stopped, allowing the player to finish a reel safely in bursts between obstacles.

### 2.3 Doomscroll Streak (Juice & Multiplier)
To still reward bold, uninterrupted watching:
* Completing a full reel (and continuing into subsequent reels) **in one continuous hold without lowering the phone** builds a **Doomscroll Streak** (e.g., `x1.0 → x1.25 → x1.5 → x2.0` XP).
* Lowering the phone (`Space` release) **does not erase in-progress reel time**, it only resets the active Streak back to `x1.0`.
* **Visual / Audio Juice:** A colored border can pulse around the phone as the streak grows, accompanied by a floating `+XX XP (STREAK x1.5!)` popup and an escalating dopamine chime on completion.

### 2.4 Reel Types (Current MVP vs. Future Spice)
* **Current (MVP):** No "bad" or punishing reels. Every completed reel awards clean XP so the player never feels forced to skip filler or deal with annoying popups.
* **Optional Future Spice (post-MVP playtesting):**
  * *Viral / Gold Reel:* Rare clip with a gold border — longer duration (e.g., `5 s`), awarding **2× XP** or a small cash tip (*Creator Bonus*).
  * *Adrenaline Reel:* **3× XP**, but temporarily boosts vehicle speed or adds mild shake while playing — a voluntary opportunity for confident players, never a mandatory punishment.

---

## 3. FOMO Effect (Playtest Parameterization)

Because XP now drives phone engagement naturally, the current heavy blackout (`postExposure` dropping down to `-10f` in `FomoPostProcessController.cs`) may feel overly punishing. The FOMO penalty should be Inspector-configurable so we can compare modes during playtesting:

| Playtest Mode | Behavior at Low FOMO | Playtest Notes |
| :--- | :--- | :--- |
| **A. Softened Dimming** *(Recommended default)* | Mild vignette + gentle darkening (capped around `-1.5` to `-2.5` post-exposure instead of `-10`), never pitch black | Reminds the player to check the phone without causing unfair blind crashes |
| **B. Physical Restlessness (Wheel / Hand Shake)** | Subtle steering/camera micro-shake and more frequent notification pings (`NotificationManager`) | Conveys distraction/nervousness thematically without hurting visibility |
| **C. XP-Only (No FOMO Penalty)** | No visual penalty (or only disables tip bonuses at 0% FOMO) | Tests whether escalating economic pressure alone is enough to pull players onto the phone |

---

## 4. Progression: Level-Up Powerups (Run) vs. Garage Shop (Meta)

To give the roguelike loop both run-to-run variety and long-term progression, **run powerups** and **permanent meta-upgrades** must be cleanly separated in strength and purpose.

### 4.1 Level-Up Powerups ("Algorithm Perks" — Current Run Only)
* **When Drafted:** **Immediately upon reaching a Level-Up** mid-drive.
* **Selection UX Flow:**
  1. XP bar reaches 100% → brief audio-visual flash + smooth pause (`Time.timeScale = 0f`).
  2. **3 random perk cards** appear (selectable via mouse click or keyboard `1 / 2 / 3` or `A / D + Enter`).
  3. After selecting a card, gameplay resumes with a brief **0.5–0.8 s smooth time-scale ramp** (`0.2 → 1.0`) so the player does not immediately slam into nearby traffic or a `ForkCrashBarrier`.
* **Reset:** All Level-Up Powerups are cleared on `RunGameOver`.

#### Data-Driven Rarity, Drop Chances & Upgradeable Perks
To keep balancing effortless and allow adding new tiers or tuning individual perks without editing code:
* **Extensible Rarity Assets (`PerkRarityDefinition`):** Rarities are defined as data assets (starting with **Common**, **Rare**, **Epic**, and easily extensible with new tiers like *Legendary* or *Mythic*). Each rarity defines:
  * **Drop Chance / Weight** (e.g., Common `60%`, Rare `30%`, Epic `10%`),
  * **Display Name & UI Color / Frame** for instant visual distinction on draft cards.
* **Per-Perk Max Level & Value Scaling (`RoguelikePerkDefinition`):** Every perk asset independently configures:
  * Assigned **Rarity**,
  * **Max Level** (`maxLevel`, e.g., `1`, `2`, `3`, or higher per perk),
  * **Per-Level Increments / Value Curve** (`baseValue + stepPerLevel` or an explicit `levelValues[]` array) so designers can tune exact numbers for each rank in the Inspector.
* **Upgrade Drafting Rule:** If a perk has `currentLevel < maxLevel`, it can appear again in the 1-of-3 draft labeled as an upgrade (`Lv 1 → Lv 2`). Once a perk reaches `maxLevel`, it is excluded from the draft pool for the remainder of the run. If a rolled rarity has fewer eligible perks remaining, the roller cleanly falls back to another eligible tier.

#### Balanced MVP Perk Roster (5 Common / 5 Rare / 5 Epic):

**Common (5× — situational utility & modest stackable stats)**
* **Peripheral GPS** *(Default Max Lv 1)*: Keeps a compact turn arrow and distance from `DashboardNavigationSource` visible on the screen edge while holding the phone.
* **Rain-X Windshield** *(Default Max Lv 1)*: Clears rain visibility occlusion from `WeatherManager` and grants a `+15%` bad-weather delivery tip.
* **No-Penalty Reroute** *(Default Max Lv 1)*: Taking a wrong turn (*Recalculating* in `RouteController`) incurs `0 €` fine instead of `-5 €`.
* **Heavy Foot** *(Default Max Lv 3)*: `+8%` top speed and acceleration per level (`+8% / +16% / +24%`).
* **Reinforced Frame** *(Default Max Lv 3)*: Immediately heals `+20 HP` and increases Max HP by `+15` per level.

**Rare (5× — core build synergies, cash generation & protection)**
* **Fast-Forward Algorithm** *(Default Max Lv 3)*: Reels finish `20%` faster per level (`-20% / -35% / -50%` configurable per rank).
* **Monetized Brainrot** *(Default Max Lv 3)*: Every completed reel immediately adds `+0.50 €` per level (`+0.50 € / +1.00 € / +1.50 €`) to shift earnings.
* **Post-Reel Adrenaline** *(Default Max Lv 2)*: Triggers strictly upon **finishing a full reel** (`OnReelCompleted`, preventing tap-spam exploits) — grants `4 s` (`6 s` at Lv 2) of `+20%` speed boost and slows the delivery countdown timer.
* **Bumper Armor** *(Default Max Lv 2, migrated from Garage Shop)*: Absorbs `1` collision per delivery (`2` at Lv 2) with zero HP damage and zero speed penalty.
* **Thermal Hot-Bag** *(Default Max Lv 2)*: Grants `+30%` (`+50%` at Lv 2) `Time Tip` for fast deliveries, but every collision deducts an extra `-2 €` fine for spilled food.

**Epic (5× — major rule-breakers & build centerpieces)**
* **Picture-in-Picture (PiP)** *(Default Max Lv 1)*: Shrinks and moves the phone into a translucent corner window while scrolling — near-full center-road visibility (replaces the old Phone Mount).
* **Algorithm Overdrive** *(Default Max Lv 1)*: Doomscroll Streak scales faster (`1.0× → 1.5× → 2.0× → 3.0× XP`) and adds a `1.5 s` grace window when lowering the phone so brief obstacle dodges do not reset the streak.
* **Cone Crusher** *(Default Max Lv 1)*: Non-traffic road obstacles (cones, trash, light barricades) shatter harmlessly on impact with zero damage and zero slowdown *(traffic vehicles still deal damage)*.
* **Tax Write-Off** *(Default Max Lv 2)*: Reduces tonight's mandatory `DailyBills` by `25%` (`40%` at Lv 2).
* **VIP Express** *(Default Max Lv 1)*: Completing a delivery with `> 35%` time remaining doubles the `Time Tip` and grants an instant XP burst equal to 1 full reel.

---

### 4.2 Doom Garage (`ShopApp` — Permanent Meta-Upgrades)
Permanent upgrades persist across runs even after losing, so they **must not be broken**. To keep the progression rules crystal clear, **consumables are removed** — `Doom Garage` contains **exclusively permanent stat upgrades and cosmetics** (all run-temporary powers live in Level-Up Perks).

* **Removed from Doom Garage:**
  * `BumperArmor` → migrated to Rare Level-Up Perks.
  * `PhoneMount` → retired completely (superseded by the `Picture-in-Picture` Epic perk).
  * `EnergyShot` (and single-shift consumables) → removed to keep the two-tier split clean (`Garage = Permanent Meta`, `Reels XP = Run Perks`).
* **Permanent Garage Shop Lineup:**
  * **Modest Stat Meta-Upgrades (e.g., Tier 1–3, small increments):**
    * *Engine Tune:* `+5%` top speed per tier.
    * *Sport Suspension:* `+8%` steering responsiveness / reduced body roll.
    * *Reinforced Chassis:* `+10` Max HP per tier.
    * *Focus Training:* `-8%` FOMO drain rate per tier *(if FOMO stays enabled)*.
  * **Cosmetics:** `CoconutFreshener`, `RacingStripes`, and other cockpit decorations.

---

### 4.3 Shop Economy: Single Currency (Current) vs. Dual Currency (Future Option)

#### Current Model — Single Currency (`€`):
* `ShopApp` unlocks **only during `DaySummary` after `ShiftManager.EndShift()` has already deducted mandatory `DailyBills`**.
* This creates a built-in safeguard: the player **cannot** accidentally spend tonight's rent money in the shop.
* Any remaining balance in `DaySummary` is pure surplus. The player chooses between two strategies:
  1. Spend surplus cash on a permanent meta-upgrade for future runs (starting tomorrow with a thinner financial buffer), or
  2. Save the cash as a safety cushion for tomorrow's higher bills and potential crash penalties.
* *UI Detail:* Display a clear preview in `ShopApp`: `Remaining after purchase: €XX (Tomorrow's bills: €YY)`.

#### Future Alternative — Dual Currency (Clean Isolation):
If playtesting shows that spending run cash on permanent upgrades makes run balance too volatile:
* **Currency 1 — Run Cash (`€`):** Used strictly within a single run (daily bills, towing penalties, repairs). Resets to `initialBalance` on Game Over.
* **Currency 2 — Meta Currency (e.g., *Courier Stars / Tip Jar*):** Earned per survived day, completed quota, or at run end, and spent exclusively on permanent `Doom Garage` unlocks so meta-shopping never risks tomorrow's rent.

---

## 5. Day Rules, Overtime Cap, Debt & Run-Over Condition

### 5.1 Simple Overtime Ride Cap (`+2`)
To prevent players from farming infinite money and XP in Day 1 Overtime:
* Each day defines a required quota (`DailyQuota`, e.g., 3 on Day 1) plus a **hard Overtime cap of `+2` extra deliveries**.
* **Daily Flow Rule:**
  * Meeting `DailyQuota` unlocks Overtime (`+25%` tip bonus), allowing the player to either clock out manually (*Clock Out*) or take additional orders.
  * Completing **`DailyQuota + 2`** orders **automatically ends the shift** (`EndShift()`) and transitions to end-of-day settlement.

### 5.2 Intra-Day Debt (`Wallet` Can Go Negative)
* Failure penalties from [`DeliveryPenaltyManager.cs`](../Assets/_Game/Scripts/Economy/Rewards/DeliveryPenaltyManager.cs) (crashes / timeouts) must be able to push the wallet **below `0 €` into negative debt**.
* Failing an order therefore does not end the run mid-day — the player keeps a chance to recover the debt with the remaining deliveries (including Overtime) before shift settlement.

### 5.3 End-of-Day Run Loss (Bankruptcy)
* **When Loss Is Checked:** At the end of the working day (`ShiftManager.EndShift()`), when mandatory `DailyBills` are settled.
* **Formula:**
  $$\text{Post-Bills Balance} = \text{WalletBalance} - \text{DailyBills}$$
* **If `Post-Bills Balance < 0` (unable to pay daily bills or still in debt):**
  * Instead of entering `DaySummary` to continue, the game transitions to **`GameState.RunGameOver` (Bankrupt / Vehicle Repossessed)**.
  * Displays the final run summary screen: days survived, total deliveries, level reached, perks collected, and a **Start New Run (Day 1)** button.
* **Reset on `RunGameOver`:**
  * `ShiftManager`: `CurrentDay = 1`, daily counters = `0`.
  * `WalletManager`: balance reset to `initialBalance` (`50 €`).
  * `RunProgression` (XP, Level, active Level-Up Powerups): reset to Level 1 / no perks.
* **Persisted Across Runs:**
  * Permanent upgrades and cosmetics in `UpgradeManager` (`Doom Garage`).
  * Career statistics / Highscores (highest day reached, career deliveries).

---

## 6. Updated State Machine Flow

```mermaid
stateDiagram-v2
    [*] --> DayBriefing : New Run / New Day
    DayBriefing --> OrderSelection : Clock In
    OrderSelection --> DeliveryActive : Accept Order

    state DeliveryActive {
        [*] --> Driving
        Driving --> LevelUpDraft : XP = 100% (Pause, pick 1 of 3 perks)
        LevelUpDraft --> Driving : Resume (0.6s time-scale ramp)
    }

    DeliveryActive --> DeliveryCompleted : Destination Reached
    DeliveryActive --> DeliveryFailed : 0 HP / Time Expired (Penalty -> debt allowed)

    DeliveryCompleted --> OrderSelection : Under Ride Cap (Quota + 2)
    DeliveryCompleted --> EndOfShiftCheck : Cap Reached (Quota + 2) / Clock Out
    DeliveryFailed --> OrderSelection : Return to Car (attempt to recover debt)

    EndOfShiftCheck --> DaySummary : Wallet >= DailyBills (Bills paid, Shop open)
    EndOfShiftCheck --> RunGameOver : Wallet < DailyBills (Bankrupt)

    DaySummary --> DayBriefing : Next Day (CurrentDay + 1, higher quota & bills)
    RunGameOver --> DayBriefing : New Run (Reset Day, Wallet, XP & Perks)
```

---

## 7. Architectural Impact (`AGENTS.md` Compliance)

To preserve Strict Separation of Concerns (SoC) and EditMode testability:

1. **New Pure C# Domain Classes (no `MonoBehaviour`, covered by EditMode tests):**
   * `RunProgressionState` / `ExperienceCalculator`: XP curve math, level-ups, active run perk level tracking (`Dictionary<PerkType, int>`), rarity-weighted 1-of-3 drafting, and `DoomscrollStreak` multiplier.
   * `PerkRarityDefinition` & `RoguelikePerkDefinition` (`ScriptableObject` assets under `Assets/_Game/Data/Perks/`): extensible rarity tiers (drop chance/weight, color) and per-perk configurable `maxLevel` + per-level value increments/arrays.
2. **Updates to Existing Systems:**
   * **`ReelsManager.cs`:** Decouple reel completion timer from automatic clip resets in `SetActive(true)` — pause state when the phone is lowered, and emit `OnReelCompleted(bool withoutInterruption)` for XP and Streak updates.
   * **`WalletManager.cs`:** Add a debt-capable deduction method for mandatory fines/towing (`DeductFundsAllowDebt(float amount)`) and `ResetRunWallet()` for `RunGameOver`.
   * **`ShiftManager.cs`:** Add `maxOvertimeDeliveries = 2` (`DailyQuota + 2` cap), auto-trigger `EndShift()` on cap, check solvency (`Wallet >= DailyBills`) in `EndShift()`, and add `ResetRun()` back to Day 1.
   * **`UpgradeManager.cs` & `UpgradeType.cs`:** Remove permanent `BumperArmor`, `PhoneMount`, and consumables (`EnergyShot`), keeping strictly modest permanent stat meta-upgrades and cosmetics.
   * **`GameState.cs` & `GameManager.cs`:** Add `RunGameOver` state, `OnRunGameOver` event, and route failed end-of-shift solvency checks from `ShiftManager.EndShift()`.
   * **`LevelUpDraftUI`:** Dedicated UI component listening to `OnLevelUpTriggered` that pauses time, presents 3 random perks with keyboard & mouse support, and runs a brief smooth `Time.timeScale` ramp on resume.
