using System;
using System.Collections;
using UnityEngine;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Lightweight zero-dependency coroutine tweens for tactile 2D mobile Mahjong feel.
    /// </summary>
    public static class UiTween
    {
        public static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        public static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        public static IEnumerator AnchoredMove(RectTransform rt, Vector2 from, Vector2 to, float duration, Func<float, float> ease = null)
        {
            if (rt == null) yield break;
            if (duration <= 0.001f)
            {
                rt.anchoredPosition = to;
                yield break;
            }
            ease = ease ?? EaseOutCubic;
            float t = 0f;
            while (t < duration)
            {
                if (rt == null) yield break;
                t += Time.unscaledDeltaTime;
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, ease(t / duration));
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = to;
        }

        public static IEnumerator ScaleTo(Transform tr, Vector3 from, Vector3 to, float duration, Func<float, float> ease = null)
        {
            if (tr == null) yield break;
            if (duration <= 0.001f)
            {
                tr.localScale = to;
                yield break;
            }
            ease = ease ?? EaseOutBack;
            float t = 0f;
            while (t < duration)
            {
                if (tr == null) yield break;
                t += Time.unscaledDeltaTime;
                tr.localScale = Vector3.LerpUnclamped(from, to, ease(t / duration));
                yield return null;
            }
            if (tr != null) tr.localScale = to;
        }

        public static IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
        {
            if (cg == null) yield break;
            if (duration <= 0.001f)
            {
                cg.alpha = to;
                yield break;
            }
            float t = 0f;
            while (t < duration)
            {
                if (cg == null) yield break;
                t += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Lerp(from, to, EaseOutCubic(t / duration));
                yield return null;
            }
            if (cg != null) cg.alpha = to;
        }
    }
}
