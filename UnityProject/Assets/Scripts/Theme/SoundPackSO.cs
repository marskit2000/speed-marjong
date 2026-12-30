using UnityEngine;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Swappable audio pack. Any unassigned clip falls back to a subtle synthesized tactile tone.
    /// </summary>
    [CreateAssetMenu(fileName = "SoundPack_Default", menuName = "Speed Mahjong/Sound Pack")]
    public class SoundPackSO : ScriptableObject
    {
        public AudioClip TileSelect;
        public AudioClip TileDiscard;
        public AudioClip TileDraw;
        public AudioClip SwapComplete;
        public AudioClip CallMeld;
        public AudioClip WinFanfare;
        public AudioClip ExhaustiveDraw;
        public AudioClip ButtonClick;
    }
}
