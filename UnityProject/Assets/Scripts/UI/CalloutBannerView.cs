using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Full-width animated callout banner for Pung, Chow, Win, Self-Draw, Swap, and Exhaustive Draw.
    /// </summary>
    public class CalloutBannerView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform ribbonRect;
        [SerializeField] private UnityEngine.UI.Image ribbonBackground;
        [SerializeField] private TMP_Text mainLabel;
        [SerializeField] private TMP_Text subLabel;

        private Coroutine _activeCoroutine;

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
            gameObject.SetActive(false);
        }

        public Coroutine Show(string titleCn, string subtitleEn, Color accentBg, float holdSeconds = 0.72f)
        {
            gameObject.SetActive(true);
            if (_activeCoroutine != null) StopCoroutine(_activeCoroutine);
            _activeCoroutine = StartCoroutine(PlayRoutine(titleCn, subtitleEn, accentBg, holdSeconds));
            return _activeCoroutine;
        }

        private IEnumerator PlayRoutine(string titleCn, string subtitleEn, Color accentBg, float holdSeconds)
        {
            if (mainLabel != null) mainLabel.text = titleCn;
            if (subLabel != null) subLabel.text = subtitleEn;
            if (ribbonBackground != null) ribbonBackground.color = accentBg;

            canvasGroup.alpha = 0f;
            ribbonRect.localScale = new Vector3(1.18f, 0.7f, 1f);

            float inDur = 0.18f;
            float t = 0f;
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                float u = UiTween.EaseOutBack(t / inDur);
                canvasGroup.alpha = Mathf.Clamp01(t / (inDur * 0.7f));
                ribbonRect.localScale = Vector3.LerpUnclamped(new Vector3(1.18f, 0.7f, 1f), Vector3.one, u);
                yield return null;
            }
            canvasGroup.alpha = 1f;
            ribbonRect.localScale = Vector3.one;

            yield return new WaitForSecondsRealtime(holdSeconds);

            float outDur = 0.20f;
            t = 0f;
            while (t < outDur)
            {
                t += Time.unscaledDeltaTime;
                float u = UiTween.EaseOutCubic(t / outDur);
                canvasGroup.alpha = 1f - u;
                ribbonRect.localScale = Vector3.Lerp(Vector3.one, new Vector3(0.95f, 0.92f, 1f), u);
                yield return null;
            }

            canvasGroup.alpha = 0f;
            gameObject.SetActive(false);
            _activeCoroutine = null;
        }
    }
}
