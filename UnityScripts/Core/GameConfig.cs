using System;

namespace SpeedMahjong.Core
{
    public enum SwapDirection
    {
        Left = 0,   // Clockwise: seat passes to (seat + 3) % 4
        Across = 1, // Opposite:  seat passes to (seat + 2) % 4
        Right = 2   // Counter-clockwise: seat passes to (seat + 1) % 4
    }

    [Serializable]
    public class GameConfig
    {
        public int StartingScore = 100;
        public int HandSize = 4;
        public int DeadWallSize = 8; // 1 flipped bonus tile + 7 unseen
        public int MinimumRealFaan = 2;
        public int MaximumFaan = 8;
        public int ReadyBonusPerPair = 1; // Each non-ready pays 1 pt to each ready player on draw
        public bool EnablePreTurnSwap = true;
        public bool EnableFuriten = true;
        public bool EnablePassLock = true;
        public bool EnableBonusTile = true;

        // Indexed by TotalFaan (0..8). Values are Discard Win (全銃) base payouts.
        // Self-Draw (自摸) pays Base/2 from each of the 3 opponents (1.5x total).
        public int[] DiscardPayoutByFaan = new int[]
        {
            0,  // 0 faan (invalid)
            0,  // 1 faan (below 2-faan minimum)
            4,  // 2 faan
            6,  // 3 faan
            10, // 4 faan
            14, // 5 faan
            18, // 6 faan
            24, // 7 faan
            30  // 8 faan (cap)
        };

        public int GetDiscardPayout(int totalFaan)
        {
            int clamped = totalFaan;
            if (clamped < 0) clamped = 0;
            if (clamped > MaximumFaan) clamped = MaximumFaan;
            if (clamped >= DiscardPayoutByFaan.Length) clamped = DiscardPayoutByFaan.Length - 1;
            return DiscardPayoutByFaan[clamped];
        }

        public int GetSelfDrawPerOpponentPayout(int totalFaan)
        {
            return GetDiscardPayout(totalFaan) / 2;
        }

        public SwapDirection GetSwapDirectionForRound(int roundNumber)
        {
            int idx = ((roundNumber - 1) % 3 + 3) % 3;
            return (SwapDirection)idx;
        }

        public int GetSwapTargetSeat(int fromSeat, SwapDirection dir)
        {
            switch (dir)
            {
                case SwapDirection.Left: return (fromSeat + 3) % 4;
                case SwapDirection.Across: return (fromSeat + 2) % 4;
                default: return (fromSeat + 1) % 4;
            }
        }
    }
}
