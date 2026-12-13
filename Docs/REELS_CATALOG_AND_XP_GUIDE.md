# DoomDriver – Reels Catalog, Dynamic Duration & Risk-Reward XP Guide

> **Branch:** `feature/reels_catalog_and_series`  
> **Target Audience:** Developers & AI Agents working on DoomTok (`Dev 2` / `Dev 3` / `Dev 4`).  
> **Related Docs:** [`ROGUELIKE_REELS_PROGRESSION_DESIGN.md`](./ROGUELIKE_REELS_PROGRESSION_DESIGN.md) | [`Sprint_03_Roguelike_Reels_and_Progression.md`](./Sprints/Sprint_03_Roguelike_Reels_and_Progression.md)

---

## 1. Overview & Goals

DoomTok reels evolved from a fixed `5s` clip array into a **data-driven `ScriptableObject` catalog** where every video uses its real duration, filters cleanly by order difficulty, avoids repetitive playback via a Shuffle Bag, and rewards watching longer clips with scaled Risk-Reward XP.

### Current Video Library (`Assets/_Game/Reels/`)
* **10× Short Reels (`short_1.webm` .. `short_10.webm`):** ~4 s clips, eligible on all orders (`Easy`, `Medium`, `Hard`).
* **5× Medium Reels (`medium_1.webm` .. `medium_5.webm`):** ~8 s clips, eligible on all orders (`Easy`, `Medium`, `Hard`), granting a **1.25×** length-tier XP bonus.
* All clips use **WebM (VP8 + Vorbis)** at `540×960` (`9:16`) tracked via Git LFS (~8.9 MB total).

---

## 2. Architecture & Files

| File | Responsibility |
| :--- | :--- |
| `Assets/_Game/Scripts/Phone/System/ReelDefinition.cs` | `ScriptableObject` storing `VideoClip`, optional `AudioClip`, `MinOrderDifficulty`, `EffectiveDuration` (`videoClip.length`), `XpMultiplier`, and optional `SeriesId`/`PartIndex`. |
| `Assets/_Game/Scripts/Phone/System/ReelCatalog.cs` | Central `ScriptableObject` list of `ReelDefinition` assets (`Assets/_Game/Data/Reels/MainReelCatalog.asset`). |
| `Assets/_Game/Scripts/Phone/System/ReelCatalogSelector.cs` | Pure C# selector: difficulty filtering, Fisher-Yates **Shuffle Bag** (no repeats until full cycle), and optional 70% series chaining. |
| `Assets/_Game/Scripts/Phone/System/ReelXpCalculator.cs` | Pure C# XP math: `duration * baseXpPerSecond * lengthTier * clipMultiplier * streakMultiplier` (+ optional 50% series completion bonus). |
| `Assets/_Game/Scripts/Phone/System/ReelMediaPlayer.cs` | Loads from `MainReelCatalog` (falls back to legacy arrays if unassigned), runs `Prepare()` before `Play()`, supports embedded or fallback audio, and scales `playbackSpeed`. |
| `Assets/_Game/Scripts/Phone/System/ReelsManager.cs` | Syncs `ReelPlaybackTracker` duration to the active clip, exposes `SetDurationScale()`, and emits `OnReelCompleted`, `OnReelCompletedDetailed`, and `OnClipChanged`. |
| `Assets/_Game/Scripts/Phone/System/ReelProgressBarUI.cs` | Displays progress `[0..1]`, tints boosted reels gold/amber, and updates optional `tierBadgeText` (e.g. `8s • x1.25 XP`). |
| `Assets/_Game/Scripts/Phone/System/StreakPopupUI.cs` | Displays floating `+XX XP` / `+XX XP (x1.5!)` popups on completion via `OnReelCompletedDetailed`. |
| `Assets/_Game/Scripts/Editor/ReelCatalogSetupTool.cs` | One-click Editor generator scanning `Assets/_Game/Reels/`. |
| `Assets/_Game/Scripts/Editor/Tests/ReelCatalogAndXpTests.cs` | EditMode unit tests for `ReelXpCalculator` and `ReelCatalogSelector`. |

---

## 3. Length-Tier XP Formula (`ReelXpCalculator`)

```text
FinalXp = Round(Duration * BaseXpPerSecond * LengthTierMultiplier * ClipXpMultiplier * StreakMultiplier + SeriesBonus)
```

| Clip Duration | Tier Multiplier | Base Example (`5 XP/s`, `x1.0` Streak) | At `x2.0` Streak |
| :--- | :--- | :--- | :--- |
| `< 7 s` (`short_*`) | **1.0×** | **20 XP** (4 s) | **40 XP** |
| `7 s – 11.9 s` (`medium_*`) | **1.25×** | **50 XP** (8 s) | **100 XP** |
| `12 s – 19.9 s` | **1.5×** | **112 XP** (15 s) | **225 XP** |
| `20 s+` | **1.8×** | **180 XP** (20 s) | **360 XP** |

`5 XP/s` is tuned against the run XP curve (50 XP for Lv 1 → 2, +25 XP per further level): one medium reel ≈ one early level,
about the same pace as the old flat 25 XP per reel, but longer and streaked reels now pay more.

---

## 4. Integration Contract for Dev 3 & Dev 4

* **Dev 3 (`RunProgressionManager`):**
  * Subscribes to **`ReelsManager.OnReelCompletedDetailed(ReelCompletionResult result)`** and awards exactly `result.FinalXp`, the same number the completion popup (`StreakPopupUI`) shows.
  * `baseReelXp` (25) is only used for XP bursts such as *VIP Express* (`GrantReelXpBurst`).
* **Dev 4 (*Fast-Forward Algorithm* perk):**
  * Call **`ReelsManager.SetDurationScale(0.8f)`** (e.g. `0.8f / 0.65f / 0.5f`). This proportionally speeds up both the completion timer and `VideoPlayer.playbackSpeed` for any clip length.

---

## 5. Adding New Reels & Audio Normalization

### Adding New Videos in Unity
1. Place `.webm` files (`540×960`, VP8 + Vorbis) into `Assets/_Game/Reels/`.
   * Naming prefixes: `short_*` / `medium_*` (all orders), `long_*` / `hard_*` (`Hard` orders only), or `series_<name>_p<N>` (chains parts with 70% probability).
2. In Unity Editor, run **`Tools → DoomDriver → Reels → Build Reel Catalog From Folder`**.
3. Save the scene (`Ctrl + S`).

### Normalizing Audio Volume (`loudnorm` via FFmpeg)
AI-generated clips often vary in loudness. To normalize all `.webm` clips in `Assets/_Game/Reels/` to a consistent `-16 LUFS` broadcast level (requires `ffmpeg` in `PATH`, e.g. `winget install Gyan.FFmpeg`):

```powershell
Get-ChildItem "Assets\_Game\Reels\*.webm" | ForEach-Object {
    $tmp = $_.FullName + ".norm.webm"
    ffmpeg -i $_.FullName -c:v copy -af "loudnorm=I=-16:TP=-1.5:LRA=11" -c:a libvorbis -q:a 4 -y $tmp
    if ($LASTEXITCODE -eq 0) {
        Move-Item -Force $tmp $_.FullName
    }
}
```
*(Because `-c:v copy` is used, video frames are not re-encoded and `.meta` GUIDs remain untouched.)*
