# 速雀 Speed Mahjong — 4-Tile Strategic HK Mini-Mahjong

A Unity-ready C# game engine paired with a standalone **9:16 mobile portrait WebUI prototype** for **Strategic 4-Tile (5-Tile Win) 100-Tile (2 Suits + 7 Honors) Hong Kong Mahjong**.

---

## Project Structure

```text
SpeedMarjong/
├── README.md
├── UnityScripts/                  # Drop straight into Unity: Assets/Scripts/SpeedMahjong/
│   ├── Core/                      # Pure C# (zero UnityEngine dependencies)
│   │   ├── Tile.cs                # 100-tile deck (1-9 Bamboo + 1-9 Dots + 4 Winds + 3 Dragons) & bilingual catalog
│   │   ├── GameConfig.cs          # Tunable ruleset parameters & payout table (Unity [Serializable])
│   │   ├── GameState.cs           # PlayerState, Meld, HandEvaluation, ClaimOption, RoundResult DTOs
│   │   ├── ScoringEngine.cs       # 1-meld + 1-pair evaluator, 2-faan min, Furiten & Ready (叫糊) checks
│   │   ├── BotAI.cs               # Strategic AI (swap selection, meld calls, Furiten-safe defense)
│   │   └── GameController.cs      # Deterministic event-driven game loop & state machine
│   └── Unity/                     # Ready-to-use Unity MonoBehaviour bridge
│       ├── ISpeedMahjongView.cs   # Clean View interface for Canvas / UI Toolkit scenes
│       └── SpeedMahjongManager.cs # MonoBehaviour wrapper with Inspector config, UnityEvents & bot pacing
└── WebUI/                         # Standalone 9:16 portrait mobile WebUI (no build step needed)
    ├── index.html                 # Open directly in any browser to playtest
    ├── styles.css                 # 9:16 mobile portrait layout, jade felt table, 3D ivory tiles, dialogs
    └── js/
        ├── engine.js              # 1:1 JS mirror of UnityScripts/Core/
        ├── tiles-svg.js           # Crisp vector SVG artwork for all 25 tile types + tile back
        └── app.js                 # UI controller (Human vs 3 Bots, Peek 透視, Control-All 四家, Rules & Log)
```

---

## Quick Start — Playtest the 9:16 WebUI Now

1. Double-click `WebUI/index.html` in your browser (works directly over `file://`, no server or build step needed).
2. On desktop, it frames a **9:16 mobile portrait stage**; on a phone screen (or browser DevTools mobile emulation), it fills the screen edge-to-edge.
3. **Controls**:
   - **Tap a tile once** to select & preview waits/Furiten warnings; **tap it again** (or click the action button) to Swap or Discard.
   - **透視 (Peek)**: Reveal all 3 bot hands face-up.
   - **四家 (Control All)**: Pause bot auto-play and manually drive all 4 seats from the bottom dock to test edge cases.
   - **`?` (Rules)**: Bilingual rules, Faan table, and Payout table.
   - **`記錄 Log`**: Inspect the live move log or manually step a bot turn.

---

## Moving into Unity Later

1. Copy the entire `UnityScripts/` folder into your Unity project under `Assets/Scripts/SpeedMahjong/`.
2. Create an empty GameObject (e.g., `GameManager`) in your **9:16 portrait scene** (e.g., Canvas Scaler `1080 × 1920`, Match Width or Height = `0.5`) and attach `SpeedMahjongManager`.
3. Tweak `Config` (starting score, minimum/maximum faan, swap toggle, Furiten toggle, payout array) and `BotThinkDelaySeconds` directly in the Unity Inspector.
4. Implement `ISpeedMahjongView` on your Unity UI controller and register it in `Start()` via `manager.RegisterView(this)`:
   - Call `manager.SubmitSwapTile(seat, tileId)` during `GamePhase.PreTurnSwap`
   - Call `manager.DiscardTile(seat, tileId)` or `manager.DeclareSelfDrawWin(seat)` during `GamePhase.PlayerTurn`
   - Call `manager.SubmitClaim(seat, option)` during `GamePhase.ClaimWindow`
   - Call `manager.StartNextRound()` after showing your settlement UI in `OnRoundEnded(RoundResult)`

> All game rules live in `UnityScripts/Core/` with **zero `UnityEngine` references**, so you can unit-test rules in NUnit / Unity Test Framework independently of your scene or UI.

---

## Rules Summary (100-Tile 2-Suit Strategic 4-Tile Mahjong)

- **Deck (100 tiles)**: `1–9` Bamboo (36) + `1–9` Dots (36) + `East/South/West/North` (16) + `Red/Green/White` Dragons (12).
- **Deal & Clock**: 4 tiles per player (16), 8-tile Dead Wall (1 flipped **Bonus Tile `寶牌`** + 7 unseen), **76-tile Live Wall**.
- **Pre-Turn 1-Tile Swap (`開局換牌`)**: After seeing the Bonus Tile, all 4 players simultaneously pass 1 tile (`Left → Across → Right`, rotating by round), then East draws the 5th tile.
- **Win Goal**: **1 Meld (same-suit Chow or Pung) + 1 Pair = 5 tiles** (no Kongs), with **≥ 2 Real Faan** (excluding Bonus Tiles).
- **Defense**: Own-Discard **Furiten (`振聽`)** + **Pass-Lock (`過水`)** + **Discarder-Pays-All (`全銃`)**.
- **Faan (Max 8)**:
  - Triplet Hand (`對對糊`) **+1**
  - Composition *(highest only)*: Half Flush (`混一色`, 1 suit + honors) **+1**, Full Flush (`清一色`, 1 suit only) **+3**, Mixed Terminals (`花幺九`) **+3**, All Honors (`字一色`) **+5**, Pure Terminals (`清幺九`) **+5**
  - Dragon Pung (`三元牌`) **+1**, Seat Wind Pung (`門風`) **+1**
  - Fully Concealed (`門前清`) **+1**, Self-Draw (`自摸`) **+1**, Last Tile (`海底撈月`) **+1**
  - Bonus Tile (`寶牌`) **+1 each** *(counted only after reaching ≥ 2 real faan)*
- **Payouts (Zero-Sum)**:
  - Faan `2 → 4`, `3 → 6`, `4 → 10`, `5 → 14`, `6 → 18`, `7 → 24`, `8 → 30` (Discard Win).
  - Self-Draw (`自摸`): Each of the 3 opponents pays half (`2, 3, 5, 7, 9, 12, 15`), winner collects `1.5×`.
  - Exhaustive Draw (`流局`): Each non-ready player pays **1 pt** to each ready player (`叫糊`).
