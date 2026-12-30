using System;
using System.Collections.Generic;

namespace SpeedMahjong.Core
{
    public enum TileSuit
    {
        None = 0,
        Bamboo = 1, // 索子 (1-9)
        Dots = 2    // 筒子 (1-9)
    }

    public enum TileKind
    {
        Bamboo1 = 0,
        Bamboo2 = 1,
        Bamboo3 = 2,
        Bamboo4 = 3,
        Bamboo5 = 4,
        Bamboo6 = 5,
        Bamboo7 = 6,
        Bamboo8 = 7,
        Bamboo9 = 8,
        Dot1 = 9,
        Dot2 = 10,
        Dot3 = 11,
        Dot4 = 12,
        Dot5 = 13,
        Dot6 = 14,
        Dot7 = 15,
        Dot8 = 16,
        Dot9 = 17,
        East = 18,
        South = 19,
        West = 20,
        North = 21,
        RedDragon = 22,
        GreenDragon = 23,
        WhiteDragon = 24
    }

    public enum SeatWind
    {
        East = 0,
        South = 1,
        West = 2,
        North = 3
    }

    [Serializable]
    public struct Tile : IComparable<Tile>, IEquatable<Tile>
    {
        public int Id;
        public TileKind Kind;

        public Tile(int id, TileKind kind)
        {
            Id = id;
            Kind = kind;
        }

        public TileSuit Suit
        {
            get { return TileCatalog.GetSuit(Kind); }
        }

        public bool IsSuit
        {
            get { return TileCatalog.IsSuitKind(Kind); }
        }

        public bool IsHonor
        {
            get { return TileCatalog.IsHonorKind(Kind); }
        }

        public bool IsWind
        {
            get { return TileCatalog.IsWindKind(Kind); }
        }

        public bool IsDragon
        {
            get { return TileCatalog.IsDragonKind(Kind); }
        }

        public int SuitRank
        {
            get { return TileCatalog.GetSuitRank(Kind); }
        }

        public bool IsTerminal
        {
            get { return TileCatalog.IsTerminalKind(Kind); }
        }

        public bool IsTerminalOrHonor
        {
            get { return TileCatalog.IsTerminalOrHonorKind(Kind); }
        }

        public int CompareTo(Tile other)
        {
            int cmp = ((int)Kind).CompareTo((int)other.Kind);
            return cmp != 0 ? cmp : Id.CompareTo(other.Id);
        }

        public bool Equals(Tile other)
        {
            return Id == other.Id && Kind == other.Kind;
        }

        public override bool Equals(object obj)
        {
            return obj is Tile && Equals((Tile)obj);
        }

        public override int GetHashCode()
        {
            return (Id * 31) ^ (int)Kind;
        }

        public override string ToString()
        {
            return string.Format("{0}({1})", TileCatalog.GetChineseName(Kind), TileCatalog.GetShortEnglishName(Kind));
        }
    }

    public static class TileCatalog
    {
        public const int DistinctKindCount = 25; // 9 Bamboo + 9 Dots + 4 Winds + 3 Dragons
        public const int CopiesPerKind = 4;
        public const int TotalDeckSize = DistinctKindCount * CopiesPerKind; // 100 tiles

        public static List<Tile> CreateStandardDeck()
        {
            var deck = new List<Tile>(TotalDeckSize);
            int id = 0;
            for (int k = 0; k < DistinctKindCount; k++)
            {
                TileKind kind = (TileKind)k;
                for (int copy = 0; copy < CopiesPerKind; copy++)
                {
                    deck.Add(new Tile(id++, kind));
                }
            }
            return deck;
        }

        public static TileSuit GetSuit(TileKind kind)
        {
            if (kind >= TileKind.Bamboo1 && kind <= TileKind.Bamboo9) return TileSuit.Bamboo;
            if (kind >= TileKind.Dot1 && kind <= TileKind.Dot9) return TileSuit.Dots;
            return TileSuit.None;
        }

        public static int GetSuitStartIndex(TileSuit suit)
        {
            if (suit == TileSuit.Bamboo) return (int)TileKind.Bamboo1;
            if (suit == TileSuit.Dots) return (int)TileKind.Dot1;
            return -1;
        }

        public static TileKind SuitAndRankToKind(TileSuit suit, int rank)
        {
            int start = GetSuitStartIndex(suit);
            return (TileKind)(start + rank - 1);
        }

        public static int GetSuitRank(TileKind kind)
        {
            if (kind >= TileKind.Bamboo1 && kind <= TileKind.Bamboo9) return (int)kind - (int)TileKind.Bamboo1 + 1;
            if (kind >= TileKind.Dot1 && kind <= TileKind.Dot9) return (int)kind - (int)TileKind.Dot1 + 1;
            return 0;
        }

        public static bool IsSuitKind(TileKind kind)
        {
            return kind >= TileKind.Bamboo1 && kind <= TileKind.Dot9;
        }

        public static bool IsHonorKind(TileKind kind)
        {
            return kind >= TileKind.East && kind <= TileKind.WhiteDragon;
        }

        public static bool IsWindKind(TileKind kind)
        {
            return kind >= TileKind.East && kind <= TileKind.North;
        }

        public static bool IsDragonKind(TileKind kind)
        {
            return kind >= TileKind.RedDragon && kind <= TileKind.WhiteDragon;
        }

        public static bool IsTerminalKind(TileKind kind)
        {
            return kind == TileKind.Bamboo1 || kind == TileKind.Bamboo9 ||
                   kind == TileKind.Dot1 || kind == TileKind.Dot9;
        }

        public static bool IsTerminalOrHonorKind(TileKind kind)
        {
            return IsTerminalKind(kind) || IsHonorKind(kind);
        }

        public static TileKind WindToTileKind(SeatWind wind)
        {
            switch (wind)
            {
                case SeatWind.East: return TileKind.East;
                case SeatWind.South: return TileKind.South;
                case SeatWind.West: return TileKind.West;
                default: return TileKind.North;
            }
        }

        public static string GetWindChinese(SeatWind wind)
        {
            switch (wind)
            {
                case SeatWind.East: return "東";
                case SeatWind.South: return "南";
                case SeatWind.West: return "西";
                default: return "北";
            }
        }

        public static string GetWindEnglish(SeatWind wind)
        {
            return wind.ToString();
        }

        public static string GetChineseName(TileKind kind)
        {
            switch (kind)
            {
                case TileKind.Bamboo1: return "一索";
                case TileKind.Bamboo2: return "二索";
                case TileKind.Bamboo3: return "三索";
                case TileKind.Bamboo4: return "四索";
                case TileKind.Bamboo5: return "五索";
                case TileKind.Bamboo6: return "六索";
                case TileKind.Bamboo7: return "七索";
                case TileKind.Bamboo8: return "八索";
                case TileKind.Bamboo9: return "九索";
                case TileKind.Dot1: return "一筒";
                case TileKind.Dot2: return "二筒";
                case TileKind.Dot3: return "三筒";
                case TileKind.Dot4: return "四筒";
                case TileKind.Dot5: return "五筒";
                case TileKind.Dot6: return "六筒";
                case TileKind.Dot7: return "七筒";
                case TileKind.Dot8: return "八筒";
                case TileKind.Dot9: return "九筒";
                case TileKind.East: return "東";
                case TileKind.South: return "南";
                case TileKind.West: return "西";
                case TileKind.North: return "北";
                case TileKind.RedDragon: return "中";
                case TileKind.GreenDragon: return "發";
                case TileKind.WhiteDragon: return "白";
                default: return "?";
            }
        }

        public static string GetShortEnglishName(TileKind kind)
        {
            switch (kind)
            {
                case TileKind.Bamboo1: return "1B";
                case TileKind.Bamboo2: return "2B";
                case TileKind.Bamboo3: return "3B";
                case TileKind.Bamboo4: return "4B";
                case TileKind.Bamboo5: return "5B";
                case TileKind.Bamboo6: return "6B";
                case TileKind.Bamboo7: return "7B";
                case TileKind.Bamboo8: return "8B";
                case TileKind.Bamboo9: return "9B";
                case TileKind.Dot1: return "1D";
                case TileKind.Dot2: return "2D";
                case TileKind.Dot3: return "3D";
                case TileKind.Dot4: return "4D";
                case TileKind.Dot5: return "5D";
                case TileKind.Dot6: return "6D";
                case TileKind.Dot7: return "7D";
                case TileKind.Dot8: return "8D";
                case TileKind.Dot9: return "9D";
                case TileKind.East: return "E";
                case TileKind.South: return "S";
                case TileKind.West: return "W";
                case TileKind.North: return "N";
                case TileKind.RedDragon: return "RD";
                case TileKind.GreenDragon: return "GD";
                case TileKind.WhiteDragon: return "WD";
                default: return "?";
            }
        }
    }
}
