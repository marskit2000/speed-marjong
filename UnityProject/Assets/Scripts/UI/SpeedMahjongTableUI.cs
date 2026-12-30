using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SpeedMahjong.Core;
using SpeedMahjong.Unity;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Complete 9:16 portrait mobile uGUI frontend for Speed Mahjong (速雀).
    /// Implements ISpeedMahjongView, supports hot-swappable TileSetSO & TableThemeSO presets,
    /// tracks newly drawn tiles without touching Core, and gates bot turns behind animations.
    /// </summary>
    public class SpeedMahjongTableUI : MonoBehaviour, ISpeedMahjongView
    {
        [Header("Core Bridge")]
        [SerializeField] private SpeedMahjongManager manager;
        [SerializeField] private AudioFeedbackController audioFeedback;

        [Header("Swappable Theme & Skin Presets")]
        [SerializeField] private TileSetSO activeTileSet;
        [SerializeField] private TableThemeSO activeTableTheme;
        [SerializeField] private SoundPackSO activeSoundPack;

        [Header("Prefabs & Shared Visuals")]
        [SerializeField] private TileView tileViewPrefab;
        [SerializeField] private CalloutBannerView calloutBanner;

        [Header("Table Backdrop & HUD")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private UnityEngine.UI.Image feltBackgroundImage;
        [SerializeField] private UnityEngine.UI.Image hudBarImage;
        [SerializeField] private TMP_Text hudRoundText;
        [SerializeField] private TMP_Text hudWallText;
        [SerializeField] private RectTransform bonusTileSlot;
        [SerializeField] private UnityEngine.UI.Button btnPeek;
        [SerializeField] private UnityEngine.UI.Image btnPeekBg;
        [SerializeField] private TMP_Text btnPeekText;
        [SerializeField] private UnityEngine.UI.Button btnControlAll;
        [SerializeField] private UnityEngine.UI.Image btnControlAllBg;
        [SerializeField] private TMP_Text btnControlAllText;
        [SerializeField] private UnityEngine.UI.Button btnMute;
        [SerializeField] private UnityEngine.UI.Image btnMuteBg;
        [SerializeField] private TMP_Text btnMuteText;
        [SerializeField] private UnityEngine.UI.Button btnRules;

        [Header("Opponent Seats (Index 1=Right, 2=Top, 3=Left)")]
        [SerializeField] private SeatPanelRefs[] opponentSeats = new SeatPanelRefs[4];

        [Header("Discard Rivers (Index 0=Bottom, 1=Right, 2=Top, 3=Left)")]
        [SerializeField] private RectTransform[] discardZones = new RectTransform[4];

        [Header("Center Compass Hub")]
        [SerializeField] private UnityEngine.UI.Image compassHubBg;
        [SerializeField] private TMP_Text hubWindText;
        [SerializeField] private TMP_Text hubStatusText;
        [SerializeField] private TMP_Text hubSubText;

        [Header("Live Event Ticker")]
        [SerializeField] private TMP_Text tickerText;
        [SerializeField] private UnityEngine.UI.Button btnLog;

        [Header("Contextual Action Bar")]
        [SerializeField] private UnityEngine.UI.Image actionBarBg;
        [SerializeField] private TMP_Text actionHintText;
        [SerializeField] private RectTransform actionButtonsRow;

        [Header("Bottom Player Dock")]
        [SerializeField] private UnityEngine.UI.Image playerDockBg;
        [SerializeField] private UnityEngine.UI.Image dockBadgeBg;
        [SerializeField] private UnityEngine.UI.Image dockWindChipBg;
        [SerializeField] private TMP_Text dockWindText;
        [SerializeField] private TMP_Text dockNameText;
        [SerializeField] private TMP_Text dockScoreText;
        [SerializeField] private RectTransform dockStatusTagsRow;
        [SerializeField] private RectTransform dockMeldContainer;
        [SerializeField] private UnityEngine.UI.Image dockMeldBg;
        [SerializeField] private RectTransform dockHandContainer;

        [Header("Round Result Modal")]
        [SerializeField] private GameObject resultModalRoot;
        [SerializeField] private CanvasGroup resultModalGroup;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultSubtitleText;
        [SerializeField] private TMP_Text resultFaanBadgeText;
        [SerializeField] private RectTransform resultHandContainer;
        [SerializeField] private RectTransform resultBreakdownContainer;
        [SerializeField] private RectTransform resultScoreboardContainer;
        [SerializeField] private UnityEngine.UI.Button btnNewMatchFromResult;
        [SerializeField] private UnityEngine.UI.Button btnNextRound;

        [Header("Rules Modal")]
        [SerializeField] private GameObject rulesModalRoot;
        [SerializeField] private TMP_Text rulesBodyText;
        [SerializeField] private UnityEngine.UI.Button btnCloseRules;
        [SerializeField] private UnityEngine.UI.Button btnDoneRules;
        [SerializeField] private UnityEngine.UI.Button btnResetMatchInRules;

        [Header("Action Log Modal")]
        [SerializeField] private GameObject logModalRoot;
        [SerializeField] private TMP_Text logBodyText;
        [SerializeField] private UnityEngine.UI.Button btnCloseLog;
        [SerializeField] private UnityEngine.UI.Button btnStepBot;
        [SerializeField] private UnityEngine.UI.Button btnResetFromLog;

        [Header("Pacing")]
        [Range(0.15f, 1.5f)]
        [SerializeField] private float botThinkDelaySeconds = 0.55f;

        [Serializable]
        public class SeatPanelRefs
        {
            public UnityEngine.UI.Image BadgeBg;
            public UnityEngine.UI.Image WindChipBg;
            public TMP_Text WindText;
            public TMP_Text NameText;
            public TMP_Text ScoreText;
            public RectTransform MeldContainer;
            public UnityEngine.UI.Image MeldBg;
            public RectTransform HandContainer;
        }

        // UI state
        private bool _peekAll;
        private bool _controlAll;
        private int _selectedTileId = -1;
        private int _lastDrawnTileId = -1;
        private int _latestDiscardTileId = -1;
        private int _latestDiscardSeat = -1;
        private int _lastResultShownRound = -1;
        private bool _isPresentationBusy;
        private Coroutine _botCoroutine;
        private readonly HashSet<int>[] _previousHandIds = new HashSet<int>[4];
        private readonly Dictionary<int, TileView> _dockHandViews = new Dictionary<int, TileView>();

        // Tile dimensions in 1080x1920 reference pixels
        private static readonly Vector2 HandTileSize = new Vector2(146f, 195f);
        private static readonly Vector2 DockMeldTileSize = new Vector2(92f, 123f);
        private static readonly Vector2 OppTopTileSize = new Vector2(58f, 77f);
        private static readonly Vector2 OppSideTileSize = new Vector2(52f, 69f);
        private static readonly Vector2 DiscardTileSize = new Vector2(58f, 77f);
        private static readonly Vector2 BonusHudTileSize = new Vector2(56f, 75f);
        private static readonly Vector2 ResultTileSize = new Vector2(92f, 123f);

        private void Awake()
        {
            for (int i = 0; i < 4; i++) _previousHandIds[i] = new HashSet<int>();
            WireStaticButtons();
            HideAllModals();
        }

        private void Start()
        {
            ApplyTheme();

            if (manager == null) manager = FindAnyObjectByType<SpeedMahjongManager>();
            if (manager != null)
            {
                // Let this presentation controller own bot pacing so bots wait for animations/banners
                manager.DebugControlAllSeats = true;
                manager.RegisterView(this);

                if (manager.Controller != null && manager.Controller.Phase == GamePhase.Idle)
                {
                    StartFreshMatch();
                }
                else
                {
                    RenderState(manager.Controller);
                    ScheduleBotTurnIfNeeded();
                }
            }
        }

        private void OnDestroy()
        {
            if (manager != null) manager.UnregisterView(this);
        }

        /// <summary>
        /// Swap TileSetSO and/or TableThemeSO at runtime to immediately restyle the entire table.
        /// </summary>
        public void SetTheme(TileSetSO tileSet, TableThemeSO tableTheme, SoundPackSO soundPack = null)
        {
            if (tileSet != null) activeTileSet = tileSet;
            if (tableTheme != null) activeTableTheme = tableTheme;
            if (soundPack != null) activeSoundPack = soundPack;
            ApplyTheme();
            if (manager != null && manager.Controller != null && manager.Controller.Phase != GamePhase.Idle)
            {
                RenderState(manager.Controller);
            }
        }

        public void ApplyTheme()
        {
            if (audioFeedback != null && activeSoundPack != null)
            {
                audioFeedback.SoundPack = activeSoundPack;
            }
            if (activeTableTheme == null) return;

            if (mainCamera != null) mainCamera.backgroundColor = activeTableTheme.CameraBackdrop;
            if (feltBackgroundImage != null)
            {
                if (activeTableTheme.FeltBackground != null) feltBackgroundImage.sprite = activeTableTheme.FeltBackground;
                feltBackgroundImage.color = activeTableTheme.FeltTint;
            }
            if (hudBarImage != null) hudBarImage.color = activeTableTheme.PanelDark;
            if (actionBarBg != null) actionBarBg.color = activeTableTheme.PanelDark;
            if (playerDockBg != null) playerDockBg.color = activeTableTheme.PanelDockTop;
            if (compassHubBg != null) compassHubBg.color = activeTableTheme.CompassHubBg;

            UpdateToggleButtonVisuals();
        }

        // --- ISpeedMahjongView Implementation ---

        public void RenderState(GameController ctrl)
        {
            if (ctrl == null || ctrl.Players == null || ctrl.Players[0] == null) return;

            DetectDrawnTile(ctrl);
            int controlledSeat = GetControlledSeat(ctrl);

            // Top HUD
            if (hudRoundText != null) hudRoundText.text = $"R{ctrl.RoundNumber} · 第{ctrl.RoundNumber}局";
            if (hudWallText != null) hudWallText.text = $"牌山 {ctrl.LiveWallCount}";
            RenderBonusTile(ctrl);

            // Seats, Discards, Center Hub, Action Bar, Bottom Dock
            RenderOpponentSeats(ctrl, controlledSeat);
            RenderDiscards(ctrl);
            RenderCenterHub(ctrl);
            RenderActionBar(ctrl, controlledSeat);
            RenderPlayerDock(ctrl, controlledSeat);
            RenderTicker(ctrl, controlledSeat);

            if (logModalRoot != null && logModalRoot.activeSelf)
            {
                RefreshLogModalText(ctrl);
            }
        }

        public void OnSwapCompleted(SwapDirection direction)
        {
            _selectedTileId = -1;
            _lastDrawnTileId = -1;
            if (audioFeedback != null) audioFeedback.PlaySwap();
            if (calloutBanner != null)
            {
                string dirCn = GetSwapDirectionChinese(direction);
                string dirEn = direction.ToString();
                StartPresentationGate(calloutBanner.Show("開局換牌", $"1-Tile Swap · {dirCn} ({dirEn})",
                    activeTableTheme != null ? activeTableTheme.BtnPrimaryBg : new Color(0.95f, 0.62f, 0.04f, 0.96f), 0.62f));
            }
        }

        public void OnTileDiscarded(int seatIndex, Tile tile)
        {
            _latestDiscardSeat = seatIndex;
            _latestDiscardTileId = tile.Id;
            _lastDrawnTileId = -1;
            if (audioFeedback != null) audioFeedback.PlayDiscard();
        }

        public void OnMeldClaimed(int seatIndex, Meld meld)
        {
            _lastDrawnTileId = -1;
            _latestDiscardTileId = -1;
            if (audioFeedback != null) audioFeedback.PlayMeld();
            if (calloutBanner != null && manager != null && manager.Controller != null)
            {
                string who = manager.Controller.Players[seatIndex].Name;
                bool isPung = meld.Type == MeldType.Pung;
                Color bg = activeTableTheme != null
                    ? (isPung ? activeTableTheme.BtnPungBg : activeTableTheme.BtnChowBg)
                    : (isPung ? new Color(0.05f, 0.65f, 0.91f, 0.95f) : new Color(0.06f, 0.72f, 0.51f, 0.95f));
                StartPresentationGate(calloutBanner.Show(isPung ? "碰！PUNG" : "上！CHOW", who, bg, 0.65f));
            }
        }

        public void OnRoundEnded(RoundResult result)
        {
            StopBotCoroutine();
            _selectedTileId = -1;
            if (manager == null || manager.Controller == null) return;

            if (result.IsDraw)
            {
                if (audioFeedback != null) audioFeedback.PlayExhaustiveDraw();
            }
            else
            {
                if (audioFeedback != null) audioFeedback.PlayWin();
            }

            StartCoroutine(ShowRoundEndSequence(manager.Controller, result));
        }

        // --- Public UI Actions (also callable from tests/debug) ---

        public void StartFreshMatch()
        {
            StopBotCoroutine();
            HideAllModals();
            _selectedTileId = -1;
            _lastDrawnTileId = -1;
            _latestDiscardTileId = -1;
            _latestDiscardSeat = -1;
            _lastResultShownRound = -1;
            ClearHandSnapshots();

            if (manager != null)
            {
                manager.StartNewMatch();
                ScheduleBotTurnIfNeeded();
            }
        }

        public void StartNextRound()
        {
            StopBotCoroutine();
            if (resultModalRoot != null) resultModalRoot.SetActive(false);
            _selectedTileId = -1;
            _lastDrawnTileId = -1;
            _latestDiscardTileId = -1;
            _latestDiscardSeat = -1;
            ClearHandSnapshots();

            if (manager != null)
            {
                manager.StartNextRound();
                ScheduleBotTurnIfNeeded();
            }
        }

        public void TogglePeek()
        {
            if (audioFeedback != null) audioFeedback.PlayButton();
            _peekAll = !_peekAll;
            UpdateToggleButtonVisuals();
            if (manager != null && manager.Controller != null) RenderState(manager.Controller);
        }

        public void ToggleControlAll()
        {
            if (audioFeedback != null) audioFeedback.PlayButton();
            _controlAll = !_controlAll;
            _selectedTileId = -1;
            StopBotCoroutine();
            UpdateToggleButtonVisuals();
            if (manager != null && manager.Controller != null) RenderState(manager.Controller);
            if (!_controlAll) ScheduleBotTurnIfNeeded();
        }

        public void ToggleMute()
        {
            if (audioFeedback == null) return;
            audioFeedback.Muted = !audioFeedback.Muted;
            if (!audioFeedback.Muted) audioFeedback.PlayButton();
            UpdateToggleButtonVisuals();
        }

        public void OpenRulesModal()
        {
            if (audioFeedback != null) audioFeedback.PlayButton();
            if (rulesBodyText != null && string.IsNullOrEmpty(rulesBodyText.text))
            {
                rulesBodyText.text = BuildRulesSummaryText();
            }
            if (rulesModalRoot != null) rulesModalRoot.SetActive(true);
        }

        public void OpenLogModal()
        {
            if (audioFeedback != null) audioFeedback.PlayButton();
            if (manager != null && manager.Controller != null) RefreshLogModalText(manager.Controller);
            if (logModalRoot != null) logModalRoot.SetActive(true);
        }

        public void OpenResultModal()
        {
            if (manager == null || manager.Controller == null || manager.Controller.LastRoundResult == null) return;
            PopulateResultModal(manager.Controller, manager.Controller.LastRoundResult);
            if (resultModalRoot != null)
            {
                resultModalRoot.SetActive(true);
                if (resultModalGroup != null)
                {
                    StartCoroutine(UiTween.FadeCanvasGroup(resultModalGroup, 0f, 1f, 0.22f));
                }
            }
        }

        // --- Rendering Details ---

        private void RenderBonusTile(GameController ctrl)
        {
            if (bonusTileSlot == null || tileViewPrefab == null) return;
            ClearChildren(bonusTileSlot);
            if (!ctrl.Config.EnableBonusTile) return;

            TileView tv = Instantiate(tileViewPrefab, bonusTileSlot);
            tv.Configure(activeTileSet, ctrl.BonusTile, true, true, false, false, false, false, BonusHudTileSize);
        }

        private void RenderOpponentSeats(GameController ctrl, int controlledSeat)
        {
            bool revealAll = _peekAll || _controlAll || ctrl.Phase == GamePhase.RoundOver;

            for (int seatIdx = 1; seatIdx <= 3; seatIdx++)
            {
                if (seatIdx >= opponentSeats.Length || opponentSeats[seatIdx] == null) continue;
                SeatPanelRefs refs = opponentSeats[seatIdx];
                PlayerState p = ctrl.Players[seatIdx];

                bool isDealer = seatIdx == ctrl.DealerSeat;
                bool isActive = (ctrl.Phase == GamePhase.PlayerTurn && ctrl.CurrentSeat == seatIdx) ||
                                (ctrl.Phase == GamePhase.ClaimWindow && ctrl.PendingDiscard != null &&
                                 ctrl.PendingDiscard.OptionsBySeat.ContainsKey(seatIdx) &&
                                 !ctrl.PendingDiscard.ChosenBySeat.ContainsKey(seatIdx));

                if (refs.WindText != null) refs.WindText.text = TileCatalog.GetWindChinese(p.Wind);
                if (refs.WindChipBg != null && activeTableTheme != null)
                {
                    refs.WindChipBg.color = isDealer ? activeTableTheme.DealerWindBg : activeTableTheme.DefaultWindBg;
                }
                if (refs.NameText != null)
                {
                    string prefix = (_controlAll && seatIdx == controlledSeat) ? "★ " : "";
                    refs.NameText.text = prefix + p.Name;
                }
                if (refs.ScoreText != null) refs.ScoreText.text = p.Score.ToString();
                if (refs.BadgeBg != null && activeTableTheme != null)
                {
                    refs.BadgeBg.color = isActive ? activeTableTheme.BonusPillBg : activeTableTheme.PanelDark;
                }

                Vector2 tileSize = seatIdx == 2 ? OppTopTileSize : OppSideTileSize;

                // Exposed meld
                if (refs.MeldContainer != null)
                {
                    ClearChildren(refs.MeldContainer);
                    bool hasMeld = p.ExposedMeld != null;
                    refs.MeldContainer.gameObject.SetActive(hasMeld);
                    if (refs.MeldBg != null) refs.MeldBg.enabled = hasMeld;
                    if (hasMeld)
                    {
                        for (int i = 0; i < p.ExposedMeld.Tiles.Count; i++)
                        {
                            Tile t = p.ExposedMeld.Tiles[i];
                            bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                            bool isSeatWind = t.Kind == TileCatalog.WindToTileKind(p.Wind);
                            TileView tv = Instantiate(tileViewPrefab, refs.MeldContainer);
                            tv.Configure(activeTileSet, t, true, isBonus, isSeatWind, false, false, false, tileSize);
                        }
                    }
                }

                // Hand tiles
                if (refs.HandContainer != null)
                {
                    ClearChildren(refs.HandContainer);
                    for (int i = 0; i < p.Hand.Count; i++)
                    {
                        Tile t = p.Hand[i];
                        bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                        bool isSeatWind = t.Kind == TileCatalog.WindToTileKind(p.Wind);
                        TileView tv = Instantiate(tileViewPrefab, refs.HandContainer);
                        tv.Configure(activeTileSet, t, revealAll, isBonus, isSeatWind, false, false, false, tileSize);
                    }
                }
            }
        }

        private void RenderDiscards(GameController ctrl)
        {
            int claimDiscardId = (ctrl.Phase == GamePhase.ClaimWindow && ctrl.PendingDiscard != null)
                ? ctrl.PendingDiscard.DiscardedTile.Id
                : -1;

            for (int s = 0; s < 4; s++)
            {
                if (s >= discardZones.Length || discardZones[s] == null) continue;
                ClearChildren(discardZones[s]);
                PlayerState p = ctrl.Players[s];

                for (int i = 0; i < p.Discards.Count; i++)
                {
                    Tile t = p.Discards[i];
                    bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                    bool isLatest = t.Id == claimDiscardId ||
                                    (claimDiscardId < 0 && t.Id == _latestDiscardTileId && s == _latestDiscardSeat && i == p.Discards.Count - 1);

                    TileView tv = Instantiate(tileViewPrefab, discardZones[s]);
                    tv.Configure(activeTileSet, t, true, isBonus, false, false, isLatest, false, DiscardTileSize);
                    if (isLatest) tv.PlayPopIn(0.20f);
                }
            }
        }

        private void RenderCenterHub(GameController ctrl)
        {
            PlayerState active = ctrl.Players[ctrl.CurrentSeat];
            if (hubWindText != null) hubWindText.text = TileCatalog.GetWindChinese(active.Wind);

            if (ctrl.Phase == GamePhase.PreTurnSwap)
            {
                if (hubStatusText != null) hubStatusText.text = "開局換牌";
                if (hubSubText != null) hubSubText.text = $"{GetSwapDirectionChinese(ctrl.CurrentSwapDirection)} · {ctrl.CurrentSwapDirection}";
            }
            else if (ctrl.Phase == GamePhase.ClaimWindow)
            {
                if (hubStatusText != null) hubStatusText.text = "搶牌窗口";
                if (hubSubText != null) hubSubText.text = "Claim Window";
            }
            else if (ctrl.Phase == GamePhase.RoundOver)
            {
                bool isDraw = ctrl.LastRoundResult != null && ctrl.LastRoundResult.IsDraw;
                if (hubStatusText != null) hubStatusText.text = isDraw ? "流局 Draw" : "食糊 Win";
                if (hubSubText != null) hubSubText.text = $"R{ctrl.RoundNumber} End";
            }
            else
            {
                if (hubStatusText != null) hubStatusText.text = active.Name;
                if (hubSubText != null) hubSubText.text = $"{TileCatalog.GetWindEnglish(active.Wind)} Turn";
            }
        }

        private void RenderActionBar(GameController ctrl, int controlledSeat)
        {
            if (actionButtonsRow != null) ClearChildren(actionButtonsRow);
            PlayerState p = ctrl.Players[controlledSeat];
            if (actionHintText != null && activeTableTheme != null) actionHintText.color = activeTableTheme.TextPrimary;

            if (ctrl.Phase == GamePhase.PreTurnSwap)
            {
                if (p.PendingSwapTileId >= 0)
                {
                    if (actionHintText != null) actionHintText.text = "已揀牌，等待其他玩家換牌…  Waiting for swap…";
                    return;
                }

                string dirCn = GetSwapDirectionChinese(ctrl.CurrentSwapDirection);
                if (actionHintText != null)
                {
                    actionHintText.text = $"開局換牌（{dirCn} / {ctrl.CurrentSwapDirection}）：揀選 1 張手牌交換";
                }

                bool canConfirm = _selectedTileId >= 0 && HasTileId(p.Hand, _selectedTileId);
                SpawnActionButton(
                    "確認換牌 Swap",
                    activeTableTheme != null ? activeTableTheme.BtnPrimaryBg : Color.yellow,
                    activeTableTheme != null ? activeTableTheme.TextDarkOnGold : Color.black,
                    canConfirm,
                    () => ConfirmSwap(controlledSeat));
                return;
            }

            if (ctrl.Phase == GamePhase.ClaimWindow && ctrl.PendingDiscard != null)
            {
                bool hasOpts = ctrl.PendingDiscard.OptionsBySeat.TryGetValue(controlledSeat, out List<ClaimOption> opts);
                bool alreadyChosen = ctrl.PendingDiscard.ChosenBySeat.ContainsKey(controlledSeat);
                if (!hasOpts || alreadyChosen)
                {
                    if (actionHintText != null) actionHintText.text = "等待對手決定…  Waiting for claims…";
                    return;
                }

                Tile disc = ctrl.PendingDiscard.DiscardedTile;
                if (actionHintText != null)
                {
                    actionHintText.text = $"可搶牌：{TileCatalog.GetChineseName(disc.Kind)} ({TileCatalog.GetShortEnglishName(disc.Kind)})";
                }

                for (int i = 0; i < opts.Count; i++)
                {
                    ClaimOption opt = opts[i];
                    string label;
                    Color bg;
                    Color fg = Color.white;

                    if (opt.Action == ClaimActionType.Win)
                    {
                        int faan = opt.WinPreview != null ? opt.WinPreview.TotalFaan : 2;
                        label = $"食糊 WIN (+{faan}番)";
                        bg = activeTableTheme != null ? activeTableTheme.BtnWinBg : Color.red;
                    }
                    else if (opt.Action == ClaimActionType.Pung)
                    {
                        label = "碰 Pung";
                        bg = activeTableTheme != null ? activeTableTheme.BtnPungBg : Color.cyan;
                    }
                    else if (opt.Action == ClaimActionType.Chow)
                    {
                        string chowDesc = FormatChowOptionLabel(p.Hand, disc, opt);
                        label = $"上 Chow ({chowDesc})";
                        bg = activeTableTheme != null ? activeTableTheme.BtnChowBg : Color.green;
                    }
                    else
                    {
                        label = "過 Pass";
                        bg = activeTableTheme != null ? activeTableTheme.BtnSecondaryBg : Color.gray;
                    }

                    ClaimOption capturedOpt = opt;
                    SpawnActionButton(label, bg, fg, true, () =>
                    {
                        if (audioFeedback != null) audioFeedback.PlayButton();
                        _selectedTileId = -1;
                        manager.SubmitClaim(controlledSeat, capturedOpt);
                        ScheduleBotTurnIfNeeded();
                    });
                }
                return;
            }

            if (ctrl.Phase == GamePhase.PlayerTurn)
            {
                if (ctrl.CurrentSeat != controlledSeat)
                {
                    if (actionHintText != null)
                    {
                        actionHintText.text = $"輪到 {ctrl.Players[ctrl.CurrentSeat].Name} 思考中…";
                    }
                    return;
                }

                HandEvaluation selfWin = ctrl.GetSelfDrawWinEvaluation(controlledSeat);
                if (selfWin.IsComplete && selfWin.MeetsMinimumFaan)
                {
                    SpawnActionButton(
                        $"自摸 SELF-DRAW (+{selfWin.TotalFaan}番)",
                        activeTableTheme != null ? activeTableTheme.BtnWinBg : Color.red,
                        Color.white,
                        true,
                        () =>
                        {
                            _selectedTileId = -1;
                            manager.DeclareSelfDrawWin(controlledSeat);
                        });
                }

                int selIdx = FindTileIndex(p.Hand, _selectedTileId);
                if (selIdx >= 0)
                {
                    Tile selectedTile = p.Hand[selIdx];
                    UpdateDiscardPreviewHint(ctrl, p, selectedTile);

                    SpawnActionButton(
                        "打出 Discard",
                        activeTableTheme != null ? activeTableTheme.BtnPrimaryBg : Color.yellow,
                        activeTableTheme != null ? activeTableTheme.TextDarkOnGold : Color.black,
                        true,
                        () => ConfirmDiscard(controlledSeat));
                }
                else
                {
                    if (actionHintText != null)
                    {
                        actionHintText.text = "輪到你出牌 · 輕按一次預覽聽牌，再按一下打出";
                    }
                }
                return;
            }

            if (ctrl.Phase == GamePhase.RoundOver)
            {
                if (actionHintText != null) actionHintText.text = $"第 {ctrl.RoundNumber} 局結束 · Round Over";
                SpawnActionButton(
                    "查看結算 / 下一局 View Result",
                    activeTableTheme != null ? activeTableTheme.BtnPrimaryBg : Color.yellow,
                    activeTableTheme != null ? activeTableTheme.TextDarkOnGold : Color.black,
                    true,
                    OpenResultModal);
            }
        }

        private void RenderPlayerDock(GameController ctrl, int controlledSeat)
        {
            PlayerState p = ctrl.Players[controlledSeat];
            bool isDealer = controlledSeat == ctrl.DealerSeat;
            bool canSwap = ctrl.Phase == GamePhase.PreTurnSwap && p.PendingSwapTileId < 0;
            bool canDiscard = ctrl.Phase == GamePhase.PlayerTurn && ctrl.CurrentSeat == controlledSeat;
            bool interactive = canSwap || canDiscard;

            if (dockWindText != null) dockWindText.text = TileCatalog.GetWindChinese(p.Wind);
            if (dockWindChipBg != null && activeTableTheme != null)
            {
                dockWindChipBg.color = isDealer ? activeTableTheme.DealerWindBg : activeTableTheme.DefaultWindBg;
            }
            if (dockNameText != null) dockNameText.text = $"{p.Name} ({TileCatalog.GetWindEnglish(p.Wind)})";
            if (dockScoreText != null) dockScoreText.text = $"{p.Score} pts";
            if (dockBadgeBg != null && activeTableTheme != null)
            {
                dockBadgeBg.color = interactive ? activeTableTheme.BonusPillBg : activeTableTheme.PanelDark;
            }

            // Status tags
            if (dockStatusTagsRow != null)
            {
                ClearChildren(dockStatusTagsRow);
                bool isReady = ScoringEngine.IsReady(p, ctrl.BonusTileKind, ctrl.Config);
                bool isFuriten = ScoringEngine.IsFuriten(p, ctrl.BonusTileKind, false, ctrl.Config);

                if (_controlAll)
                {
                    SpawnStatusTag($"操控 Seat {controlledSeat}",
                        activeTableTheme != null ? activeTableTheme.TagControlBg : Color.blue,
                        new Color(0.49f, 0.83f, 0.99f, 1f));
                }
                if (isReady)
                {
                    SpawnStatusTag("叫糊 Ready",
                        activeTableTheme != null ? activeTableTheme.TagReadyBg : Color.green,
                        activeTableTheme != null ? activeTableTheme.TextPositive : Color.green);
                }
                if (isFuriten)
                {
                    SpawnStatusTag("振聽 Furiten",
                        activeTableTheme != null ? activeTableTheme.TagDangerBg : Color.red,
                        activeTableTheme != null ? activeTableTheme.TextWarn : Color.red);
                }
                if (p.PassLocked)
                {
                    SpawnStatusTag("過水 Pass-Lock",
                        activeTableTheme != null ? activeTableTheme.TagDangerBg : Color.red,
                        activeTableTheme != null ? activeTableTheme.TextWarn : Color.red);
                }
            }

            // Dock exposed meld
            if (dockMeldContainer != null)
            {
                ClearChildren(dockMeldContainer);
                bool hasMeld = p.ExposedMeld != null;
                dockMeldContainer.gameObject.SetActive(hasMeld);
                if (dockMeldBg != null) dockMeldBg.enabled = hasMeld;
                if (hasMeld)
                {
                    for (int i = 0; i < p.ExposedMeld.Tiles.Count; i++)
                    {
                        Tile t = p.ExposedMeld.Tiles[i];
                        bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                        bool isSeatWind = t.Kind == TileCatalog.WindToTileKind(p.Wind);
                        TileView tv = Instantiate(tileViewPrefab, dockMeldContainer);
                        tv.Configure(activeTileSet, t, true, isBonus, isSeatWind, false, false, false, DockMeldTileSize);
                    }
                }
            }

            // Dock hand tiles (separate newly drawn tile cleanly on the right)
            if (dockHandContainer != null)
            {
                ClearChildren(dockHandContainer);
                _dockHandViews.Clear();

                List<Tile> ordered = new List<Tile>(p.Hand);
                Tile? drawnTile = null;
                if (canDiscard && _lastDrawnTileId >= 0)
                {
                    int idx = FindTileIndex(ordered, _lastDrawnTileId);
                    if (idx >= 0)
                    {
                        drawnTile = ordered[idx];
                        ordered.RemoveAt(idx);
                    }
                }
                ordered.Sort();
                if (drawnTile.HasValue) ordered.Add(drawnTile.Value);

                for (int i = 0; i < ordered.Count; i++)
                {
                    Tile t = ordered[i];
                    bool isDrawnSlot = drawnTile.HasValue && i == ordered.Count - 1;
                    if (isDrawnSlot)
                    {
                        // Small horizontal spacer before the newly drawn tile
                        GameObject spacer = new GameObject("DrawnGap", typeof(RectTransform), typeof(LayoutElement));
                        spacer.transform.SetParent(dockHandContainer, false);
                        LayoutElement le = spacer.GetComponent<LayoutElement>();
                        le.minWidth = 22f;
                        le.preferredWidth = 22f;
                    }

                    bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                    bool isSeatWind = t.Kind == TileCatalog.WindToTileKind(p.Wind);
                    bool isSelected = t.Id == _selectedTileId;

                    TileView tv = Instantiate(tileViewPrefab, dockHandContainer);
                    tv.Configure(
                        activeTileSet,
                        t,
                        true,
                        isBonus,
                        isSeatWind,
                        isSelected,
                        false,
                        interactive,
                        HandTileSize,
                        id => OnHandTileTapped(controlledSeat, id, canSwap, canDiscard));

                    _dockHandViews[t.Id] = tv;
                    if (isDrawnSlot) tv.PlayDrawSlideIn(0.22f);
                }
            }
        }

        private void RenderTicker(GameController ctrl, int controlledSeat)
        {
            if (tickerText == null) return;
            string latest = ctrl.ActionLog.Count > 0 ? ctrl.ActionLog[ctrl.ActionLog.Count - 1] : "歡迎來到 速雀 Speed Mahjong";
            PlayerState p = ctrl.Players[controlledSeat];
            string swapMemo = (p.HasLastSentSwapTile && p.HasLastReceivedSwapTile)
                ? $"  [換:{TileCatalog.GetChineseName(p.LastSentSwapTile.Kind)}→{TileCatalog.GetChineseName(p.LastReceivedSwapTile.Kind)}]"
                : "";
            tickerText.text = latest + swapMemo;
        }

        // --- Interactions ---

        private void OnHandTileTapped(int seatIndex, int tileId, bool canSwap, bool canDiscard)
        {
            if (_selectedTileId == tileId)
            {
                if (canSwap) ConfirmSwap(seatIndex);
                else if (canDiscard) ConfirmDiscard(seatIndex);
                return;
            }

            if (audioFeedback != null) audioFeedback.PlaySelect();
            int prevSelected = _selectedTileId;
            _selectedTileId = tileId;

            if (_dockHandViews.TryGetValue(prevSelected, out TileView prevView)) prevView.SetSelectedAnimated(false);
            if (_dockHandViews.TryGetValue(tileId, out TileView newView)) newView.SetSelectedAnimated(true);

            if (manager != null && manager.Controller != null)
            {
                RenderActionBar(manager.Controller, seatIndex);
            }
        }

        private void ConfirmSwap(int seatIndex)
        {
            if (_selectedTileId < 0 || manager == null) return;
            int chosen = _selectedTileId;
            _selectedTileId = -1;
            if (audioFeedback != null) audioFeedback.PlayButton();
            manager.SubmitSwapTile(seatIndex, chosen);
            ScheduleBotTurnIfNeeded();
        }

        private void ConfirmDiscard(int seatIndex)
        {
            if (_selectedTileId < 0 || manager == null) return;
            int chosen = _selectedTileId;
            _selectedTileId = -1;
            manager.DiscardTile(seatIndex, chosen);
            ScheduleBotTurnIfNeeded();
        }

        private void UpdateDiscardPreviewHint(GameController ctrl, PlayerState p, Tile selectedTile)
        {
            if (actionHintText == null) return;

            PlayerState sim = new PlayerState(p.SeatIndex, p.Name, p.IsBot, p.Score);
            sim.Wind = p.Wind;
            sim.ExposedMeld = p.ExposedMeld;
            for (int i = 0; i < p.Hand.Count; i++)
            {
                if (p.Hand[i].Id != selectedTile.Id) sim.Hand.Add(p.Hand[i]);
            }
            sim.Discards.AddRange(p.Discards);
            sim.Discards.Add(selectedTile);

            List<TileKind> discardWaits = ScoringEngine.GetWinningWaits(sim, ctrl.BonusTileKind, false, false, ctrl.Config);
            List<TileKind> selfWaits = ScoringEngine.GetWinningWaits(sim, ctrl.BonusTileKind, true, false, ctrl.Config);
            bool furiten = ScoringEngine.IsFuriten(sim, ctrl.BonusTileKind, false, ctrl.Config);

            if (discardWaits.Count > 0)
            {
                string waitStr = JoinTileNames(discardWaits);
                if (furiten)
                {
                    if (activeTableTheme != null) actionHintText.color = activeTableTheme.TextWarn;
                    actionHintText.text = $"⚠ 打出後振聽（僅可自摸：{waitStr}）";
                }
                else
                {
                    if (activeTableTheme != null) actionHintText.color = activeTableTheme.TextPositive;
                    actionHintText.text = $"叫糊 Ready：{waitStr}";
                }
            }
            else if (selfWaits.Count > 0)
            {
                string waitStr = JoinTileNames(selfWaits);
                actionHintText.text = $"僅限自摸（1實番）：{waitStr}";
            }
            else
            {
                actionHintText.text = $"再按一下或點「打出」棄掉 {TileCatalog.GetChineseName(selectedTile.Kind)} ({TileCatalog.GetShortEnglishName(selectedTile.Kind)})";
            }
        }

        // --- Animation-Gated Bot Pacing ---

        private void StartPresentationGate(Coroutine bannerCoroutine)
        {
            StartCoroutine(PresentationGateRoutine(bannerCoroutine));
        }

        private IEnumerator PresentationGateRoutine(Coroutine bannerCoroutine)
        {
            _isPresentationBusy = true;
            yield return bannerCoroutine;
            _isPresentationBusy = false;
            ScheduleBotTurnIfNeeded();
        }

        private IEnumerator ShowRoundEndSequence(GameController ctrl, RoundResult res)
        {
            _isPresentationBusy = true;
            if (calloutBanner != null)
            {
                if (res.IsDraw)
                {
                    yield return calloutBanner.Show("流局！DRAW", "牌山已盡 · Exhaustive Draw",
                        activeTableTheme != null ? activeTableTheme.PanelDark : Color.gray, 0.85f);
                }
                else
                {
                    string winnerName = ctrl.Players[res.WinnerSeat].Name;
                    string title = res.IsSelfDraw ? "自摸！SELF-DRAW" : "食糊！WIN";
                    yield return calloutBanner.Show(title, $"{winnerName} · {res.Evaluation.TotalFaan} 番 Faan",
                        activeTableTheme != null ? activeTableTheme.BtnWinBg : Color.red, 0.95f);
                }
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.35f);
            }

            _isPresentationBusy = false;
            if (_lastResultShownRound != ctrl.RoundNumber)
            {
                _lastResultShownRound = ctrl.RoundNumber;
                OpenResultModal();
            }
        }

        private void ScheduleBotTurnIfNeeded()
        {
            StopBotCoroutine();
            if (_controlAll || _isPresentationBusy || manager == null || manager.Controller == null) return;

            GameController ctrl = manager.Controller;
            if (ctrl.Phase == GamePhase.RoundOver || ctrl.Phase == GamePhase.Idle) return;
            if (!AnyBotNeedsToAct(ctrl)) return;

            _botCoroutine = StartCoroutine(BotStepRoutine());
        }

        private void StopBotCoroutine()
        {
            if (_botCoroutine != null)
            {
                StopCoroutine(_botCoroutine);
                _botCoroutine = null;
            }
        }

        private IEnumerator BotStepRoutine()
        {
            yield return new WaitForSecondsRealtime(botThinkDelaySeconds);
            _botCoroutine = null;
            if (_controlAll || _isPresentationBusy || manager == null || manager.Controller == null) yield break;

            if (manager.Controller.StepBots(false))
            {
                ScheduleBotTurnIfNeeded();
            }
        }

        private static bool AnyBotNeedsToAct(GameController ctrl)
        {
            if (ctrl.Phase == GamePhase.PreTurnSwap)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (ctrl.Players[i].IsBot && ctrl.Players[i].PendingSwapTileId < 0) return true;
                }
                return false;
            }
            if (ctrl.Phase == GamePhase.PlayerTurn)
            {
                return ctrl.Players[ctrl.CurrentSeat].IsBot;
            }
            if (ctrl.Phase == GamePhase.ClaimWindow && ctrl.PendingDiscard != null)
            {
                foreach (int seat in ctrl.PendingDiscard.OptionsBySeat.Keys)
                {
                    if (ctrl.Players[seat].IsBot && !ctrl.PendingDiscard.ChosenBySeat.ContainsKey(seat)) return true;
                }
            }
            return false;
        }

        // --- Modal Population ---

        private void PopulateResultModal(GameController ctrl, RoundResult res)
        {
            if (resultHandContainer != null) ClearChildren(resultHandContainer);
            if (resultBreakdownContainer != null) ClearChildren(resultBreakdownContainer);
            if (resultScoreboardContainer != null) ClearChildren(resultScoreboardContainer);

            if (res.IsDraw)
            {
                if (resultTitleText != null) resultTitleText.text = "流局 · Exhaustive Draw";
                if (resultSubtitleText != null) resultSubtitleText.text = "牌山已盡 · 聽牌費結算（莊家連莊）";
                if (resultFaanBadgeText != null) resultFaanBadgeText.text = "流局";

                if (resultHandContainer != null)
                {
                    for (int s = 0; s < 4; s++)
                    {
                        string status = res.ReadySeats[s] ? "叫糊 Ready" : "未聽";
                        Color col = res.ReadySeats[s]
                            ? (activeTableTheme != null ? activeTableTheme.TextPositive : Color.green)
                            : (activeTableTheme != null ? activeTableTheme.TextMuted : Color.gray);
                        SpawnSimpleText(resultHandContainer, $"{ctrl.Players[s].Name}\n{status}", 24, col, TextAlignmentOptions.Center);
                    }
                }
                SpawnBreakdownRow("聽牌費 · Ready Bonus", $"±{ctrl.Config.ReadyBonusPerPair} pt / pair", false);
            }
            else
            {
                PlayerState winner = ctrl.Players[res.WinnerSeat];
                HandEvaluation ev = res.Evaluation;
                if (resultTitleText != null) resultTitleText.text = res.IsSelfDraw ? "自摸！Self-Draw" : "食糊！Discard Win";
                if (resultSubtitleText != null)
                {
                    string fromStr = res.IsSelfDraw
                        ? $"{winner.Name} 自摸贏三家"
                        : $"{winner.Name} 食 {ctrl.Players[res.DiscarderSeat].Name} 出銃";
                    resultSubtitleText.text = fromStr + (res.DealerContinues ? " · 連莊" : "");
                }
                if (resultFaanBadgeText != null) resultFaanBadgeText.text = $"{ev.TotalFaan} 番";

                if (resultHandContainer != null && ev.WinningMeld != null)
                {
                    for (int i = 0; i < ev.WinningMeld.Tiles.Count; i++)
                    {
                        Tile t = ev.WinningMeld.Tiles[i];
                        bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                        bool isSeatWind = t.Kind == TileCatalog.WindToTileKind(winner.Wind);
                        TileView tv = Instantiate(tileViewPrefab, resultHandContainer);
                        tv.Configure(activeTileSet, t, true, isBonus, isSeatWind, false, false, false, ResultTileSize);
                    }

                    GameObject gap = new GameObject("PairGap", typeof(RectTransform), typeof(LayoutElement));
                    gap.transform.SetParent(resultHandContainer, false);
                    gap.GetComponent<LayoutElement>().minWidth = 24f;

                    for (int i = 0; i < ev.WinningPair.Count; i++)
                    {
                        Tile t = ev.WinningPair[i];
                        bool isBonus = ctrl.Config.EnableBonusTile && t.Kind == ctrl.BonusTileKind;
                        bool isSeatWind = t.Kind == TileCatalog.WindToTileKind(winner.Wind);
                        TileView tv = Instantiate(tileViewPrefab, resultHandContainer);
                        tv.Configure(activeTileSet, t, true, isBonus, isSeatWind, false, false, false, ResultTileSize);
                    }
                }

                for (int i = 0; i < ev.Breakdown.Count; i++)
                {
                    FaanItem item = ev.Breakdown[i];
                    SpawnBreakdownRow($"{item.ChineseName} · {item.EnglishName}", $"+{item.Faan} 番", item.IsBonus);
                }
            }

            // 4-Seat Scoreboard
            for (int s = 0; s < 4; s++)
            {
                PlayerState p = ctrl.Players[s];
                int delta = res.ScoreDeltas[s];
                string deltaStr = delta > 0 ? $"+{delta}" : delta.ToString();
                Color deltaColor = delta > 0
                    ? (activeTableTheme != null ? activeTableTheme.TextPositive : Color.green)
                    : (delta < 0 ? (activeTableTheme != null ? activeTableTheme.TextWarn : Color.red) : Color.white);
                SpawnScoreRow($"{TileCatalog.GetWindChinese(p.Wind)}  {p.Name}", $"{p.Score}", $"({deltaStr})", deltaColor);
            }
        }

        private void RefreshLogModalText(GameController ctrl)
        {
            if (logBodyText == null) return;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = ctrl.ActionLog.Count - 1; i >= 0; i--)
            {
                sb.Append(i + 1).Append(". ").AppendLine(ctrl.ActionLog[i]);
            }
            logBodyText.text = sb.ToString();
        }

        // --- Dynamic Element Spawners ---

        private void SpawnActionButton(string label, Color bg, Color fg, bool interactable, Action onClick)
        {
            if (actionButtonsRow == null) return;
            GameObject go = new GameObject("ActionBtn_" + label, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(LayoutElement));
            go.transform.SetParent(actionButtonsRow, false);

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = activeTableTheme != null ? activeTableTheme.ButtonSprite : null;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = interactable ? bg : new Color(bg.r * 0.65f, bg.g * 0.65f, bg.b * 0.65f, 0.52f);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minWidth = 210f;
            le.preferredWidth = 320f;
            le.minHeight = 76f;
            le.preferredHeight = 76f;
            le.flexibleWidth = 0f;

            UnityEngine.UI.Button btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.interactable = interactable;
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform trt = (RectTransform)txtGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(18f, 6f);
            trt.offsetMax = new Vector2(-18f, -6f);

            TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (activeTableTheme != null && activeTableTheme.PrimaryFont != null) tmp.font = activeTableTheme.PrimaryFont;
            tmp.text = label;
            tmp.fontSize = 27f;
            tmp.color = interactable ? fg : new Color(0.95f, 0.90f, 0.78f, 0.72f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
        }

        private void SpawnStatusTag(string label, Color bg, Color fg)
        {
            if (dockStatusTagsRow == null) return;
            GameObject go = new GameObject("Tag_" + label, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            go.transform.SetParent(dockStatusTagsRow, false);

            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = activeTableTheme != null ? activeTableTheme.RoundedRectSprite : null;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = false;

            HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 5, 5);
            hlg.childAlignment = TextAnchor.MiddleCenter;

            ContentSizeFitter csf = go.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            SpawnSimpleText((RectTransform)go.transform, label, 22f, fg, TextAlignmentOptions.Center);
        }

        private void SpawnBreakdownRow(string leftText, string rightText, bool isBonus)
        {
            if (resultBreakdownContainer == null) return;
            GameObject row = new GameObject("FaanRow", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(resultBreakdownContainer, false);

            UnityEngine.UI.Image bg = row.GetComponent<UnityEngine.UI.Image>();
            bg.sprite = activeTableTheme != null ? activeTableTheme.RoundedRectSprite : null;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = isBonus && activeTableTheme != null ? activeTableTheme.BonusPillBg : new Color(1f, 1f, 1f, 0.07f);
            bg.raycastTarget = false;

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 52f;
            le.preferredHeight = 52f;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 20, 8, 8);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;

            Color c = isBonus && activeTableTheme != null ? activeTableTheme.GoldAccent : Color.white;
            SpawnSimpleText((RectTransform)row.transform, leftText, 26f, c, TextAlignmentOptions.MidlineLeft);
            SpawnSimpleText((RectTransform)row.transform, rightText, 26f, c, TextAlignmentOptions.MidlineRight);
        }

        private void SpawnScoreRow(string nameText, string scoreText, string deltaText, Color deltaColor)
        {
            if (resultScoreboardContainer == null) return;
            GameObject row = new GameObject("ScoreRow", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(resultScoreboardContainer, false);

            UnityEngine.UI.Image bg = row.GetComponent<UnityEngine.UI.Image>();
            bg.sprite = activeTableTheme != null ? activeTableTheme.RoundedRectSprite : null;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = new Color(1f, 1f, 1f, 0.07f);
            bg.raycastTarget = false;

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 58f;
            le.preferredHeight = 58f;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 18, 8, 8);
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;

            TMP_Text left = SpawnSimpleText((RectTransform)row.transform, nameText, 25f, Color.white, TextAlignmentOptions.MidlineLeft);
            left.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            TMP_Text mid = SpawnSimpleText((RectTransform)row.transform, scoreText, 26f, activeTableTheme != null ? activeTableTheme.GoldAccent : Color.yellow, TextAlignmentOptions.MidlineRight);
            mid.gameObject.AddComponent<LayoutElement>().preferredWidth = 86f;

            TMP_Text right = SpawnSimpleText((RectTransform)row.transform, deltaText, 25f, deltaColor, TextAlignmentOptions.MidlineRight);
            right.gameObject.AddComponent<LayoutElement>().preferredWidth = 92f;
        }

        private TextMeshProUGUI SpawnSimpleText(RectTransform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (activeTableTheme != null && activeTableTheme.PrimaryFont != null) tmp.font = activeTableTheme.PrimaryFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        // --- Helpers ---

        private void WireStaticButtons()
        {
            if (btnPeek != null) btnPeek.onClick.AddListener(TogglePeek);
            if (btnControlAll != null) btnControlAll.onClick.AddListener(ToggleControlAll);
            if (btnMute != null) btnMute.onClick.AddListener(ToggleMute);
            if (btnRules != null) btnRules.onClick.AddListener(OpenRulesModal);
            if (btnLog != null) btnLog.onClick.AddListener(OpenLogModal);

            if (btnNextRound != null) btnNextRound.onClick.AddListener(StartNextRound);
            if (btnNewMatchFromResult != null) btnNewMatchFromResult.onClick.AddListener(StartFreshMatch);

            if (btnCloseRules != null) btnCloseRules.onClick.AddListener(() => { if (rulesModalRoot != null) rulesModalRoot.SetActive(false); });
            if (btnDoneRules != null) btnDoneRules.onClick.AddListener(() => { if (rulesModalRoot != null) rulesModalRoot.SetActive(false); });
            if (btnResetMatchInRules != null) btnResetMatchInRules.onClick.AddListener(StartFreshMatch);

            if (btnCloseLog != null) btnCloseLog.onClick.AddListener(() => { if (logModalRoot != null) logModalRoot.SetActive(false); });
            if (btnResetFromLog != null) btnResetFromLog.onClick.AddListener(StartFreshMatch);
            if (btnStepBot != null)
            {
                btnStepBot.onClick.AddListener(() =>
                {
                    if (manager != null && manager.Controller != null)
                    {
                        manager.Controller.StepBots(true);
                        RefreshLogModalText(manager.Controller);
                    }
                });
            }
        }

        private void HideAllModals()
        {
            if (resultModalRoot != null) resultModalRoot.SetActive(false);
            if (rulesModalRoot != null) rulesModalRoot.SetActive(false);
            if (logModalRoot != null) logModalRoot.SetActive(false);
        }

        private void UpdateToggleButtonVisuals()
        {
            if (activeTableTheme == null) return;
            SetToggleStyle(btnPeekBg, btnPeekText, _peekAll);
            SetToggleStyle(btnControlAllBg, btnControlAllText, _controlAll);
            bool muted = audioFeedback != null && audioFeedback.Muted;
            SetToggleStyle(btnMuteBg, btnMuteText, !muted);
            if (btnMuteText != null) btnMuteText.text = muted ? "靜音" : "音效";
        }

        private void SetToggleStyle(UnityEngine.UI.Image bg, TMP_Text label, bool active)
        {
            if (bg != null) bg.color = active ? activeTableTheme.BtnToggleActiveBg : activeTableTheme.BtnSecondaryBg;
            if (label != null) label.color = active ? activeTableTheme.GoldAccent : activeTableTheme.TextPrimary;
        }

        private int GetControlledSeat(GameController ctrl)
        {
            if (!_controlAll) return 0;
            if (ctrl.Phase == GamePhase.PreTurnSwap)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (ctrl.Players[i].PendingSwapTileId < 0) return i;
                }
                return 0;
            }
            if (ctrl.Phase == GamePhase.ClaimWindow && ctrl.PendingDiscard != null)
            {
                foreach (int s in ctrl.PendingDiscard.OptionsBySeat.Keys)
                {
                    if (!ctrl.PendingDiscard.ChosenBySeat.ContainsKey(s)) return s;
                }
            }
            return ctrl.CurrentSeat;
        }

        private void DetectDrawnTile(GameController ctrl)
        {
            for (int s = 0; s < 4; s++)
            {
                PlayerState p = ctrl.Players[s];
                HashSet<int> prev = _previousHandIds[s];

                if (ctrl.Phase == GamePhase.PlayerTurn && s == ctrl.CurrentSeat)
                {
                    int expectedDrawCount = p.ExposedMeld == null ? 5 : 2;
                    if (p.Hand.Count == expectedDrawCount && prev.Count == expectedDrawCount - 1)
                    {
                        for (int i = 0; i < p.Hand.Count; i++)
                        {
                            if (!prev.Contains(p.Hand[i].Id))
                            {
                                _lastDrawnTileId = p.Hand[i].Id;
                                if (audioFeedback != null && s == GetControlledSeat(ctrl)) audioFeedback.PlayDraw();
                                break;
                            }
                        }
                    }
                }

                prev.Clear();
                for (int i = 0; i < p.Hand.Count; i++) prev.Add(p.Hand[i].Id);
            }
        }

        private void ClearHandSnapshots()
        {
            for (int i = 0; i < 4; i++) _previousHandIds[i].Clear();
        }

        private static string FormatChowOptionLabel(List<Tile> hand, Tile discarded, ClaimOption opt)
        {
            List<int> ranks = new List<int>(2);
            for (int i = 0; i < opt.ConsumedHandTileIds.Count; i++)
            {
                int idx = FindTileIndex(hand, opt.ConsumedHandTileIds[i]);
                if (idx >= 0) ranks.Add(hand[idx].SuitRank);
            }
            ranks.Sort();
            string suitCn = discarded.Suit == TileSuit.Bamboo ? "索" : (discarded.Suit == TileSuit.Dots ? "筒" : "");
            return string.Join("-", ranks) + suitCn;
        }

        private static string GetSwapDirectionChinese(SwapDirection dir)
        {
            switch (dir)
            {
                case SwapDirection.Left: return "傳向左家";
                case SwapDirection.Across: return "傳向對家";
                default: return "傳向右家";
            }
        }

        private static string JoinTileNames(List<TileKind> kinds)
        {
            string[] names = new string[kinds.Count];
            for (int i = 0; i < kinds.Count; i++) names[i] = TileCatalog.GetChineseName(kinds[i]);
            return string.Join("、", names);
        }

        private static bool HasTileId(List<Tile> hand, int id) => FindTileIndex(hand, id) >= 0;

        private static int FindTileIndex(List<Tile> hand, int id)
        {
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Id == id) return i;
            }
            return -1;
        }

        private static void ClearChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }

        private static string BuildRulesSummaryText()
        {
            return
                "【核心玩法 Core Rules】\n" +
                "• 100 張牌：一至九索 (36) + 一至九筒 (36) + 四風 (16) + 三元牌 (12)。\n" +
                "• 胡牌目標：手牌 4 張，湊成 1 組面子 (同花色上/碰) + 1 對眼 = 5 張，無槓牌。\n" +
                "• 開局換牌：亮出寶牌後，四家同時揀 1 張交換（左 → 對 → 右輪換）。\n" +
                "• 2 番起糊：必須 ≥2 實番；寶牌只於達標後每張 +1 番（8 番封頂）。\n" +
                "• 振聽 / 過水：自己打過嘅聽牌不可食出銃（仍可自摸）；棄糊鎖定至下輪摸牌。\n" +
                "• 流局結算：活牌山 76 張；無聽牌者向每名叫糊者付 1 分（連莊）。\n\n" +
                "【番數表 Faan Table (Max 8)】\n" +
                "• 對對糊 Triplet Hand：+1\n" +
                "• 混一色 Half Flush：+1 ｜ 清一色 Full Flush：+3\n" +
                "• 花幺九 Mixed Terminals：+3\n" +
                "• 字一色 All Honors：+5 ｜ 清幺九 Pure Terminals：+5\n" +
                "• 三元牌 / 門風 (碰)：+1\n" +
                "• 門前清 / 自摸 / 海底撈月：各 +1\n" +
                "• 寶牌 Bonus Tile (達2實番後)：每張 +1\n\n" +
                "【計分表 Payouts (全銃 / 自摸各家)】\n" +
                "• 2番: 4 / 2   • 3番: 6 / 3   • 4番: 10 / 5\n" +
                "• 5番: 14 / 7  • 6番: 18 / 9  • 7番: 24 / 12  • 8番: 30 / 15";
        }
    }
}
