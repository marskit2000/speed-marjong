using System;
using System.Collections.Generic;

namespace SpeedMahjong.Core
{
    public enum GamePhase
    {
        Idle = 0,
        PreTurnSwap = 1,
        PlayerTurn = 2,
        ClaimWindow = 3,
        RoundOver = 4
    }

    public enum MeldType
    {
        Chow = 0,
        Pung = 1
    }

    public enum ClaimActionType
    {
        Pass = 0,
        Chow = 1,
        Pung = 2,
        Win = 3
    }

    [Serializable]
    public class Meld
    {
        public MeldType Type;
        public List<Tile> Tiles;
        public bool IsExposed;
        public int ClaimedFromSeat; // -1 if concealed

        public Meld(MeldType type, List<Tile> tiles, bool isExposed, int claimedFromSeat)
        {
            Type = type;
            Tiles = new List<Tile>(tiles);
            Tiles.Sort();
            IsExposed = isExposed;
            ClaimedFromSeat = claimedFromSeat;
        }
    }

    [Serializable]
    public class FaanItem
    {
        public string Code;
        public string EnglishName;
        public string ChineseName;
        public int Faan;
        public bool IsBonus;

        public FaanItem(string code, string englishName, string chineseName, int faan, bool isBonus)
        {
            Code = code;
            EnglishName = englishName;
            ChineseName = chineseName;
            Faan = faan;
            IsBonus = isBonus;
        }
    }

    [Serializable]
    public class HandEvaluation
    {
        public bool IsComplete;
        public bool MeetsMinimumFaan;
        public int RealFaan;
        public int BonusFaan;
        public int TotalFaan;
        public Meld WinningMeld;
        public List<Tile> WinningPair;
        public List<FaanItem> Breakdown;

        public HandEvaluation()
        {
            WinningPair = new List<Tile>();
            Breakdown = new List<FaanItem>();
        }
    }

    [Serializable]
    public class ClaimOption
    {
        public ClaimActionType Action;
        public List<int> ConsumedHandTileIds; // For Chow/Pung: the 2 hand tile IDs used with the discard
        public HandEvaluation WinPreview;      // Populated when Action == Win

        public ClaimOption(ClaimActionType action)
        {
            Action = action;
            ConsumedHandTileIds = new List<int>();
        }
    }

    [Serializable]
    public class PlayerState
    {
        public int SeatIndex;
        public string Name;
        public bool IsBot;
        public SeatWind Wind;
        public int Score;
        public List<Tile> Hand;
        public Meld ExposedMeld;
        public List<Tile> Discards;
        public bool PassLocked;      // 過水: passed a winning discard until next draw
        public int PendingSwapTileId; // -1 if not submitted yet
        public Tile LastReceivedSwapTile;
        public bool HasLastReceivedSwapTile;
        public Tile LastSentSwapTile;
        public bool HasLastSentSwapTile;

        public PlayerState(int seatIndex, string name, bool isBot, int startingScore)
        {
            SeatIndex = seatIndex;
            Name = name;
            IsBot = isBot;
            Score = startingScore;
            Hand = new List<Tile>();
            Discards = new List<Tile>();
            PendingSwapTileId = -1;
        }

        public void ResetForRound(SeatWind wind)
        {
            Wind = wind;
            Hand.Clear();
            ExposedMeld = null;
            Discards.Clear();
            PassLocked = false;
            PendingSwapTileId = -1;
            HasLastReceivedSwapTile = false;
            HasLastSentSwapTile = false;
        }

        public bool HasDiscardedKind(TileKind kind)
        {
            for (int i = 0; i < Discards.Count; i++)
            {
                if (Discards[i].Kind == kind) return true;
            }
            return false;
        }
    }

    [Serializable]
    public class RoundResult
    {
        public bool IsDraw;
        public bool IsSelfDraw;
        public int WinnerSeat;      // -1 on draw
        public int DiscarderSeat;   // -1 on self-draw or draw
        public Tile WinningTile;
        public HandEvaluation Evaluation;
        public int[] ScoreDeltas;   // Length 4, zero-sum
        public bool[] ReadySeats;   // Populated on draw (流局)
        public bool DealerContinues;

        public RoundResult()
        {
            WinnerSeat = -1;
            DiscarderSeat = -1;
            ScoreDeltas = new int[4];
            ReadySeats = new bool[4];
        }
    }

    [Serializable]
    public class PendingDiscardInfo
    {
        public int DiscarderSeat;
        public Tile DiscardedTile;
        public Dictionary<int, List<ClaimOption>> OptionsBySeat;
        public Dictionary<int, ClaimOption> ChosenBySeat;

        public PendingDiscardInfo(int discarderSeat, Tile tile)
        {
            DiscarderSeat = discarderSeat;
            DiscardedTile = tile;
            OptionsBySeat = new Dictionary<int, List<ClaimOption>>();
            ChosenBySeat = new Dictionary<int, ClaimOption>();
        }
    }
}
