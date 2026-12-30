using System;
using System.Collections.Generic;

namespace SpeedMahjong.Core
{
    /// <summary>
    /// Strategic heuristic AI for 4-tile 100-tile (2 Suits + 7 Honors) Speed Mahjong.
    /// </summary>
    public static class BotAI
    {
        public static int ChooseSwapTileId(
            PlayerState self,
            SeatWind recipientWind,
            TileKind bonusTileKind,
            GameConfig config)
        {
            if (self.Hand.Count == 0) return -1;

            int bestTileId = self.Hand[0].Id;
            double bestPassScore = double.NegativeInfinity;

            for (int i = 0; i < self.Hand.Count; i++)
            {
                Tile candidate = self.Hand[i];
                List<Tile> remaining = new List<Tile>(self.Hand.Count - 1);
                for (int j = 0; j < self.Hand.Count; j++)
                {
                    if (j != i) remaining.Add(self.Hand[j]);
                }

                double keepValue = EvaluateThreeTileShape(remaining, self.Wind, bonusTileKind);

                double giftRisk = 0.0;
                if (config.EnableBonusTile && candidate.Kind == bonusTileKind) giftRisk += 4.0;
                if (TileCatalog.IsDragonKind(candidate.Kind)) giftRisk += 2.2;
                if (candidate.Kind == TileCatalog.WindToTileKind(recipientWind)) giftRisk += 2.5;
                if (candidate.IsSuit && candidate.SuitRank >= 3 && candidate.SuitRank <= 7) giftRisk += 0.6;

                double passScore = keepValue - giftRisk;
                if (passScore > bestPassScore)
                {
                    bestPassScore = passScore;
                    bestTileId = candidate.Id;
                }
            }

            return bestTileId;
        }

        public static int ChooseDiscardTileId(
            GameController controller,
            int seatIndex)
        {
            PlayerState self = controller.Players[seatIndex];
            if (self.Hand.Count == 0) return -1;

            int[] visibleCounts = CountVisibleTiles(controller, seatIndex);
            bool anyDangerOpponent = HasDangerousOpponent(controller, seatIndex);

            int bestTileId = self.Hand[0].Id;
            double bestScore = double.NegativeInfinity;

            for (int i = 0; i < self.Hand.Count; i++)
            {
                Tile discardCandidate = self.Hand[i];
                List<Tile> remaining = new List<Tile>(self.Hand.Count - 1);
                for (int j = 0; j < self.Hand.Count; j++)
                {
                    if (j != i) remaining.Add(self.Hand[j]);
                }

                double score = EvaluateRemainingHandAfterDiscard(
                    self,
                    remaining,
                    discardCandidate,
                    controller.BonusTileKind,
                    visibleCounts,
                    controller.Config);

                double safety = EvaluateDiscardSafety(controller, seatIndex, discardCandidate, visibleCounts);
                if (anyDangerOpponent || controller.LiveWallCount <= 16)
                {
                    score += safety * 2.2;
                }
                else
                {
                    score += safety * 0.4;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTileId = discardCandidate.Id;
                }
            }

            return bestTileId;
        }

        public static ClaimOption ChooseClaimAction(
            GameController controller,
            int seatIndex,
            List<ClaimOption> options)
        {
            PlayerState self = controller.Players[seatIndex];
            int[] visibleCounts = CountVisibleTiles(controller, seatIndex);

            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Action == ClaimActionType.Win)
                {
                    return options[i];
                }
            }

            ClaimOption bestMeldClaim = null;
            double bestClaimValue = 0.0;

            for (int i = 0; i < options.Count; i++)
            {
                ClaimOption opt = options[i];
                if (opt.Action != ClaimActionType.Pung && opt.Action != ClaimActionType.Chow) continue;

                double val = EvaluateClaimOption(controller, self, opt, visibleCounts);
                if (val > bestClaimValue)
                {
                    bestClaimValue = val;
                    bestMeldClaim = opt;
                }
            }

            if (bestMeldClaim != null && bestClaimValue >= 4.5)
            {
                return bestMeldClaim;
            }

            return new ClaimOption(ClaimActionType.Pass);
        }

        private static double EvaluateClaimOption(
            GameController controller,
            PlayerState self,
            ClaimOption opt,
            int[] visibleCounts)
        {
            Tile discarded = controller.PendingDiscard.DiscardedTile;

            List<Tile> meldTiles = new List<Tile>(3);
            meldTiles.Add(discarded);
            List<Tile> leftover = new List<Tile>(2);

            for (int i = 0; i < self.Hand.Count; i++)
            {
                Tile t = self.Hand[i];
                if (opt.ConsumedHandTileIds.Contains(t.Id)) meldTiles.Add(t);
                else leftover.Add(t);
            }

            if (meldTiles.Count != 3 || leftover.Count != 2) return -10.0;

            Meld simMeld = new Meld(
                opt.Action == ClaimActionType.Pung ? MeldType.Pung : MeldType.Chow,
                meldTiles,
                true,
                controller.PendingDiscard.DiscarderSeat);

            double bestWaitValue = -10.0;
            for (int keepIdx = 0; keepIdx < 2; keepIdx++)
            {
                Tile kept = leftover[keepIdx];
                List<Tile> twoTiles = new List<Tile>(2);
                twoTiles.Add(kept);
                twoTiles.Add(new Tile(-500, kept.Kind));

                HandEvaluation eval = ScoringEngine.EvaluateHand(
                    twoTiles,
                    simMeld,
                    self.Wind,
                    controller.BonusTileKind,
                    false,
                    false,
                    controller.Config);

                if (!eval.IsComplete || !eval.MeetsMinimumFaan) continue;
                if (controller.Config.EnableFuriten && self.HasDiscardedKind(kept.Kind)) continue;

                int remainingCopies = 4 - visibleCounts[(int)kept.Kind];
                if (remainingCopies <= 0) continue;

                double value = eval.TotalFaan * 2.0 + remainingCopies * 1.6;
                if (value > bestWaitValue) bestWaitValue = value;
            }

            return bestWaitValue;
        }

        private static double EvaluateRemainingHandAfterDiscard(
            PlayerState self,
            List<Tile> remaining,
            Tile discarded,
            TileKind bonusTileKind,
            int[] visibleCounts,
            GameConfig config)
        {
            PlayerState sim = new PlayerState(self.SeatIndex, self.Name, true, self.Score);
            sim.Wind = self.Wind;
            sim.Hand.AddRange(remaining);
            sim.ExposedMeld = self.ExposedMeld;
            sim.Discards.AddRange(self.Discards);
            sim.Discards.Add(discarded);

            List<TileKind> discardWaits = ScoringEngine.GetWinningWaits(sim, bonusTileKind, false, false, config);
            List<TileKind> selfDrawWaits = ScoringEngine.GetWinningWaits(sim, bonusTileKind, true, false, config);
            bool furiten = ScoringEngine.IsFuriten(sim, bonusTileKind, false, config);

            double score = 0.0;

            if (discardWaits.Count > 0)
            {
                int liveOuts = 0;
                double maxFaan = 0.0;
                for (int i = 0; i < discardWaits.Count; i++)
                {
                    TileKind w = discardWaits[i];
                    int left = 4 - visibleCounts[(int)w];
                    if (w == discarded.Kind) left -= 1;
                    if (left > 0) liveOuts += left;

                    HandEvaluation ev = ScoringEngine.EvaluateWithExtraTile(
                        remaining, self.ExposedMeld, new Tile(-200, w), self.Wind, bonusTileKind, false, false, config);
                    if (ev.TotalFaan > maxFaan) maxFaan = ev.TotalFaan;
                }

                score += 20.0 + liveOuts * 2.8 + maxFaan * 2.0;
                if (furiten) score -= 9.0;
            }
            else if (selfDrawWaits.Count > 0)
            {
                int liveOuts = 0;
                for (int i = 0; i < selfDrawWaits.Count; i++)
                {
                    int left = 4 - visibleCounts[(int)selfDrawWaits[i]];
                    if (selfDrawWaits[i] == discarded.Kind) left -= 1;
                    if (left > 0) liveOuts += left;
                }
                score += 11.0 + liveOuts * 1.6;
            }
            else if (self.ExposedMeld != null && remaining.Count == 1)
            {
                Tile kept = remaining[0];
                TileSuit meldSuit = self.ExposedMeld.Tiles[0].Suit;
                int left = 4 - visibleCounts[(int)kept.Kind];
                score += left * 0.5;
                if (meldSuit != TileSuit.None && kept.Suit == meldSuit) score += 3.0;
                else if (meldSuit == TileSuit.None && kept.IsHonor) score += 3.5;
            }
            else
            {
                score += EvaluateFourTileShape(remaining, self.Wind, bonusTileKind, visibleCounts);
            }

            if (config.EnableBonusTile)
            {
                for (int i = 0; i < remaining.Count; i++)
                {
                    if (remaining[i].Kind == bonusTileKind) score += 1.2;
                }
            }

            return score;
        }

        private static double EvaluateThreeTileShape(List<Tile> tiles, SeatWind wind, TileKind bonusTileKind)
        {
            double score = 0.0;
            int[] counts = new int[TileCatalog.DistinctKindCount];
            int bambooCount = 0;
            int dotsCount = 0;
            int honorCount = 0;

            for (int i = 0; i < tiles.Count; i++)
            {
                counts[(int)tiles[i].Kind]++;
                if (tiles[i].Suit == TileSuit.Bamboo) bambooCount++;
                else if (tiles[i].Suit == TileSuit.Dots) dotsCount++;
                else honorCount++;

                if (tiles[i].Kind == bonusTileKind) score += 1.5;
            }

            List<Tile> sorted = new List<Tile>(tiles);
            sorted.Sort();
            if (sorted.Count == 3)
            {
                if (sorted[0].Kind == sorted[1].Kind && sorted[1].Kind == sorted[2].Kind)
                {
                    score += 10.0;
                    if (TileCatalog.IsDragonKind(sorted[0].Kind) || sorted[0].Kind == TileCatalog.WindToTileKind(wind))
                        score += 3.0;
                }
                else if (sorted[0].Suit != TileSuit.None &&
                         sorted[0].Suit == sorted[1].Suit &&
                         sorted[1].Suit == sorted[2].Suit &&
                         sorted[1].SuitRank == sorted[0].SuitRank + 1 &&
                         sorted[2].SuitRank == sorted[1].SuitRank + 1)
                {
                    score += 8.5;
                }
            }

            for (int k = 0; k < TileCatalog.DistinctKindCount; k++)
            {
                if (counts[k] == 2)
                {
                    score += 4.0;
                    TileKind kind = (TileKind)k;
                    if (TileCatalog.IsDragonKind(kind) || kind == TileCatalog.WindToTileKind(wind))
                        score += 2.0;
                }
            }

            // Suit connectors per suit (never cross Bamboo -> Dots)
            score += ScoreSuitConnectors(counts, (int)TileKind.Bamboo1, false);
            score += ScoreSuitConnectors(counts, (int)TileKind.Dot1, false);

            // Flush & Honor synergy
            if (bambooCount == 3 || dotsCount == 3) score += 3.5; // Full Flush potential
            else if ((bambooCount > 0 && dotsCount == 0) || (dotsCount > 0 && bambooCount == 0)) score += 1.6; // Half Flush potential
            if (honorCount == 3) score += 4.0;

            return score;
        }

        private static double EvaluateFourTileShape(
            List<Tile> tiles,
            SeatWind wind,
            TileKind bonusTileKind,
            int[] visibleCounts)
        {
            double score = 0.0;
            int[] counts = new int[TileCatalog.DistinctKindCount];
            int bambooCount = 0;
            int dotsCount = 0;
            int honorCount = 0;
            int termOrHonorCount = 0;

            for (int i = 0; i < tiles.Count; i++)
            {
                counts[(int)tiles[i].Kind]++;
                if (tiles[i].Suit == TileSuit.Bamboo) bambooCount++;
                else if (tiles[i].Suit == TileSuit.Dots) dotsCount++;
                else honorCount++;

                if (tiles[i].IsTerminalOrHonor) termOrHonorCount++;
            }

            for (int k = 0; k < TileCatalog.DistinctKindCount; k++)
            {
                int live = 4 - visibleCounts[k];
                if (counts[k] == 3)
                {
                    score += 9.5;
                    TileKind kind = (TileKind)k;
                    if (TileCatalog.IsDragonKind(kind) || kind == TileCatalog.WindToTileKind(wind))
                        score += 3.0;
                }
                else if (counts[k] == 2)
                {
                    score += 4.2 + live * 0.5;
                    TileKind kind = (TileKind)k;
                    if (TileCatalog.IsDragonKind(kind) || kind == TileCatalog.WindToTileKind(wind))
                        score += 2.0;
                }
            }

            score += ScoreSuitConnectors(counts, (int)TileKind.Bamboo1, true);
            score += ScoreSuitConnectors(counts, (int)TileKind.Dot1, true);

            if (bambooCount == 4 || dotsCount == 4) score += 4.5; // Full Flush potential
            else if ((bambooCount > 0 && dotsCount == 0) || (dotsCount > 0 && bambooCount == 0)) score += 2.0; // Half Flush potential
            if (honorCount == 4) score += 5.0;
            if (termOrHonorCount == 4) score += 2.5;

            return score;
        }

        private static double ScoreSuitConnectors(int[] counts, int suitStart, bool includeFullSequence)
        {
            double s = 0.0;
            if (includeFullSequence)
            {
                for (int r = 0; r < 7; r++)
                {
                    if (counts[suitStart + r] > 0 && counts[suitStart + r + 1] > 0 && counts[suitStart + r + 2] > 0)
                        s += 7.5;
                }
            }
            for (int r = 0; r < 8; r++)
            {
                if (counts[suitStart + r] > 0 && counts[suitStart + r + 1] > 0)
                {
                    bool openEnded = r > 0 && r < 7;
                    s += includeFullSequence ? (openEnded ? 3.2 : 1.8) : 2.6;
                }
            }
            for (int r = 0; r < 7; r++)
            {
                if (counts[suitStart + r] > 0 && counts[suitStart + r + 2] > 0)
                    s += includeFullSequence ? 1.5 : 1.3;
            }
            return s;
        }

        private static double EvaluateDiscardSafety(
            GameController controller,
            int selfSeat,
            Tile candidate,
            int[] visibleCounts)
        {
            double safety = 0.0;
            bool safeAgainstAll = true;

            for (int s = 0; s < 4; s++)
            {
                if (s == selfSeat) continue;
                PlayerState opp = controller.Players[s];
                bool isThreat = opp.ExposedMeld != null || opp.Discards.Count >= 4;
                if (!isThreat) continue;

                if (controller.Config.EnableFuriten && opp.HasDiscardedKind(candidate.Kind))
                {
                    safety += 3.0;
                }
                else
                {
                    safeAgainstAll = false;
                    if (opp.ExposedMeld != null)
                    {
                        TileSuit oppSuit = opp.ExposedMeld.Tiles[0].Suit;
                        if (oppSuit != TileSuit.None && candidate.Suit == oppSuit) safety -= 2.0;
                        else if (oppSuit == TileSuit.None && candidate.IsHonor) safety -= 2.2;
                    }
                }
            }

            if (safeAgainstAll) safety += 1.5;

            int seen = visibleCounts[(int)candidate.Kind];
            if (seen >= 3) safety += 2.5;
            else if (seen == 2) safety += 0.8;

            if (controller.Config.EnableBonusTile && candidate.Kind == controller.BonusTileKind)
            {
                safety -= 1.6;
            }

            return safety;
        }

        private static bool HasDangerousOpponent(GameController controller, int selfSeat)
        {
            for (int s = 0; s < 4; s++)
            {
                if (s != selfSeat && controller.Players[s].ExposedMeld != null) return true;
            }
            return false;
        }

        private static int[] CountVisibleTiles(GameController controller, int observerSeat)
        {
            int[] counts = new int[TileCatalog.DistinctKindCount];

            if (controller.Config.EnableBonusTile)
            {
                counts[(int)controller.BonusTileKind]++;
            }

            PlayerState self = controller.Players[observerSeat];
            for (int i = 0; i < self.Hand.Count; i++)
            {
                counts[(int)self.Hand[i].Kind]++;
            }

            for (int s = 0; s < 4; s++)
            {
                PlayerState p = controller.Players[s];
                for (int i = 0; i < p.Discards.Count; i++)
                {
                    counts[(int)p.Discards[i].Kind]++;
                }
                if (p.ExposedMeld != null)
                {
                    for (int i = 0; i < p.ExposedMeld.Tiles.Count; i++)
                    {
                        counts[(int)p.ExposedMeld.Tiles[i].Kind]++;
                    }
                }
            }

            return counts;
        }
    }
}
