using UnityEngine;
using SpeedMahjong.Core;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Swappable Tile Skin preset. Assign a different TileSetSO on SpeedMahjongTableUI
    /// (in Inspector or at runtime) to reskin every tile across the entire table.
    /// </summary>
    [CreateAssetMenu(fileName = "TileSet_ClassicIvory", menuName = "Speed Mahjong/Tile Set Skin")]
    public class TileSetSO : ScriptableObject
    {
        [Header("Tile Bodies & Badges")]
        public Sprite TileBodyNormal;
        public Sprite TileBodyBonus;
        public Sprite TileBack;
        public Sprite BonusBadge;
        public Sprite FallbackFace;

        [Header("25 Tile Face Sprites (Indexed by TileKind 0..24)")]
        public Sprite[] FaceSprites = new Sprite[TileCatalog.DistinctKindCount];

        [Header("4 Seat Wind Highlight Faces (East=0..North=3)")]
        public Sprite[] SeatWindFaceSprites = new Sprite[4];

        [Header("Accent Colors")]
        public Color SelectionOutlineColor = new Color(0.96f, 0.78f, 0.36f, 1f);
        public Color LatestDiscardOutlineColor = new Color(0.98f, 0.82f, 0.38f, 1f);
        public Color DisabledTint = new Color(0.84f, 0.84f, 0.84f, 1f);

        public Sprite GetFaceSprite(TileKind kind, bool isSeatWind)
        {
            if (isSeatWind && TileCatalog.IsWindKind(kind))
            {
                int windIdx = (int)kind - (int)TileKind.East;
                if (SeatWindFaceSprites != null && windIdx >= 0 && windIdx < SeatWindFaceSprites.Length && SeatWindFaceSprites[windIdx] != null)
                {
                    return SeatWindFaceSprites[windIdx];
                }
            }

            int idx = (int)kind;
            if (FaceSprites != null && idx >= 0 && idx < FaceSprites.Length && FaceSprites[idx] != null)
            {
                return FaceSprites[idx];
            }

            return FallbackFace;
        }
    }
}
