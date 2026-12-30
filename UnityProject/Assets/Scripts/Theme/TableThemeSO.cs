using UnityEngine;
using TMPro;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Swappable Table & UI Theme preset (Jade Felt + Gold default).
    /// Create another TableThemeSO asset to switch palette, felt texture, or fonts in one click.
    /// </summary>
    [CreateAssetMenu(fileName = "TableTheme_JadeGold", menuName = "Speed Mahjong/Table Theme")]
    public class TableThemeSO : ScriptableObject
    {
        [Header("Table Backdrop & Shared 9-Slice UI Sprites")]
        public Sprite FeltBackground;
        public Sprite RoundedRectSprite;
        public Sprite RoundedBorderSprite;
        public Sprite CircleSprite;
        public Sprite ButtonSprite;

        [Header("Typography")]
        public TMP_FontAsset PrimaryFont;

        [Header("Surface & Accent Colors")]
        public Color CameraBackdrop = new Color(0.035f, 0.063f, 0.078f, 1f);
        public Color FeltTint = Color.white;
        public Color PanelDark = new Color(0.027f, 0.098f, 0.076f, 0.92f);
        public Color PanelDockTop = new Color(0.020f, 0.082f, 0.062f, 0.96f);
        public Color DiscardArenaBg = new Color(0.020f, 0.095f, 0.070f, 0.48f);
        public Color ModalCardBg = new Color(0.055f, 0.175f, 0.135f, 0.98f);
        public Color ModalBackdrop = new Color(0.012f, 0.039f, 0.031f, 0.80f);
        public Color CompassHubBg = new Color(0.035f, 0.155f, 0.118f, 0.96f);

        [Header("Borders & Highlights")]
        public Color GoldAccent = new Color(0.961f, 0.784f, 0.357f, 1f);
        public Color GoldBorderSubtle = new Color(0.961f, 0.784f, 0.357f, 0.32f);
        public Color GoldBorderStrong = new Color(0.961f, 0.784f, 0.357f, 0.85f);
        public Color BonusPillBg = new Color(0.961f, 0.620f, 0.043f, 0.22f);
        public Color MeldGroupBg = new Color(0.961f, 0.784f, 0.357f, 0.16f);

        [Header("Text Colors")]
        public Color TextPrimary = new Color(0.961f, 0.969f, 0.957f, 1f);
        public Color TextMuted = new Color(0.667f, 0.788f, 0.737f, 1f);
        public Color TextWarn = new Color(0.988f, 0.647f, 0.647f, 1f);
        public Color TextPositive = new Color(0.431f, 0.906f, 0.718f, 1f);
        public Color TextDarkOnGold = new Color(0.110f, 0.075f, 0.016f, 1f);

        [Header("Seat Chips")]
        public Color DealerWindBg = new Color(0.863f, 0.149f, 0.149f, 1f);
        public Color DefaultWindBg = new Color(0.122f, 0.161f, 0.216f, 1f);

        [Header("Action Buttons")]
        public Color BtnPrimaryBg = new Color(0.945f, 0.620f, 0.043f, 1f);
        public Color BtnWinBg = new Color(0.863f, 0.149f, 0.149f, 1f);
        public Color BtnPungBg = new Color(0.055f, 0.647f, 0.914f, 1f);
        public Color BtnChowBg = new Color(0.063f, 0.725f, 0.506f, 1f);
        public Color BtnSecondaryBg = new Color(0.12f, 0.24f, 0.20f, 0.85f);
        public Color BtnToggleActiveBg = new Color(0.76f, 0.54f, 0.10f, 0.45f);

        [Header("Status Tags")]
        public Color TagReadyBg = new Color(0.063f, 0.725f, 0.506f, 0.24f);
        public Color TagDangerBg = new Color(0.863f, 0.149f, 0.149f, 0.26f);
        public Color TagControlBg = new Color(0.220f, 0.741f, 0.973f, 0.24f);
    }
}
