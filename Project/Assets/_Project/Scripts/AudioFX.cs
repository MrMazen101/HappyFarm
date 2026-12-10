using System.Collections.Generic;
using UnityEngine;

namespace HappyFarm
{
    /// <summary>
    /// Tiny procedural sound-effect synth so the game has audio feedback without needing any audio files.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioFX : MonoBehaviour
    {
        public enum Sfx { Collect, Plant, Moo, Cluck, Gate, Swing, Hit, Hurt, Heal, Steal, Bang, Alarm, LevelUp, Victory, Lose }

        public static AudioFX Instance { get; private set; }
        [Range(0f, 1f)] public float volume = 0.5f;

        private AudioSource source;
        private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        private const int Rate = 22050;

        void Awake()
        {
            Instance = this;
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var c in clips.Values) if (c != null) Destroy(c);
        }

        public void Play(Sfx s)
        {
            if (!clips.TryGetValue(s, out var clip) || clip == null)
            {
                clip = Build(s);
                clips[s] = clip;
            }
            source.PlayOneShot(clip, volume);
        }

        private static AudioClip Build(Sfx s)
        {
            switch (s)
            {
                case Sfx.Collect: return Tones(s, new[] { 880f, 1320f }, 0.08f, 0.5f, Wave.Square);
                case Sfx.Plant: return Tones(s, new[] { 330f, 440f }, 0.07f, 0.4f, Wave.Triangle);
                case Sfx.Moo: return Sweep(s, 180f, 120f, 0.7f, 0.6f, Wave.Saw);
                case Sfx.Cluck: return Sweep(s, 900f, 600f, 0.08f, 0.35f, Wave.Square);
                case Sfx.Gate: return Sweep(s, 220f, 160f, 0.35f, 0.4f, Wave.Saw);
                case Sfx.Swing: return Noise(s, 0.12f, 0.25f);
                case Sfx.Hit: return Sweep(s, 300f, 80f, 0.15f, 0.7f, Wave.Square);
                case Sfx.Hurt: return Sweep(s, 200f, 60f, 0.25f, 0.7f, Wave.Saw);
                case Sfx.Heal: return Tones(s, new[] { 523f, 659f, 784f }, 0.09f, 0.45f, Wave.Sine);
                case Sfx.Steal: return Tones(s, new[] { 400f, 300f, 200f }, 0.1f, 0.5f, Wave.Square);
                case Sfx.Bang: return Noise(s, 0.1f, 0.5f);
                case Sfx.Alarm: return Tones(s, new[] { 700f, 500f, 700f, 500f }, 0.15f, 0.45f, Wave.Square);
                case Sfx.LevelUp: return Tones(s, new[] { 523f, 659f, 784f, 1046f }, 0.12f, 0.5f, Wave.Square);
                case Sfx.Victory: return Tones(s, new[] { 659f, 784f, 1046f }, 0.12f, 0.5f, Wave.Triangle);
                case Sfx.Lose: return Tones(s, new[] { 400f, 330f, 260f, 200f }, 0.18f, 0.5f, Wave.Triangle);
            }
            return Tones(s, new[] { 440f }, 0.1f, 0.4f, Wave.Sine);
        }

        private enum Wave { Sine, Square, Triangle, Saw }

        private static float Osc(Wave w, float phase)
        {
            float p = phase - Mathf.Floor(phase);
            switch (w)
            {
                case Wave.Square: return p < 0.5f ? 1f : -1f;
                case Wave.Triangle: return 4f * Mathf.Abs(p - 0.5f) - 1f;
                case Wave.Saw: return 2f * p - 1f;
                default: return Mathf.Sin(p * Mathf.PI * 2f);
            }
        }

        private static AudioClip Tones(Sfx s, float[] freqs, float noteLen, float amp, Wave w)
        {
            int per = Mathf.CeilToInt(noteLen * Rate);
            var data = new float[per * freqs.Length];
            for (int n = 0; n < freqs.Length; n++)
                for (int i = 0; i < per; i++)
                {
                    float env = Mathf.Min(1f, i / 200f) * (1f - i / (float)per);
                    data[n * per + i] = Osc(w, freqs[n] * i / Rate) * env * amp * 0.5f;
                }
            return Make(s, data);
        }

        private static AudioClip Sweep(Sfx s, float f0, float f1, float len, float amp, Wave w)
        {
            int count = Mathf.CeilToInt(len * Rate);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                phase += Mathf.Lerp(f0, f1, t) / Rate;
                float env = Mathf.Min(1f, i / 200f) * (1f - t);
                data[i] = Osc(w, phase) * env * amp * 0.5f;
            }
            return Make(s, data);
        }

        private static AudioClip Noise(Sfx s, float len, float amp)
        {
            int count = Mathf.CeilToInt(len * Rate);
            var data = new float[count];
            var rng = new System.Random(1234);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                data[i] = ((float)rng.NextDouble() * 2f - 1f) * (1f - t) * amp * 0.5f;
            }
            return Make(s, data);
        }

        private static AudioClip Make(Sfx s, float[] data)
        {
            var clip = AudioClip.Create("sfx_" + s, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
