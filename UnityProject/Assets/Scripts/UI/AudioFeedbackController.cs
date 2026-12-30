using UnityEngine;

namespace SpeedMahjong.Frontend
{
    /// <summary>
    /// Plays SoundPackSO clips with subtle procedural fallbacks (ivory clack / chime / win triad)
    /// so the UI feels tactile immediately while keeping real AudioClips hot-swappable.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioFeedbackController : MonoBehaviour
    {
        public SoundPackSO SoundPack;
        public bool Muted;

        private AudioSource _source;
        private AudioClip _procTap;
        private AudioClip _procClack;
        private AudioClip _procSlide;
        private AudioClip _procMeld;
        private AudioClip _procWin;
        private AudioClip _procDraw;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            BuildProceduralFallbacks();
        }

        public void PlaySelect() => Play(SoundPack != null ? SoundPack.TileSelect : null, _procTap, 0.35f);
        public void PlayDiscard() => Play(SoundPack != null ? SoundPack.TileDiscard : null, _procClack, 0.55f);
        public void PlayDraw() => Play(SoundPack != null ? SoundPack.TileDraw : null, _procSlide, 0.25f);
        public void PlaySwap() => Play(SoundPack != null ? SoundPack.SwapComplete : null, _procMeld, 0.45f);
        public void PlayMeld() => Play(SoundPack != null ? SoundPack.CallMeld : null, _procMeld, 0.65f);
        public void PlayWin() => Play(SoundPack != null ? SoundPack.WinFanfare : null, _procWin, 0.75f);
        public void PlayExhaustiveDraw() => Play(SoundPack != null ? SoundPack.ExhaustiveDraw : null, _procDraw, 0.45f);
        public void PlayButton() => Play(SoundPack != null ? SoundPack.ButtonClick : null, _procTap, 0.28f);

        private void Play(AudioClip custom, AudioClip fallback, float volume)
        {
            if (Muted || _source == null) return;
            AudioClip clip = custom != null ? custom : fallback;
            if (clip != null) _source.PlayOneShot(clip, volume);
        }

        private void BuildProceduralFallbacks()
        {
            _procTap = MakeTone("ProcTap", 0.045f, 880f, 520f, true);
            _procClack = MakeClack("ProcClack", 0.085f);
            _procSlide = MakeTone("ProcSlide", 0.06f, 420f, 560f, true);
            _procMeld = MakeChord("ProcMeld", 0.26f, new float[] { 523.25f, 659.25f, 783.99f });
            _procWin = MakeArpeggio("ProcWin", 0.55f, new float[] { 523.25f, 659.25f, 783.99f, 1046.50f });
            _procDraw = MakeChord("ProcDraw", 0.35f, new float[] { 392.0f, 349.23f });
        }

        private static AudioClip MakeTone(string name, float dur, float f0, float f1, bool soft)
        {
            const int sr = 22050;
            int n = Mathf.Max(1, Mathf.RoundToInt(dur * sr));
            float[] samples = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(f0, f1, t);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(Mathf.PI * t) * Mathf.Exp(-t * (soft ? 4f : 2.5f));
                samples[i] = Mathf.Sin(phase) * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip MakeClack(string name, float dur)
        {
            const int sr = 22050;
            int n = Mathf.Max(1, Mathf.RoundToInt(dur * sr));
            float[] samples = new float[n];
            System.Random rng = new System.Random(42);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 58f);
                float click = Mathf.Sin(2f * Mathf.PI * 1450f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2650f * t) * 0.3f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f * Mathf.Exp(-t * 95f);
                samples[i] = (click + noise) * env * 0.7f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip MakeChord(string name, float dur, float[] freqs)
        {
            const int sr = 22050;
            int n = Mathf.Max(1, Mathf.RoundToInt(dur * sr));
            float[] samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float u = (float)i / n;
                float env = Mathf.Clamp01(u * 16f) * Mathf.Exp(-u * 3.8f);
                float v = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    v += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
                }
                samples[i] = (v / freqs.Length) * env * 0.48f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip MakeArpeggio(string name, float dur, float[] freqs)
        {
            const int sr = 22050;
            int n = Mathf.Max(1, Mathf.RoundToInt(dur * sr));
            float[] samples = new float[n];
            float step = dur / freqs.Length;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float v = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float local = t - f * (step * 0.65f);
                    if (local < 0f) continue;
                    float env = Mathf.Clamp01(local * 45f) * Mathf.Exp(-local * 5.2f);
                    v += (Mathf.Sin(2f * Mathf.PI * freqs[f] * local) + 0.35f * Mathf.Sin(4f * Mathf.PI * freqs[f] * local)) * env;
                }
                samples[i] = Mathf.Clamp(v * 0.25f, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
