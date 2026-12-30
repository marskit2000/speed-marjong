# AGENTS.md — Speed Mahjong (`速雀`) Project Memory & Handoff

This file preserves the project's design decisions, architecture rules, and future roadmap across machines (Windows PC ↔ Mac mini) and new agent sessions.

---

## 1. User Working Preferences
- **Be candid and skeptical**: When discussing game mechanics, balance, or architecture, proactively point out caveats, edge cases, and downsides—do not just praise ideas.
- **Ask before implementing when unclear**: Confirm ambiguous requirements (rules, UX, architecture choices) before writing code.
- **Keep communication direct**: Avoid unnecessary apologies.

---

## 2. Game Design & Current v1 Ruleset
**Goal**: A genuinely strategic mini Hong Kong Mahjong game that strictly keeps **4 tiles in hand** (winning on the **5th tile** with **1 Meld + 1 Pair**), targeted at **9:16 portrait mobile** play and future **Unity** implementation.

### Why the Rules Are Tuned This Way
- Initial prototype used **1 suit (64 tiles)**, which playtested as too simple and fast (~11.5 draws/round).
- Upgraded to **2 suits (100 tiles)** to restore real suit selection, **Half Flush (`混一色`)**, deeper hand-reading, and longer rounds (~18–19 draws/round, ~30–34% self-draws, ~3.9 avg faan in 200-round bot simulations).

### Locked-In v1 Rules (100 Tiles)
- **Deck (100 tiles, 25 kinds × 4)**:
  - `1–9` Bamboo (`索子`, 36)
  - `1–9` Dots (`筒子`, 36)
  - `East / South / West / North` Winds (16)
  - `Red / Green / White` Dragons (12)
  - No Flowers, no Kongs (`槓`).
- **Deal & Wall**:
  - 4 tiles dealt to each of 4 seats (16), 8-tile Dead Wall (1st tile flipped face-up as **Bonus Tile `寶牌`**), **76-tile Live Wall**.
- **Pre-Turn 1-Tile Swap (`開局換牌`)**:
  - After revealing the Bonus Tile and **before** East draws the 5th tile, all 4 players simultaneously pass 1 tile (`Left → Across → Right`, rotating by round).
- **Winning Condition**:
  - **1 Meld** (same-suit Chow `上` or Pung `碰`) + **1 Pair** = 5 tiles.
  - **Minimum 2 Real Faan** (Bonus Tiles do **not** count toward the 2-faan minimum).
  - **Maximum 8 Faan** cap.
- **Defense & Claims**:
  - Priority: **Win (`食糊`) > Pung (`碰`) > Chow (`上`, next seat only)**. Multiple wins resolve counter-clockwise (`截糊`).
  - **Own-Discard Furiten (`振聽`)**: Cannot win off a discard if any of your valid discard-winning tiles is in your own discard pile (Self-Draw still allowed).
  - **Pass-Lock (`過水`)**: Passing a legal Win locks discard wins until your next draw/turn.
  - **Discarder-Pays-All (`全銃`)**; **Self-Draw (`自摸`)** has all 3 opponents pay half the base score each (`1.5×` total).
  - **Exhaustive Draw (`流局`)**: Each non-ready player pays **1 pt** to each ready (`叫糊`) player; Dealer stays (`連莊`).
- **Faan Table (Cap 8)**:
  - Triplet Hand (`對對糊`): **+1**
  - Composition *(mutually exclusive — highest only)*:
    - Half Flush (`混一色`, 1 suit + honors): **+1**
    - Full Flush (`清一色`, 1 suit only): **+3**
    - Mixed Terminals (`花幺九`, 1/9/honors): **+3**
    - All Honors (`字一色`): **+5**
    - Pure Terminals (`清幺九`, 1s & 9s only): **+5**
  - Honor Melds (Pung only): Dragon (`中/發/白`) **+1**, Seat Wind (`門風`, symmetrical — no Round Wind) **+1**
  - Conditions: Fully Concealed (`門前清`) **+1**, Self-Draw (`自摸`) **+1**, Last Tile (`海底撈月`) **+1**
  - Bonus Tile (`寶牌`): **+1 per copy** *(counted only after reaching ≥2 real faan)*
- **Payout Table (Zero-Sum, Starting Score = 100)**:
  - Faan `2→4`, `3→6`, `4→10`, `5→14`, `6→18`, `7→24`, `8→30` (Discard Win)
  - Self-Draw per opponent: `2, 3, 5, 7, 9, 12, 15`

---

## 3. Repository Architecture & Parity Rules
```text
UnityScripts/
├── Core/                      # Pure C# (ZERO UnityEngine dependencies; C# 5+ & Unity 2021/6 compatible)
│   ├── Tile.cs                # TileSuit, TileKind (0..24), 100-tile deck, bilingual catalog
│   ├── GameConfig.cs          # [Serializable] ruleset & payout config
│   ├── GameState.cs           # PlayerState, Meld, HandEvaluation, ClaimOption, RoundResult
│   ├── ScoringEngine.cs       # Hand evaluation, 2-faan min, Furiten, Ready waits
│   ├── BotAI.cs               # Heuristic AI (swap, meld calls, 2-suit synergy, Furiten-safe defense)
│   └── GameController.cs      # Deterministic event-driven state machine
└── Unity/
    ├── ISpeedMahjongView.cs   # View interface for future Unity UI Toolkit / Canvas
    └── SpeedMahjongManager.cs # MonoBehaviour wrapper with Inspector config & bot coroutine pacing

WebUI/                         # Standalone 9:16 portrait mobile WebUI (opens directly via file://)
├── index.html                 # 9:16 stage + native <dialog> modals (Result, Rules, Log)
├── styles.css                 # Jade felt table, 3D ivory tiles, responsive container-query layout
└── js/
    ├── engine.js              # 1:1 JS mirror of UnityScripts/Core/
    ├── tiles-svg.js           # Custom vector SVG art for all 25 tile kinds + tile back
    └── app.js                 # UI controller (1 Human vs 3 Bots, Peek 透視, Control-All 四家, wait preview)
```

### Mandatory Engineering Rules
1. **Maintain C# ↔ JS 1:1 Parity**: Any change to rules, deck, scoring, or AI must be applied to **both** `UnityScripts/Core/` and `WebUI/js/engine.js`.
2. **Verify Zero-Sum & Rules**: After engine edits, run unit assertions (cross-suit Chow rejection, 2-faan min, bonus tile exclusion, Furiten) and a 200-round bot simulation confirming total score across all 4 players remains `400`.
3. **Keep `UnityScripts/Core/` Pure C#**: Never add `UnityEngine` references inside `Core/`; enforced at compile time via `SpeedMahjong.Core.asmdef` (`noEngineReferences: true`). Keep all Unity APIs isolated in `UnityScripts/Unity/`.
4. **Parallel Core vs. Unity Frontend Contract**:
   - `UnityProject/` mounts `UnityScripts/` live as a local UPM package (`com.speedmahjong.core`, via `"file:../../UnityScripts"`). Never duplicate `UnityScripts/` into `UnityProject/Assets/`.
   - Rule/logic/AI work owns `UnityScripts/Core/` + `WebUI/`; Unity frontend work owns `UnityProject/` (and Unity presentation scripts).
   - Avoid renaming or removing existing public types, properties, methods, or events in `UnityScripts/Core/`; prefer additive changes, and note any new `TileKind`, `GamePhase`, or `ClaimActionType` here so the Unity UI stays in sync.

---

## 4. Planned Future Roadmap (Deferred — Build Only When Requested)
1. **Current Priority**: More playtesting in `WebUI/index.html` and fixing gameplay/UX issues before adding networking.
2. **Online Multiplayer (Planned Later)**:
   - Must be **server-authoritative** with per-seat filtered state snapshots (never send opponent hands or live wall order to clients).
   - **Recommended Prototype (Option 1)**: Node.js server reusing `WebUI/js/engine.js` over **standard WebSockets (`ws`) + plain JSON** (avoid Socket.IO so the exact wire protocol works natively with C# / Unity later).
   - **Migration Paths**:
     - **Option 2 (Best long-term for Unity + Web crossplay)**: Thin C# ASP.NET Core WebSocket room manager wrapping `UnityScripts/Core/GameController.cs` using the identical JSON protocol (zero client changes).
     - **Option 3 (Unity-only)**: Unity NGO + Lobby/Relay or Photon (keeps 100% of `UnityScripts/Core/`, rewrites the small ~6-command transport layer).
   - **Required online features**: Turn/claim countdown timers with auto-pass/auto-discard, disconnect/reconnect tokens with temporary Bot takeover, and Bot seat-filling for 1–3 human rooms.
   - **Hosting shortlist**: **Fly.io** or **Railway** (single stateful container in Hong Kong `hkg` / Singapore `sin`, ~\$0–\$5/mo for playtesting) or **Cloudflare Workers + Durable Objects** (JS serverless rooms); add PostgreSQL + Redis when scaling.
3. **Multilingual Switcher (Deferred)**:
   - Currently `WebUI` displays hardcoded mixed HK Traditional Chinese + English labels with no toggle.
   - Future enhancement: add a language toggle (`繁體中文 (HK)` / `English` / `Bilingual`) in WebUI + a matching `Localization.cs` in `UnityScripts/Core/`.
4. **Unity Client Build (Future)**:
   - Import `UnityScripts/` into `Assets/Scripts/SpeedMahjong/`, set up a 9:16 portrait scene (`1080 × 1920`), attach `SpeedMahjongManager`, and implement `ISpeedMahjongView`.
