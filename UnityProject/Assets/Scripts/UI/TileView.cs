using System;
using UnityEngine;
using UnityEngine.UI;
using SpeedMahjong.Core;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Reusable uGUI Mahjong tile view (ivory body, crisp face sprite, bonus badge,
    /// selection/latest outline, and smooth tactile lift animation).
    /// </summary>
    public class TileView : MonoBehaviour
    {
        [SerializeField] private RectTransform visualRoot;
        [SerializeField] private UnityEngine.UI.Image bodyImage;
        [SerializeField] private UnityEngine.UI.Image faceImage;
        [SerializeField] private UnityEngine.UI.Image bonusBadgeImage;
        [SerializeField] private UnityEngine.UI.Image highlightOutline;
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private LayoutElement layoutElement;

        private Coroutine _liftCoroutine;
        private bool _isSelected;
        private float _selectedLiftPx = 26f;

        public int TileId { get; private set; } = -1;
        public TileKind Kind { get; private set; }

        public RectTransform RectTransform => (RectTransform)transform;

        public void Configure(
            TileSetSO tileSet,
            Tile tile,
            bool faceUp,
            bool isBonus,
            bool isSeatWind,
            bool isSelected,
            bool isLatest,
            bool interactive,
            Vector2 size,
            Action<int> onClicked = null)
        {
            TileId = tile.Id;
            Kind = tile.Kind;
            _isSelected = isSelected;

            RectTransform rt = RectTransform;
            rt.sizeDelta = size;
            if (layoutElement != null)
            {
                layoutElement.preferredWidth = size.x;
                layoutElement.preferredHeight = size.y;
                layoutElement.minWidth = size.x;
                layoutElement.minHeight = size.y;
            }

            if (tileSet != null)
            {
                if (!faceUp)
                {
                    bodyImage.sprite = tileSet.TileBack;
                    bodyImage.color = Color.white;
                    faceImage.enabled = false;
                    bonusBadgeImage.enabled = false;
                }
                else
                {
                    bodyImage.sprite = isBonus && tileSet.TileBodyBonus != null
                        ? tileSet.TileBodyBonus
                        : tileSet.TileBodyNormal;
                    bodyImage.color = Color.white;

                    faceImage.sprite = tileSet.GetFaceSprite(tile.Kind, isSeatWind);
                    faceImage.enabled = faceImage.sprite != null;
                    faceImage.color = Color.white;

                    bonusBadgeImage.sprite = tileSet.BonusBadge;
                    bonusBadgeImage.enabled = isBonus && tileSet.BonusBadge != null;
                }

                if (highlightOutline != null)
                {
                    bool showOutline = isSelected || isLatest;
                    highlightOutline.enabled = showOutline;
                    highlightOutline.color = isSelected
                        ? tileSet.SelectionOutlineColor
                        : tileSet.LatestDiscardOutlineColor;
                }
            }

            if (button != null)
            {
                ColorBlock cb = button.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1f, 0.99f, 0.95f, 1f);
                cb.pressedColor = new Color(0.93f, 0.90f, 0.85f, 1f);
                cb.selectedColor = Color.white;
                cb.disabledColor = Color.white;
                cb.colorMultiplier = 1f;
                button.colors = cb;

                button.onClick.RemoveAllListeners();
                bool hasClick = onClicked != null;
                button.enabled = hasClick;
                button.interactable = interactive && hasClick;
                bodyImage.raycastTarget = hasClick;
                if (hasClick)
                {
                    int capturedId = tile.Id;
                    button.onClick.AddListener(() => onClicked(capturedId));
                }
            }

            ApplySelectionVisual(isSelected, false);
        }

        public void ConfigureBack(TileSetSO tileSet, Vector2 size)
        {
            Configure(tileSet, new Tile(-1, TileKind.Bamboo1), false, false, false, false, false, false, size, null);
        }

        public void SetSelectedAnimated(bool selected)
        {
            if (_isSelected == selected) return;
            _isSelected = selected;
            ApplySelectionVisual(selected, true);
        }

        public void PlayPopIn(float duration = 0.22f)
        {
            if (!isActiveAndEnabled || visualRoot == null) return;
            StartCoroutine(UiTween.ScaleTo(visualRoot, Vector3.one * 0.72f, Vector3.one, duration, UiTween.EaseOutBack));
        }

        public void PlayDrawSlideIn(float duration = 0.20f)
        {
            if (!isActiveAndEnabled || visualRoot == null) return;
            Vector2 target = new Vector2(0f, _isSelected ? _selectedLiftPx : 0f);
            StartCoroutine(UiTween.AnchoredMove(visualRoot, target + new Vector2(0f, 36f), target, duration, UiTween.EaseOutCubic));
        }

        private void ApplySelectionVisual(bool selected, bool animate)
        {
            if (visualRoot == null) return;
            Vector2 targetPos = new Vector2(0f, selected ? _selectedLiftPx : 0f);
            Vector3 targetScale = selected ? Vector3.one * 1.05f : Vector3.one;

            if (_liftCoroutine != null)
            {
                StopCoroutine(_liftCoroutine);
                _liftCoroutine = null;
            }

            if (animate && isActiveAndEnabled)
            {
                _liftCoroutine = StartCoroutine(AnimateLift(targetPos, targetScale, 0.14f));
            }
            else
            {
                visualRoot.anchoredPosition = targetPos;
                visualRoot.localScale = targetScale;
            }
        }

        private System.Collections.IEnumerator AnimateLift(Vector2 targetPos, Vector3 targetScale, float duration)
        {
            Vector2 startPos = visualRoot.anchoredPosition;
            Vector3 startScale = visualRoot.localScale;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = UiTween.EaseOutBack(t / duration);
                visualRoot.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, u);
                visualRoot.localScale = Vector3.LerpUnclamped(startScale, targetScale, u);
                yield return null;
            }
            visualRoot.anchoredPosition = targetPos;
            visualRoot.localScale = targetScale;
            _liftCoroutine = null;
        }
    }
}
