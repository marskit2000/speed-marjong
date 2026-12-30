using SpeedMahjong.Core;

namespace SpeedMahjong.Unity
{
    /// <summary>
    /// Implement this interface on your Unity UI Canvas / UI Toolkit controller
    /// to bind scenes and animations to SpeedMahjongManager without touching game rules.
    /// </summary>
    public interface ISpeedMahjongView
    {
        void RenderState(GameController controller);
        void OnSwapCompleted(SwapDirection direction);
        void OnTileDiscarded(int seatIndex, Tile tile);
        void OnMeldClaimed(int seatIndex, Meld meld);
        void OnRoundEnded(RoundResult result);
    }
}
