using System;
using System.Collections.Generic;

namespace SpeedMahjong.Core
{
    public static class ScoringEngine
    {
        /// <summary>
        /// Evaluates a 5-tile winning hand (either 5 concealed tiles, or 1 exposed meld + 2 hand tiles).
        /// </summary>
        public static HandEvaluation EvaluateHand(
            List<Tile> handTiles,
            Meld exposedMeld,
            SeatWind seatWind,
            TileKind bonusTileKind,
            bool isSelfDraw,
            bool isLastTile,
            GameConfig config)
        {
            HandEvaluation best = new HandEvaluation();

            if (exposedMeld != null)
            {
                if (handTiles.Count != 2) return best;
                if (handTiles[0].Kind != handTiles[1].Kind) return best;

                return ScoreDecomposition(
                    exposedMeld,
                    new List<Tile>(handTiles),
                    seatWind,
                    bonusTileKind,
                    isSelfDraw,
                    isLastTile,
                    config);
            }

            if (handTiles.Count != 5) return best;

            List<Tile> sorted = new List<Tile>(handTiles);
            sorted.Sort();

            for (int i = 0; i < 5; i++)
            {
                for (int j = i + 1; j < 5; j++)
                {
                    if (sorted[i].Kind != sorted[j].Kind) continue;

                    List<Tile> rem = new List<Tile>(3);
                    for (int k = 0; k < 5; k++)
                    {
                        if (k != i && k != j) rem.Add(sorted[k]);
                    }

                    Meld meld = TryBuildMeld(rem);
                    if (meld == null) continue;

                    List<Tile> pair = new List<Tile>(2);
                    pair.Add(sorted[i]);
                    pair.Add(sorted[j]);

                    HandEvaluation candidate = ScoreDecomposition(
                        meld,
                        pair,
                        seatWind,
                        bonusTileKind,
                        isSelfDraw,
                        isLastTile,
                        config);

                    if (!best.IsComplete ||
                        (candidate.MeetsMinimumFaan && !best.MeetsMinimumFaan) ||
                        (candidate.MeetsMinimumFaan == best.MeetsMinimumFaan && candidate.TotalFaan > best.TotalFaan) ||
                        (candidate.TotalFaan == best.TotalFaan && candidate.RealFaan > best.RealFaan))
                    {
                        best = candidate;
                    }
                }
            }

            return best;
        }

        public static HandEvaluation EvaluateWithExtraTile(
            List<Tile> currentHand,
            Meld exposedMeld,
            Tile extraTile,
            SeatWind seatWind,
            TileKind bonusTileKind,
            bool isSelfDraw,
            bool isLastTile,
            GameConfig config)
        {
            List<Tile> combined = new List<Tile>(currentHand.Count + 1);
            combined.AddRange(currentHand);
            combined.Add(extraTile);
            return EvaluateHand(combined, exposedMeld, seatWind, bonusTileKind, isSelfDraw, isLastTile, config);
        }

        public static List<TileKind> GetWinningWaits(
            PlayerState player,
            TileKind bonusTileKind,
            bool checkAsSelfDraw,
            bool isLastTile,
            GameConfig config)
        {
            var waits = new List<TileKind>();
            int expectedHandCount = player.ExposedMeld == null ? 4 : 1;
            if (player.Hand.Count != expectedHandCount) return waits;

            for (int k = 0; k < TileCatalog.DistinctKindCount; k++)
            {
                TileKind kind = (TileKind)k;
                Tile dummy = new Tile(-100 - k, kind);
                HandEvaluation eval = EvaluateWithExtraTile(
                    player.Hand,
                    player.ExposedMeld,
                    dummy,
                    player.Wind,
                    bonusTileKind,
                    checkAsSelfDraw,
                    isLastTile,
                    config);

                if (eval.IsComplete && eval.MeetsMinimumFaan)
                {
                    waits.Add(kind);
                }
            }

            return waits;
        }

        public static bool IsFuriten(
            PlayerState player,
            TileKind bonusTileKind,
            bool isLastTile,
            GameConfig config)
        {
            if (!config.EnableFuriten) return false;
            List<TileKind> discardWaits = GetWinningWaits(player, bonusTileKind, false, isLastTile, config);
            for (int i = 0; i < discardWaits.Count; i++)
            {
                if (player.HasDiscardedKind(discardWaits[i])) return true;
            }
            return false;
        }

        public static bool IsReady(
            PlayerState player,
            TileKind bonusTileKind,
            GameConfig config)
        {
            List<TileKind> waits = GetWinningWaits(player, bonusTileKind, true, false, config);
            return waits.Count > 0;
        }

        private static Meld TryBuildMeld(List<Tile> threeTiles)
        {
            if (threeTiles.Count != 3) return null;
            threeTiles.Sort();

            // Pung check
            if (threeTiles[0].Kind == threeTiles[1].Kind && threeTiles[1].Kind == threeTiles[2].Kind)
            {
                return new Meld(MeldType.Pung, threeTiles, false, -1);
            }

            // Chow check: must be same suit AND consecutive ranks
            TileSuit suit = threeTiles[0].Suit;
            if (suit != TileSuit.None && threeTiles[1].Suit == suit && threeTiles[2].Suit == suit)
            {
                int r0 = threeTiles[0].SuitRank;
                int r1 = threeTiles[1].SuitRank;
                int r2 = threeTiles[2].SuitRank;
                if (r1 == r0 + 1 && r2 == r1 + 1)
                {
                    return new Meld(MeldType.Chow, threeTiles, false, -1);
                }
            }

            return null;
        }

        private static HandEvaluation ScoreDecomposition(
            Meld meld,
            List<Tile> pair,
            SeatWind seatWind,
            TileKind bonusTileKind,
            bool isSelfDraw,
            bool isLastTile,
            GameConfig config)
        {
            var eval = new HandEvaluation();
            eval.IsComplete = true;
            eval.WinningMeld = meld;
            eval.WinningPair = pair;

            List<Tile> allFive = new List<Tile>(5);
            allFive.AddRange(meld.Tiles);
            allFive.AddRange(pair);

            int realFaan = 0;

            // 1. Meld type
            if (meld.Type == MeldType.Pung)
            {
                eval.Breakdown.Add(new FaanItem("TRIPLET", "Triplet Hand", "對對糊", 1, false));
                realFaan += 1;
            }

            // 2. Composition (mutually exclusive — highest only)
            bool hasBamboo = false;
            bool hasDots = false;
            bool hasHonors = false;
            bool allTerminals = true;
            bool allTermOrHonor = true;

            for (int i = 0; i < allFive.Count; i++)
            {
                Tile t = allFive[i];
                if (t.Suit == TileSuit.Bamboo) hasBamboo = true;
                else if (t.Suit == TileSuit.Dots) hasDots = true;
                else hasHonors = true;

                if (!t.IsTerminal) allTerminals = false;
                if (!t.IsTerminalOrHonor) allTermOrHonor = false;
            }

            bool allHonors = hasHonors && !hasBamboo && !hasDots;
            bool singleSuitOnly = !hasHonors && (hasBamboo != hasDots);
            bool halfFlush = hasHonors && (hasBamboo != hasDots);

            if (allTerminals)
            {
                eval.Breakdown.Add(new FaanItem("PURE_TERMINALS", "Pure Terminals", "清幺九", 5, false));
                realFaan += 5;
            }
            else if (allHonors)
            {
                eval.Breakdown.Add(new FaanItem("ALL_HONORS", "All Honors", "字一色", 5, false));
                realFaan += 5;
            }
            else if (singleSuitOnly)
            {
                eval.Breakdown.Add(new FaanItem("PURE_SUIT", "Full Flush", "清一色", 3, false));
                realFaan += 3;
            }
            else if (allTermOrHonor)
            {
                eval.Breakdown.Add(new FaanItem("MIXED_TERMINALS", "Mixed Terminals", "花幺九", 3, false));
                realFaan += 3;
            }
            else if (halfFlush)
            {
                eval.Breakdown.Add(new FaanItem("HALF_FLUSH", "Half Flush", "混一色", 1, false));
                realFaan += 1;
            }

            // 3. Honor Meld bonuses (Pung only)
            if (meld.Type == MeldType.Pung)
            {
                TileKind meldKind = meld.Tiles[0].Kind;
                if (TileCatalog.IsDragonKind(meldKind))
                {
                    eval.Breakdown.Add(new FaanItem("DRAGON", "Dragon Pung", "三元牌", 1, false));
                    realFaan += 1;
                }
                else if (meldKind == TileCatalog.WindToTileKind(seatWind))
                {
                    eval.Breakdown.Add(new FaanItem("SEAT_WIND", "Seat Wind Pung", "門風", 1, false));
                    realFaan += 1;
                }
            }

            // 4. Conditions
            if (!meld.IsExposed)
            {
                eval.Breakdown.Add(new FaanItem("CONCEALED", "Fully Concealed", "門前清", 1, false));
                realFaan += 1;
            }

            if (isSelfDraw)
            {
                eval.Breakdown.Add(new FaanItem("SELF_DRAW", "Self-Draw", "自摸", 1, false));
                realFaan += 1;
            }

            if (isLastTile)
            {
                eval.Breakdown.Add(new FaanItem("LAST_TILE", "Last Tile Win", "海底撈月", 1, false));
                realFaan += 1;
            }

            eval.RealFaan = realFaan;
            eval.MeetsMinimumFaan = realFaan >= config.MinimumRealFaan;

            // 5. Bonus Tile (寶牌) — counted only after meeting minimum real faan
            int bonusCount = 0;
            if (config.EnableBonusTile)
            {
                for (int i = 0; i < allFive.Count; i++)
                {
                    if (allFive[i].Kind == bonusTileKind) bonusCount++;
                }
            }

            if (bonusCount > 0)
            {
                eval.Breakdown.Add(new FaanItem("BONUS_TILE", "Bonus Tile", "寶牌", bonusCount, true));
            }

            eval.BonusFaan = bonusCount;
            int rawTotal = realFaan + (eval.MeetsMinimumFaan ? bonusCount : 0);
            eval.TotalFaan = rawTotal > config.MaximumFaan ? config.MaximumFaan : rawTotal;
            return eval;
        }
    }
}
