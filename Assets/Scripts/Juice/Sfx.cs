using System.Collections.Generic;
using UnityEngine;

namespace CozyShelf.Juice
{
    /// <summary>
    /// Procedurally generated sound effects (ТЗ §5): pop, wooden thud, bell,
    /// click, coin, error, whoosh, unlock. No audio assets required.
    /// </summary>
    public static class Sfx
    {
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        private static AudioSource _source;
        private static bool _muted;

        public static void Init(Transform host)
        {
            if (_source != null) return;
            var go = new GameObject("Sfx");
            go.transform.SetParent(host, false);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }

        public static void SetMuted(bool muted) => _muted = muted;

        public static void Play(string name, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (_muted || _source == null) return;
            AudioClip clip = Get(name);
            if (clip == null) return;
            _source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _source.PlayOneShot(clip, volume);
        }

        public static void Pop() => Play("pop");
        public static void Thud() => Play("thud", 0.8f);
        public static void Bell() => Play("bell", 0.9f);
        public static void Click() => Play("click", 0.7f);
        public static void Coin() => Play("coin", 0.8f);
        public static void Error() => Play("error", 0.7f);
        public static void Whoosh() => Play("whoosh", 0.7f);
        public static void Unlock() => Play("unlock", 0.9f);

        private static AudioClip Get(string name)
        {
            if (Clips.TryGetValue(name, out AudioClip clip)) return clip;
            clip = name switch
            {
                "pop" => MakeTone(0.07f, f => 380f + 900f * f, env => Mathf.Pow(1f - env, 2f), 22050),
                "thud" => MakeMixed(0.10f, f => 95f, env => Mathf.Exp(-6f * env), 0.6f, 22050),
                "bell" => MakeBell(0.55f, 22050),
                "click" => MakeTone(0.03f, f => 1400f, env => 1f - env, 22050),
                "coin" => MakeSweep(0.18f, 780f, 1320f, 22050),
                "error" => MakeTone(0.16f, f => 190f, env => 0.7f * (1f - env), 22050, saw: true),
                "whoosh" => MakeNoise(0.22f, 22050),
                "unlock" => MakeSweep(0.30f, 520f, 1040f, 22050),
                _ => null
            };
            if (clip != null) Clips[name] = clip;
            return clip;
        }

        private static AudioClip MakeTone(float seconds, System.Func<float, float> freqAt,
            System.Func<float, float> envAt, int rate, bool saw = false)
        {
            int n = (int)(seconds * rate);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = freqAt(t);
                phase += freq / rate;
                float wave = saw
                    ? 2f * (phase - Mathf.Floor(phase + 0.5f))
                    : Mathf.Sin(phase * 2f * Mathf.PI);
                data[i] = wave * envAt(t) * 0.6f;
            }
            return Clip(data, rate, "sfx_" + Random.value);
        }

        private static AudioClip MakeSweep(float seconds, float from, float to, int rate)
        {
            int n = (int)(seconds * rate);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(from, to, t);
                phase += freq / rate;
                float env = Mathf.Pow(1f - t, 1.5f);
                data[i] = Mathf.Sin(phase * 2f * Mathf.PI) * env * 0.55f;
            }
            return Clip(data, rate, "sfx_" + Random.value);
        }

        private static AudioClip MakeMixed(float seconds, System.Func<float, float> freqAt,
            System.Func<float, float> envAt, float noiseAmount, int rate)
        {
            int n = (int)(seconds * rate);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                phase += freqAt(t) / rate;
                float body = Mathf.Sin(phase * 2f * Mathf.PI) * envAt(t);
                float noise = (Random.value * 2f - 1f) * Mathf.Exp(-24f * t) * noiseAmount;
                data[i] = Mathf.Clamp(body + noise, -1f, 1f) * 0.7f;
            }
            return Clip(data, rate, "sfx_" + Random.value);
        }

        private static AudioClip MakeBell(float seconds, int rate)
        {
            int n = (int)(seconds * rate);
            var data = new float[n];
            float[] partials = { 1318f, 1760f, 2637f, 3520f };
            float[] amps = { 0.5f, 0.35f, 0.2f, 0.12f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float v = 0f;
                for (int p = 0; p < partials.Length; p++)
                    v += Mathf.Sin(2f * Mathf.PI * partials[p] * (i / (float)rate) + p) * amps[p] * Mathf.Exp(-4.5f * t);
                data[i] = v * 0.55f;
            }
            return Clip(data, rate, "sfx_" + Random.value);
        }

        private static AudioClip MakeNoise(float seconds, int rate)
        {
            int n = (int)(seconds * rate);
            var data = new float[n];
            float last = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float white = Random.value * 2f - 1f;
                last = Mathf.Lerp(last, white, 0.25f); // low-pass
                data[i] = last * Mathf.Sin(Mathf.PI * t) * 0.5f;
            }
            return Clip(data, rate, "sfx_" + Random.value);
        }

        private static AudioClip Clip(float[] data, int rate, string name)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
