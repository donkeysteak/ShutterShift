using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ShutterShift
{
    /// <summary>
    /// Sound cues. Placeholders are synthesised at start (like the prototype's WebAudio beeps);
    /// drop a real clip into any slot in the Inspector to replace one. The scream is Ore's recording.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx Instance { get; private set; }

        [Header("Recorded")]
        public AudioClip scream;
        [Range(0f, 1f)] public float screamVolume = 0.8f;
        [Tooltip("The ghost's voice when a shot lands (layered on the hit/crit impact).")]
        public AudioClip hitVoice;
        [Tooltip("Critical hit: impact + a pitched-down monster croak + a sub boom. Empty = the normal hit plus the synth chime.")]
        public AudioClip critHit;
        [Tooltip("Game-over screen: plays first, then the croak.")]
        public AudioClip failed, failedCroak;
        [Tooltip("After the last spirit is exorcised.")]
        public AudioClip exorcised;
        [Tooltip("Story cues (empty = silent): kids giggling in the morning, the lady's chilling laugh, her scream at night.")]
        public AudioClip kidsLaugh, ladyLaugh, ladyScream;
        [Range(0f, 1f)] public float stingerVolume = 0.9f;

        [Header("Music")]
        public AudioSource music;
        [Tooltip("Playback speed at the end of the approach.")]
        [Range(1f, 1.5f)] public float musicRamp = 1.2f;

        [Header("Overrides (empty = synthesised placeholder)")]
        public AudioClip tick, shutter, miss, hit, crit, hold, freeze, raise, lower, shove, warn, notice, advance, heart, empty, win, death;

        [Range(0f, 1f)] public float volume = 0.9f;

        readonly List<AudioSource> pool = new List<AudioSource>();
        [Header("Heartbeat")]
        [Tooltip("The heartbeat has its own channel at full volume, so it sits above everything else.")]
        [Range(0f, 1f)] public float heartVolume = 1f;

        AudioSource screamSource, stingerSource, heartSource;
        Coroutine stingerCo;
        const int Rate = 44100;

        void Awake()
        {
            Instance = this;
            if (tick == null) tick = Tone(1800, 0.025f, 0.15f, Wave.Square);
            if (shutter == null) shutter = Mix(Noise(0.08f, 0.5f), Tone(220, 0.05f, 0.2f, Wave.Square));
            if (miss == null) miss = Tone(110, 0.35f, 0.25f, Wave.Saw, 70);
            if (hit == null) hit = Mix(Noise(0.12f, 0.4f), Tone(660, 0.25f, 0.2f, Wave.Sine, 330));
            if (crit == null) crit = Mix(Noise(0.15f, 0.5f), Tone(990, 0.4f, 0.25f, Wave.Sine, 440));
            if (hold == null) hold = Tone(520, 0.4f, 0.12f, Wave.Sine, 760);
            if (freeze == null) freeze = Tone(1200, 0.5f, 0.12f, Wave.Sine, 2000);
            if (raise == null) raise = Mix(Noise(0.16f, 0.12f), Tone(160, 0.05f, 0.06f, Wave.Square));
            if (lower == null) lower = Noise(0.18f, 0.1f);
            if (shove == null) shove = Mix(Noise(0.25f, 0.6f), Tone(70, 0.3f, 0.5f, Wave.Sine, 40));
            if (warn == null) warn = Tone(80, 0.6f, 0.3f, Wave.Saw, 60);
            if (notice == null) notice = Tone(300, 0.5f, 0.15f, Wave.Sine, 180);
            if (advance == null) advance = Tone(55, 0.8f, 0.35f, Wave.Sine, 45);
            if (heart == null) heart = Mix(Tone(60, 0.12f, 0.5f, Wave.Sine, 40), Tone(55, 0.12f, 0.35f, Wave.Sine, 40, 0.18f));
            if (empty == null) empty = Tone(240, 0.08f, 0.15f, Wave.Square);
            if (win == null) win = Mix(Tone(440, 1.2f, 0.15f, Wave.Sine, 880), Tone(660, 1.2f, 0.1f, Wave.Sine, 1320));
            if (death == null) death = Tone(90, 1.5f, 0.4f, Wave.Saw, 30);
            screamSource = gameObject.AddComponent<AudioSource>();
            screamSource.playOnAwake = false;
            stingerSource = gameObject.AddComponent<AudioSource>();
            stingerSource.playOnAwake = false;
            heartSource = gameObject.AddComponent<AudioSource>();
            heartSource.playOnAwake = false;
            heartSource.priority = 0;   // never dropped when lots is playing
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void Play(AudioClip clip, float gain = 1f)
        {
            var s = Instance;
            if (s == null || clip == null) return;
            s.Source().PlayOneShot(clip, gain * s.volume);
        }

        /// <summary>Plays the scream (or <paramref name="clip"/> in its place). Stop with <see cref="StopScream"/>.</summary>
        public static void Scream(AudioClip clip = null)
        {
            var s = Instance;
            if (s == null) return;
            if (clip == null) clip = s.scream;
            if (clip == null) return;
            s.screamSource.Stop();
            s.screamSource.clip = clip;
            s.screamSource.volume = s.screamVolume * s.volume;
            s.screamSource.Play();
        }

        /// <summary>One heartbeat, louder than the other sounds (not scaled by the master volume).</summary>
        public static void Heart(float gain = 1f)
        {
            var s = Instance;
            if (s == null || s.heart == null) return;
            s.heartSource.PlayOneShot(s.heart, Mathf.Clamp01(gain) * s.heartVolume);
        }

        public static void StopScream()
        {
            if (Instance != null) Instance.screamSource.Stop();
        }

        /// <summary>Game-over screen: failed sting, then the croak. Stop with <see cref="StopStinger"/>.</summary>
        public static void FailedSequence()
        {
            var s = Instance;
            if (s == null) return;
            s.Restart(s.FailedCo());
        }

        /// <summary>One long clip on its own channel (e.g. the exorcised screen). Stop with <see cref="StopStinger"/>.</summary>
        public static void Stinger(AudioClip clip)
        {
            var s = Instance;
            if (s == null || clip == null) return;
            s.Restart(null);
            s.PlayStinger(clip);
        }

        public static void StopStinger(float fade = 0.4f)
        {
            var s = Instance;
            if (s == null) return;
            if (s.stingerCo != null) s.StopCoroutine(s.stingerCo);
            s.stingerCo = s.stingerSource.isPlaying ? s.StartCoroutine(s.FadeOutCo(fade)) : null;
        }

        void Restart(IEnumerator co)
        {
            if (stingerCo != null) StopCoroutine(stingerCo);
            stingerCo = null;
            stingerSource.Stop();
            if (co != null) stingerCo = StartCoroutine(co);
        }

        void PlayStinger(AudioClip clip)
        {
            stingerSource.clip = clip;
            stingerSource.volume = stingerVolume * volume;
            stingerSource.Play();
        }

        IEnumerator FailedCo()
        {
            if (failed != null)
            {
                PlayStinger(failed);
                yield return new WaitForSeconds(failed.length);
            }
            if (failedCroak != null) PlayStinger(failedCroak);
            stingerCo = null;
        }

        IEnumerator FadeOutCo(float seconds)
        {
            float v0 = stingerSource.volume;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                stingerSource.volume = v0 * (1f - t / seconds);
                yield return null;
            }
            stingerSource.Stop();
            stingerSource.volume = stingerVolume * volume;
            stingerCo = null;
        }

        /// <summary>0..1 approach → music speed (the prototype's ramp; slower while she's frozen).</summary>
        public static void SetMusicPace(float panic, bool frozen)
        {
            var s = Instance;
            if (s == null || s.music == null) return;
            s.music.pitch = (1f + (s.musicRamp - 1f) * Mathf.Clamp01(panic)) * (frozen ? 0.85f : 1f);
        }

        AudioSource Source()
        {
            foreach (var a in pool) if (!a.isPlaying) return a;
            var n = gameObject.AddComponent<AudioSource>();
            n.playOnAwake = false;
            pool.Add(n);
            return n;
        }

        // ---------- tiny synth

        enum Wave { Sine, Square, Saw }

        static AudioClip Tone(float f0, float dur, float gain, Wave wave, float f1 = -1, float delay = 0f)
        {
            int n = Mathf.CeilToInt((dur + delay) * Rate);
            var d = new float[n];
            int start = Mathf.FloorToInt(delay * Rate);
            double phase = 0;
            for (int i = start; i < n; i++)
            {
                float t = (i - start) / (float)Rate, k = t / dur;
                float f = f1 > 0 ? Mathf.Lerp(f0, f1, k) : f0;
                phase += f / Rate;
                float p = (float)(phase % 1.0);
                float v = wave == Wave.Sine ? Mathf.Sin(p * Mathf.PI * 2f) : wave == Wave.Square ? (p < 0.5f ? 1f : -1f) : p * 2f - 1f;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Pow(1f - k, 2f);
                d[i] = v * env * gain;
            }
            return Clip("tone", d);
        }

        static AudioClip Noise(float dur, float gain)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var d = new float[n];
            var r = new System.Random(n);
            float prev = 0;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float w = (float)(r.NextDouble() * 2 - 1);
                float hp = w - prev; prev = w;             // crude high-pass: crisp, not rumbly
                d[i] = hp * 0.5f * gain * Mathf.Min(1f, i / 80f) * Mathf.Pow(1f - k, 2f);
            }
            return Clip("noise", d);
        }

        static AudioClip Mix(AudioClip a, AudioClip b)
        {
            var da = new float[a.samples];
            var db = new float[b.samples];
            a.GetData(da, 0);
            b.GetData(db, 0);
            var d = new float[Mathf.Max(da.Length, db.Length)];
            for (int i = 0; i < d.Length; i++) d[i] = (i < da.Length ? da[i] : 0) + (i < db.Length ? db[i] : 0);
            return Clip("mix", d);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, Mathf.Max(1, data.Length), 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
