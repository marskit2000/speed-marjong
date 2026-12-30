using System;
using System.Collections.Generic;

namespace SpeedMahjong.Core
{
    /// <summary>
    /// Pure C# deterministic controller for Strategic 4-Tile Speed Mahjong.
    /// Zero UnityEngine dependencies — drive it from Unity MonoBehaviours, unit tests, or servers.
    /// </summary>
    public class GameController
    {
        public GameConfig Config { get; private set; }
        public PlayerState[] Players { get; private set; }
        public GamePhase Phase { get; private set; }
        public int RoundNumber { get; private set; }
        public int DealerSeat { get; private set; }
        public int CurrentSeat { get; private set; }
        public SwapDirection CurrentSwapDirection { get; private set; }
        public Tile BonusTile { get; private set; }
        public TileKind BonusTileKind { get { return BonusTile.Kind; } }
        public PendingDiscardInfo PendingDiscard { get; private set; }
        public RoundResult LastRoundResult { get; private set; }
        public List<string> ActionLog { get; private set; }

        public int LiveWallCount { get { return _liveWall.Count; } }
        public int DeadWallCount { get { return _deadWall.Count; } }

        // Events for Unity UI / Views
        public event Action<GameController> OnStateChanged;
        public event Action<SwapDirection> OnSwapCompleted;
        public event Action<int, Tile> OnTileDiscarded;
        public event Action<int, Meld> OnMeldClaimed;
        public event Action<RoundResult> OnRoundEnded;

        private List<Tile> _liveWall;
        private List<Tile> _deadWall;
        private Random _rng;

        public GameController(GameConfig config, int? seed = null)
        {
            Config = config ?? new GameConfig();
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            _liveWall = new List<Tile>();
            _deadWall = new List<Tile>();
            ActionLog = new List<string>();
            Players = new PlayerState[4];
            Phase = GamePhase.Idle;
        }

        public void StartNewMatch(string[] playerNames = null, bool[] isBotFlags = null)
        {
            string[] names = playerNames ?? new string[] { "You 你", "Bot Right", "Bot Top", "Bot Left" };
            bool[] bots = isBotFlags ?? new bool[] { false, true, true, true };

            for (int i = 0; i < 4; i++)
            {
                Players[i] = new PlayerState(i, names[i], bots[i], Config.StartingScore);
            }

            RoundNumber = 0;
            DealerSeat = 0;
            LastRoundResult = null;
            StartNextRound();
        }

        public void StartNextRound()
        {
            if (RoundNumber > 0 && LastRoundResult != null && !LastRoundResult.DealerContinues)
            {
                DealerSeat = (DealerSeat + 1) % 4;
            }

            RoundNumber++;
            LastRoundResult = null;
            PendingDiscard = null;
            ActionLog.Clear();

            // Assign rotating seat winds based on DealerSeat (Dealer = East)
            for (int i = 0; i < 4; i++)
            {
                SeatWind wind = (SeatWind)((i - DealerSeat + 4) % 4);
                Players[i].ResetForRound(wind);
            }

            // Build & Fisher-Yates shuffle 64-tile deck
            List<Tile> deck = TileCatalog.CreateStandardDeck();
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                Tile tmp = deck[i];
                deck[i] = deck[j];
                deck[j] = tmp;
            }

            // Deal 4 tiles to each seat (16 tiles)
            int cursor = 0;
            for (int i = 0; i < 4; i++)
            {
                for (int c = 0; c < Config.HandSize; c++)
                {
                    Players[i].Hand.Add(deck[cursor++]);
                }
                Players[i].Hand.Sort();
            }

            // Dead wall (8 tiles): first tile is flipped face-up as Bonus Tile (寶牌)
            _deadWall.Clear();
            for (int i = 0; i < Config.DeadWallSize && cursor < deck.Count; i++)
            {
                _deadWall.Add(deck[cursor++]);
            }
            BonusTile = _deadWall.Count > 0 ? _deadWall[0] : new Tile(-1, TileKind.RedDragon);

            // Live wall (40 tiles = 10 draws per player)
            _liveWall.Clear();
            while (cursor < deck.Count)
            {
                _liveWall.Add(deck[cursor++]);
            }

            CurrentSeat = DealerSeat;
            CurrentSwapDirection = Config.GetSwapDirectionForRound(RoundNumber);

            Log(string.Format("Round {0} started. Dealer: {1}. Bonus Tile: {2}.",
                RoundNumber, Players[DealerSeat].Name, BonusTile.ToString()));

            if (Config.EnablePreTurnSwap)
            {
                Phase = GamePhase.PreTurnSwap;
            }
            else
            {
                BeginDealerFirstDraw();
            }

            NotifyStateChanged();
        }

        /// <summary>
        /// Submits a player's chosen tile for the simultaneous 1-tile pre-turn swap.
        /// </summary>
        public bool SubmitSwapTile(int seatIndex, int tileId)
        {
            if (Phase != GamePhase.PreTurnSwap) return false;
            if (seatIndex < 0 || seatIndex >= 4) return false;

            PlayerState player = Players[seatIndex];
            if (!HasTileId(player.Hand, tileId)) return false;

            player.PendingSwapTileId = tileId;

            // Check if all 4 seats submitted
            bool allSubmitted = true;
            for (int i = 0; i < 4; i++)
            {
                if (Players[i].PendingSwapTileId < 0)
                {
                    allSubmitted = false;
                    break;
                }
            }

            if (allSubmitted)
            {
                ExecuteSimultaneousSwap();
            }
            else
            {
                NotifyStateChanged();
            }

            return true;
        }

        /// <summary>
        /// Checks whether the active player can legally declare Self-Draw Win (自摸) right now.
        /// </summary>
        public HandEvaluation GetSelfDrawWinEvaluation(int seatIndex)
        {
            if (Phase != GamePhase.PlayerTurn || seatIndex != CurrentSeat)
            {
                return new HandEvaluation();
            }

            PlayerState p = Players[seatIndex];
            int expectedCount = p.ExposedMeld == null ? 5 : 2;
            if (p.Hand.Count != expectedCount) return new HandEvaluation();

            bool isLastTile = _liveWall.Count == 0;
            return ScoringEngine.EvaluateHand(
                p.Hand,
                p.ExposedMeld,
                p.Wind,
                BonusTileKind,
                true,
                isLastTile,
                Config);
        }

        public bool DeclareSelfDrawWin(int seatIndex)
        {
            HandEvaluation eval = GetSelfDrawWinEvaluation(seatIndex);
            if (!eval.IsComplete || !eval.MeetsMinimumFaan) return false;

            PlayerState winner = Players[seatIndex];
            Tile lastTile = winner.Hand[winner.Hand.Count - 1];
            FinishWithWinner(seatIndex, -1, true, lastTile, eval);
            return true;
        }

        public bool DiscardTile(int seatIndex, int tileId)
        {
            if (Phase != GamePhase.PlayerTurn || seatIndex != CurrentSeat) return false;

            PlayerState player = Players[seatIndex];
            int idx = FindTileIndex(player.Hand, tileId);
            if (idx < 0) return false;

            Tile discarded = player.Hand[idx];
            player.Hand.RemoveAt(idx);
            player.Hand.Sort();
            player.Discards.Add(discarded);
            player.PassLocked = false; // Taking a turn clears Pass-Lock (過水)

            Log(string.Format("{0} discarded {1}.", player.Name, discarded.ToString()));
            if (OnTileDiscarded != null) OnTileDiscarded(seatIndex, discarded);

            OpenClaimWindowOrAdvance(seatIndex, discarded);
            return true;
        }

        public bool SubmitClaim(int seatIndex, ClaimOption choice)
        {
            if (Phase != GamePhase.ClaimWindow || PendingDiscard == null) return false;
            if (!PendingDiscard.OptionsBySeat.ContainsKey(seatIndex)) return false;

            // Validate choice against legal options
            List<ClaimOption> legal = PendingDiscard.OptionsBySeat[seatIndex];
            ClaimOption matched = null;
            if (choice == null || choice.Action == ClaimActionType.Pass)
            {
                matched = new ClaimOption(ClaimActionType.Pass);
            }
            else
            {
                for (int i = 0; i < legal.Count; i++)
                {
                    if (legal[i].Action == choice.Action && SameIds(legal[i].ConsumedHandTileIds, choice.ConsumedHandTileIds))
                    {
                        matched = legal[i];
                        break;
                    }
                }
            }

            if (matched == null) return false;

            PendingDiscard.ChosenBySeat[seatIndex] = matched;

            // Resolve once all seats with options have decided
            if (PendingDiscard.ChosenBySeat.Count >= PendingDiscard.OptionsBySeat.Count)
            {
                ResolveClaimWindow();
            }
            else
            {
                NotifyStateChanged();
            }

            return true;
        }

        /// <summary>
        /// Advances all pending bot decisions for the current phase (or a single bot step if stepOneOnly=true).
        /// Call this from a Unity coroutine or WebUI timer for natural pacing.
        /// </summary>
        public bool StepBots(bool allowHumanOverride = false)
        {
            if (Phase == GamePhase.PreTurnSwap)
            {
                bool acted = false;
                for (int i = 0; i < 4; i++)
                {
                    if (Players[i].PendingSwapTileId < 0 && (Players[i].IsBot || allowHumanOverride))
                    {
                        int targetSeat = Config.GetSwapTargetSeat(i, CurrentSwapDirection);
                        int tileId = BotAI.ChooseSwapTileId(Players[i], Players[targetSeat].Wind, BonusTileKind, Config);
                        SubmitSwapTile(i, tileId);
                        acted = true;
                        if (Phase != GamePhase.PreTurnSwap) return true;
                    }
                }
                return acted;
            }

            if (Phase == GamePhase.PlayerTurn)
            {
                PlayerState active = Players[CurrentSeat];
                if (!active.IsBot && !allowHumanOverride) return false;

                HandEvaluation selfWin = GetSelfDrawWinEvaluation(CurrentSeat);
                if (selfWin.IsComplete && selfWin.MeetsMinimumFaan)
                {
                    DeclareSelfDrawWin(CurrentSeat);
                    return true;
                }

                int discardId = BotAI.ChooseDiscardTileId(this, CurrentSeat);
                DiscardTile(CurrentSeat, discardId);
                return true;
            }

            if (Phase == GamePhase.ClaimWindow && PendingDiscard != null)
            {
                bool acted = false;
                List<int> seats = new List<int>(PendingDiscard.OptionsBySeat.Keys);
                for (int i = 0; i < seats.Count; i++)
                {
                    int seat = seats[i];
                    if (PendingDiscard == null) return true;
                    if (PendingDiscard.ChosenBySeat.ContainsKey(seat)) continue;
                    if (!Players[seat].IsBot && !allowHumanOverride) continue;

                    ClaimOption choice = BotAI.ChooseClaimAction(this, seat, PendingDiscard.OptionsBySeat[seat]);
                    SubmitClaim(seat, choice);
                    acted = true;
                    if (Phase != GamePhase.ClaimWindow) return true;
                }
                return acted;
            }

            return false;
        }

        private void ExecuteSimultaneousSwap()
        {
            Tile[] outgoing = new Tile[4];
            for (int i = 0; i < 4; i++)
            {
                int idx = FindTileIndex(Players[i].Hand, Players[i].PendingSwapTileId);
                outgoing[i] = Players[i].Hand[idx];
                Players[i].Hand.RemoveAt(idx);
                Players[i].LastSentSwapTile = outgoing[i];
                Players[i].HasLastSentSwapTile = true;
                Players[i].PendingSwapTileId = -1;
            }

            for (int i = 0; i < 4; i++)
            {
                int targetSeat = Config.GetSwapTargetSeat(i, CurrentSwapDirection);
                Players[targetSeat].Hand.Add(outgoing[i]);
                Players[targetSeat].LastReceivedSwapTile = outgoing[i];
                Players[targetSeat].HasLastReceivedSwapTile = true;
                Players[targetSeat].Hand.Sort();
            }

            Log(string.Format("1-Tile Swap ({0}) completed.", CurrentSwapDirection));
            if (OnSwapCompleted != null) OnSwapCompleted(CurrentSwapDirection);

            BeginDealerFirstDraw();
            NotifyStateChanged();
        }

        private void BeginDealerFirstDraw()
        {
            CurrentSeat = DealerSeat;
            DrawTileForSeat(DealerSeat);
            Phase = GamePhase.PlayerTurn;
        }

        private void DrawTileForSeat(int seatIndex)
        {
            if (_liveWall.Count == 0) return;
            Tile drawn = _liveWall[0];
            _liveWall.RemoveAt(0);
            Players[seatIndex].Hand.Add(drawn);
            Players[seatIndex].PassLocked = false; // Drawing clears Pass-Lock (過水)
            Log(string.Format("{0} drew a tile ({1} left).", Players[seatIndex].Name, _liveWall.Count));
        }

        private void OpenClaimWindowOrAdvance(int discarderSeat, Tile discarded)
        {
            PendingDiscardInfo info = new PendingDiscardInfo(discarderSeat, discarded);
            bool isLastTile = _liveWall.Count == 0;

            for (int offset = 1; offset <= 3; offset++)
            {
                int seat = (discarderSeat + offset) % 4;
                PlayerState p = Players[seat];
                List<ClaimOption> options = new List<ClaimOption>();

                // 1. Check Win (食糊)
                bool blockedByFuriten = ScoringEngine.IsFuriten(p, BonusTileKind, isLastTile, Config);
                bool blockedByPass = Config.EnablePassLock && p.PassLocked;
                if (!blockedByFuriten && !blockedByPass)
                {
                    HandEvaluation winEval = ScoringEngine.EvaluateWithExtraTile(
                        p.Hand, p.ExposedMeld, discarded, p.Wind, BonusTileKind, false, isLastTile, Config);

                    if (winEval.IsComplete && winEval.MeetsMinimumFaan)
                    {
                        ClaimOption winOpt = new ClaimOption(ClaimActionType.Win);
                        winOpt.WinPreview = winEval;
                        options.Add(winOpt);
                    }
                }

                // 2. Check Pung & Chow (only if seat has no exposed meld yet and live wall allows continuing)
                if (p.ExposedMeld == null && !isLastTile)
                {
                    // Pung: need 2 matching tiles
                    List<Tile> matching = new List<Tile>();
                    for (int i = 0; i < p.Hand.Count; i++)
                    {
                        if (p.Hand[i].Kind == discarded.Kind) matching.Add(p.Hand[i]);
                    }
                    if (matching.Count >= 2)
                    {
                        ClaimOption pungOpt = new ClaimOption(ClaimActionType.Pung);
                        pungOpt.ConsumedHandTileIds.Add(matching[0].Id);
                        pungOpt.ConsumedHandTileIds.Add(matching[1].Id);
                        options.Add(pungOpt);
                    }

                    // Chow: only next player (offset == 1) and suit tile
                    if (offset == 1 && discarded.IsSuit)
                    {
                        AddChowOptions(p.Hand, discarded, options);
                    }
                }

                if (options.Count > 0)
                {
                    options.Add(new ClaimOption(ClaimActionType.Pass));
                    info.OptionsBySeat[seat] = options;
                }
            }

            if (info.OptionsBySeat.Count > 0)
            {
                PendingDiscard = info;
                Phase = GamePhase.ClaimWindow;
                NotifyStateChanged();
            }
            else
            {
                AdvanceToNextTurnOrDraw(discarderSeat);
            }
        }

        private void AddChowOptions(List<Tile> hand, Tile discarded, List<ClaimOption> options)
        {
            TileSuit suit = discarded.Suit;
            if (suit == TileSuit.None) return;

            int r = discarded.SuitRank;
            int[][] patterns = new int[][]
            {
                new int[] { r - 2, r - 1 },
                new int[] { r - 1, r + 1 },
                new int[] { r + 1, r + 2 }
            };

            for (int p = 0; p < patterns.Length; p++)
            {
                int a = patterns[p][0];
                int b = patterns[p][1];
                if (a < 1 || b > 9) continue;

                TileKind kindA = TileCatalog.SuitAndRankToKind(suit, a);
                TileKind kindB = TileCatalog.SuitAndRankToKind(suit, b);
                int idA = FindFirstTileIdByKind(hand, kindA);
                int idB = FindFirstTileIdByKind(hand, kindB);

                if (idA >= 0 && idB >= 0)
                {
                    ClaimOption chowOpt = new ClaimOption(ClaimActionType.Chow);
                    chowOpt.ConsumedHandTileIds.Add(idA);
                    chowOpt.ConsumedHandTileIds.Add(idB);
                    options.Add(chowOpt);
                }
            }
        }

        private void ResolveClaimWindow()
        {
            PendingDiscardInfo info = PendingDiscard;
            PendingDiscard = null;

            // 1. Check Win in counter-clockwise priority (截糊)
            for (int offset = 1; offset <= 3; offset++)
            {
                int seat = (info.DiscarderSeat + offset) % 4;
                ClaimOption chosen;
                if (info.ChosenBySeat.TryGetValue(seat, out chosen) && chosen.Action == ClaimActionType.Win)
                {
                    // Remove tile from discarder's discard pile (it's claimed as winning tile)
                    List<Tile> disc = Players[info.DiscarderSeat].Discards;
                    if (disc.Count > 0 && disc[disc.Count - 1].Id == info.DiscardedTile.Id)
                    {
                        disc.RemoveAt(disc.Count - 1);
                    }
                    Players[seat].Hand.Add(info.DiscardedTile);
                    FinishWithWinner(seat, info.DiscarderSeat, false, info.DiscardedTile, chosen.WinPreview);
                    return;
                }
            }

            // Record Pass-Lock (過水) for anyone who had a Win option and passed
            if (Config.EnablePassLock)
            {
                foreach (KeyValuePair<int, List<ClaimOption>> kvp in info.OptionsBySeat)
                {
                    bool hadWin = false;
                    for (int i = 0; i < kvp.Value.Count; i++)
                    {
                        if (kvp.Value[i].Action == ClaimActionType.Win) { hadWin = true; break; }
                    }
                    if (hadWin)
                    {
                        Players[kvp.Key].PassLocked = true;
                    }
                }
            }

            // 2. Check Pung (higher priority than Chow)
            for (int offset = 1; offset <= 3; offset++)
            {
                int seat = (info.DiscarderSeat + offset) % 4;
                ClaimOption chosen;
                if (info.ChosenBySeat.TryGetValue(seat, out chosen) && chosen.Action == ClaimActionType.Pung)
                {
                    ApplyMeldClaim(seat, info.DiscarderSeat, info.DiscardedTile, MeldType.Pung, chosen.ConsumedHandTileIds);
                    return;
                }
            }

            // 3. Check Chow
            int nextSeat = (info.DiscarderSeat + 1) % 4;
            ClaimOption chowChosen;
            if (info.ChosenBySeat.TryGetValue(nextSeat, out chowChosen) && chowChosen.Action == ClaimActionType.Chow)
            {
                ApplyMeldClaim(nextSeat, info.DiscarderSeat, info.DiscardedTile, MeldType.Chow, chowChosen.ConsumedHandTileIds);
                return;
            }

            // 4. All passed
            AdvanceToNextTurnOrDraw(info.DiscarderSeat);
        }

        private void ApplyMeldClaim(int claimerSeat, int discarderSeat, Tile discarded, MeldType type, List<int> consumedIds)
        {
            // Remove tile from discarder's discard pile
            List<Tile> disc = Players[discarderSeat].Discards;
            if (disc.Count > 0 && disc[disc.Count - 1].Id == discarded.Id)
            {
                disc.RemoveAt(disc.Count - 1);
            }

            PlayerState claimer = Players[claimerSeat];
            List<Tile> meldTiles = new List<Tile>(3);
            meldTiles.Add(discarded);

            for (int i = 0; i < consumedIds.Count; i++)
            {
                int idx = FindTileIndex(claimer.Hand, consumedIds[i]);
                if (idx >= 0)
                {
                    meldTiles.Add(claimer.Hand[idx]);
                    claimer.Hand.RemoveAt(idx);
                }
            }

            claimer.ExposedMeld = new Meld(type, meldTiles, true, discarderSeat);
            claimer.Hand.Sort();
            claimer.PassLocked = false;

            CurrentSeat = claimerSeat;
            Phase = GamePhase.PlayerTurn; // Claimer now has 2 tiles in hand and must discard 1

            Log(string.Format("{0} called {1} on {2}!", claimer.Name, type, discarded.ToString()));
            if (OnMeldClaimed != null) OnMeldClaimed(claimerSeat, claimer.ExposedMeld);
            NotifyStateChanged();
        }

        private void AdvanceToNextTurnOrDraw(int previousSeat)
        {
            if (_liveWall.Count == 0)
            {
                FinishWithExhaustiveDraw();
                return;
            }

            CurrentSeat = (previousSeat + 1) % 4;
            DrawTileForSeat(CurrentSeat);
            Phase = GamePhase.PlayerTurn;
            NotifyStateChanged();
        }

        private void FinishWithWinner(int winnerSeat, int discarderSeat, bool isSelfDraw, Tile winTile, HandEvaluation eval)
        {
            RoundResult res = new RoundResult();
            res.IsDraw = false;
            res.IsSelfDraw = isSelfDraw;
            res.WinnerSeat = winnerSeat;
            res.DiscarderSeat = discarderSeat;
            res.WinningTile = winTile;
            res.Evaluation = eval;
            res.DealerContinues = (winnerSeat == DealerSeat);

            if (isSelfDraw)
            {
                int eachPays = Config.GetSelfDrawPerOpponentPayout(eval.TotalFaan);
                for (int s = 0; s < 4; s++)
                {
                    if (s == winnerSeat) res.ScoreDeltas[s] = eachPays * 3;
                    else res.ScoreDeltas[s] = -eachPays;
                }
            }
            else
            {
                int basePay = Config.GetDiscardPayout(eval.TotalFaan);
                res.ScoreDeltas[winnerSeat] = basePay;
                res.ScoreDeltas[discarderSeat] = -basePay;
            }

            for (int s = 0; s < 4; s++)
            {
                Players[s].Score += res.ScoreDeltas[s];
            }

            LastRoundResult = res;
            Phase = GamePhase.RoundOver;
            Log(string.Format("{0} WON ({1} Faan, {2})!",
                Players[winnerSeat].Name, eval.TotalFaan, isSelfDraw ? "Self-Draw 自摸" : "Discard 食糊"));

            if (OnRoundEnded != null) OnRoundEnded(res);
            NotifyStateChanged();
        }

        private void FinishWithExhaustiveDraw()
        {
            RoundResult res = new RoundResult();
            res.IsDraw = true;
            res.DealerContinues = true; // Dealer stays on draw

            int readyCount = 0;
            for (int s = 0; s < 4; s++)
            {
                res.ReadySeats[s] = ScoringEngine.IsReady(Players[s], BonusTileKind, Config);
                if (res.ReadySeats[s]) readyCount++;
            }

            // Ready Bonus (聽牌費): each non-ready pays ReadyBonusPerPair to each ready player
            if (readyCount > 0 && readyCount < 4)
            {
                int nonReadyCount = 4 - readyCount;
                for (int s = 0; s < 4; s++)
                {
                    if (res.ReadySeats[s])
                        res.ScoreDeltas[s] = nonReadyCount * Config.ReadyBonusPerPair;
                    else
                        res.ScoreDeltas[s] = -readyCount * Config.ReadyBonusPerPair;

                    Players[s].Score += res.ScoreDeltas[s];
                }
            }

            LastRoundResult = res;
            Phase = GamePhase.RoundOver;
            Log(string.Format("Exhaustive Draw (流局). Ready players: {0}.", readyCount));

            if (OnRoundEnded != null) OnRoundEnded(res);
            NotifyStateChanged();
        }

        private void NotifyStateChanged()
        {
            if (OnStateChanged != null) OnStateChanged(this);
        }

        private void Log(string msg)
        {
            ActionLog.Add(msg);
            if (ActionLog.Count > 40) ActionLog.RemoveAt(0);
        }

        private static bool HasTileId(List<Tile> tiles, int id)
        {
            return FindTileIndex(tiles, id) >= 0;
        }

        private static int FindTileIndex(List<Tile> tiles, int id)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].Id == id) return i;
            }
            return -1;
        }

        private static int FindFirstTileIdByKind(List<Tile> tiles, TileKind kind)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].Kind == kind) return tiles[i].Id;
            }
            return -1;
        }

        private static bool SameIds(List<int> a, List<int> b)
        {
            if (a == null && b == null) return true;
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
