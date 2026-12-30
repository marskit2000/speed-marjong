#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using SpeedMahjong.Core;

namespace SpeedMahjong.Unity
{
    /// <summary>
    /// Drop-in Unity MonoBehaviour controller wrapping the pure C# GameController.
    /// Attach to a GameObject in a 9:16 portrait scene and bind your UI via ISpeedMahjongView or UnityEvents.
    /// </summary>
    public class SpeedMahjongManager : MonoBehaviour
    {
        [Header("Rules Configuration")]
        public GameConfig Config = new GameConfig();

        [Header("Players")]
        public string[] PlayerNames = new string[] { "You", "Bot East/R", "Bot Top", "Bot Left" };
        public bool[] IsBotFlags = new bool[] { false, true, true, true };

        [Header("Pacing & Debug")]
        [Range(0.1f, 2.0f)]
        public float BotThinkDelaySeconds = 0.65f;
        public bool AutoStartOnPlay = true;
        public bool DebugControlAllSeats = false;

        [Header("Unity Events")]
        public UnityEvent OnStateUpdated;
        public UnityEvent<RoundResult> OnRoundFinished;

        public GameController Controller { get; private set; }

        private readonly List<ISpeedMahjongView> _views = new List<ISpeedMahjongView>();
        private Coroutine _botCoroutine;

        private void Awake()
        {
            Controller = new GameController(Config);
            Controller.OnStateChanged += HandleStateChanged;
            Controller.OnSwapCompleted += HandleSwapCompleted;
            Controller.OnTileDiscarded += HandleTileDiscarded;
            Controller.OnMeldClaimed += HandleMeldClaimed;
            Controller.OnRoundEnded += HandleRoundEnded;
        }

        private void Start()
        {
            if (AutoStartOnPlay)
            {
                StartNewMatch();
            }
        }

        private void OnDestroy()
        {
            if (Controller == null) return;
            Controller.OnStateChanged -= HandleStateChanged;
            Controller.OnSwapCompleted -= HandleSwapCompleted;
            Controller.OnTileDiscarded -= HandleTileDiscarded;
            Controller.OnMeldClaimed -= HandleMeldClaimed;
            Controller.OnRoundEnded -= HandleRoundEnded;
        }

        public void RegisterView(ISpeedMahjongView view)
        {
            if (view != null && !_views.Contains(view))
            {
                _views.Add(view);
                if (Controller != null && Controller.Phase != GamePhase.Idle)
                {
                    view.RenderState(Controller);
                }
            }
        }

        public void UnregisterView(ISpeedMahjongView view)
        {
            _views.Remove(view);
        }

        public void StartNewMatch()
        {
            StopBotLoop();
            Controller.StartNewMatch(PlayerNames, IsBotFlags);
            ScheduleBotStepIfNeeded();
        }

        public void StartNextRound()
        {
            StopBotLoop();
            Controller.StartNextRound();
            ScheduleBotStepIfNeeded();
        }

        // --- Player Input Commands (Bind to Unity UI Buttons / Tile Click Handlers) ---

        public bool SubmitSwapTile(int seatIndex, int tileId)
        {
            bool ok = Controller.SubmitSwapTile(seatIndex, tileId);
            if (ok) ScheduleBotStepIfNeeded();
            return ok;
        }

        public bool DiscardTile(int seatIndex, int tileId)
        {
            bool ok = Controller.DiscardTile(seatIndex, tileId);
            if (ok) ScheduleBotStepIfNeeded();
            return ok;
        }

        public bool DeclareSelfDrawWin(int seatIndex)
        {
            return Controller.DeclareSelfDrawWin(seatIndex);
        }

        public bool SubmitClaim(int seatIndex, ClaimOption option)
        {
            bool ok = Controller.SubmitClaim(seatIndex, option);
            if (ok) ScheduleBotStepIfNeeded();
            return ok;
        }

        private void ScheduleBotStepIfNeeded()
        {
            if (DebugControlAllSeats) return;
            if (Controller.Phase == GamePhase.RoundOver || Controller.Phase == GamePhase.Idle) return;

            StopBotLoop();
            _botCoroutine = StartCoroutine(BotStepRoutine());
        }

        private void StopBotLoop()
        {
            if (_botCoroutine != null)
            {
                StopCoroutine(_botCoroutine);
                _botCoroutine = null;
            }
        }

        private IEnumerator BotStepRoutine()
        {
            yield return new WaitForSeconds(BotThinkDelaySeconds);
            _botCoroutine = null;

            if (Controller.StepBots(false))
            {
                ScheduleBotStepIfNeeded();
            }
        }

        private void HandleStateChanged(GameController ctrl)
        {
            for (int i = 0; i < _views.Count; i++) _views[i].RenderState(ctrl);
            if (OnStateUpdated != null) OnStateUpdated.Invoke();
        }

        private void HandleSwapCompleted(SwapDirection dir)
        {
            for (int i = 0; i < _views.Count; i++) _views[i].OnSwapCompleted(dir);
        }

        private void HandleTileDiscarded(int seat, Tile tile)
        {
            for (int i = 0; i < _views.Count; i++) _views[i].OnTileDiscarded(seat, tile);
        }

        private void HandleMeldClaimed(int seat, Meld meld)
        {
            for (int i = 0; i < _views.Count; i++) _views[i].OnMeldClaimed(seat, meld);
        }

        private void HandleRoundEnded(RoundResult result)
        {
            StopBotLoop();
            for (int i = 0; i < _views.Count; i++) _views[i].OnRoundEnded(result);
            if (OnRoundFinished != null) OnRoundFinished.Invoke(result);
        }
    }
}
#endif
