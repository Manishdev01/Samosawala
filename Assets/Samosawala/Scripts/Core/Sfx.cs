using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Procedurally generated placeholder sounds, so the prototype has audio feedback
    /// without shipping any audio files.
    /// </summary>
    public static class Sfx
    {
        const int Rate = 44100;
        static bool _ready;

        public static AudioClip Sizzle, Pop, Coin, Thud, Angry, Whoosh, Hiss, Clink, Bell, Combo, Trash, Cheer;
        static AudioSource _2d;

        public static void Init()
        {
            if (_ready) return;
            _ready = true;
            var rng = new System.Random(7);

            Sizzle = Make("sizzle", 1.0f, (t, i) =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                float crackle = rng.NextDouble() < 0.002 ? 1f : 0f;
                return n * 0.25f + crackle * 0.6f;
            });

            Pop = Make("pop", 0.12f, (t, i) => Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(300, 900, t / 0.12f) * t) * Env(t, 0.12f) * 0.6f);

            Coin = Make("coin", 0.35f, (t, i) =>
            {
                float f = t < 0.08f ? 988f : 1319f;
                return Mathf.Sin(2 * Mathf.PI * f * t) * Env(t, 0.35f) * 0.45f;
            });

            Thud = Make("thud", 0.2f, (t, i) =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return (Mathf.Sin(2 * Mathf.PI * 90 * t) * 0.8f + n * 0.25f) * Env(t, 0.2f);
            });

            Angry = Make("angry", 0.45f, (t, i) =>
            {
                float f = Mathf.Lerp(260, 140, t / 0.45f);
                float sq = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t));
                return sq * 0.25f * Env(t, 0.45f);
            });

            Whoosh = Make("whoosh", 0.25f, (t, i) =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                float e = Mathf.Sin(Mathf.PI * t / 0.25f);
                return n * e * 0.3f;
            });

            Hiss = Make("hiss", 0.6f, (t, i) => (float)(rng.NextDouble() * 2 - 1) * Env(t, 0.6f) * 0.35f);

            Clink = Make("clink", 0.15f, (t, i) =>
                (Mathf.Sin(2 * Mathf.PI * 2200 * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 3300 * t)) * Env(t, 0.15f) * 0.3f);

            // Shop bell: two bright partials with a long ring.
            Bell = Make("bell", 0.9f, (t, i) =>
                (Mathf.Sin(2 * Mathf.PI * 1568 * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 2350 * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 3920 * t))
                * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 400f) * 0.22f);

            // Rising three-note arpeggio for combos.
            Combo = Make("combo", 0.36f, (t, i) =>
            {
                float f = t < 0.12f ? 659f : t < 0.24f ? 784f : 1047f;
                float local = t % 0.12f;
                return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.7f + Mathf.Sin(4 * Mathf.PI * f * t) * 0.15f) * Env(local, 0.12f) * 0.4f;
            });

            // Dull bin thunk with a rattle.
            Trash = Make("trash", 0.3f, (t, i) =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return (Mathf.Sin(2 * Mathf.PI * 140 * t) * 0.6f + n * 0.3f * Mathf.Exp(-t * 20f)) * Env(t, 0.3f);
            });

            // Short happy chirp for a finished order.
            Cheer = Make("cheer", 0.25f, (t, i) =>
                Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(500, 1100, t / 0.25f) * t) * Env(t, 0.25f) * 0.35f);
        }

        static float Env(float t, float len) => Mathf.Clamp01(1f - t / len) * Mathf.Clamp01(t * 200f);

        static AudioClip Make(string name, float seconds, System.Func<float, int, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate, i), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Non-positional UI sound (bells, combo jingles).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            if (_2d == null)
            {
                var go = new GameObject("Sfx2D");
                _2d = go.AddComponent<AudioSource>();
                _2d.spatialBlend = 0f;
                _2d.playOnAwake = false;
                _2d.ignoreListenerPause = true;
            }
            _2d.PlayOneShot(clip, volume);
        }

        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, pos, volume);
        }
    }
}
