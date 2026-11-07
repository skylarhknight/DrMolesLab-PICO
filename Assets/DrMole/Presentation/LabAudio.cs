using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace DrMole.Presentation
{
    // F14 action sounds. Every cue mirrors something already shown on screen (tooltip, readout, animation), so
    // muting loses no information (EXPERIENCE <chemistry_feedback>).
    public enum SoundCue { Join, Break, Reject, Sample, React, Save, Press, Celebrate }

    // F14: shared lab sound. Short procedural cues (no imported assets or downloads) through a small pool of spatial
    // sources, an effects level and an ambience level under the master volume (AudioListener). LabSettings sets the
    // levels; everything that plays lab sound multiplies its own level by Effects or Ambience.
    public static class LabAudio
    {
        const int PoolSize = 6;
        const int Rate = 24000;

        // Effects and ambience levels (0..1), applied under the master volume.
        public static float Effects = 1f;
        public static float Ambience = 1f;

        static readonly Dictionary<SoundCue, AudioClip> Clips = new Dictionary<SoundCue, AudioClip>();
        static readonly List<AudioSource> Pool = new List<AudioSource>();
        static GameObject _root;
        static int _next;

        // The last cue played and when (tests, and the "[DrMole] Sound:" log).
        public static SoundCue? LastCue { get; private set; }
        public static int Played { get; private set; }

        static readonly Dictionary<SoundCue, float> Levels = new Dictionary<SoundCue, float>
        {
            { SoundCue.Join, 0.16f }, { SoundCue.Break, 0.16f }, { SoundCue.Reject, 0.14f }, { SoundCue.Sample, 0.18f },
            { SoundCue.React, 0.2f }, { SoundCue.Save, 0.16f }, { SoundCue.Press, 0.08f }, { SoundCue.Celebrate, 0.18f },
        };

        public static void Play(SoundCue cue, Vector3 position)
        {
            LastCue = cue;
            Played++;
            if (Effects <= 0f) return;
            var source = NextSource();
            source.transform.position = position;
            source.Stop();
            source.clip = Clip(cue);
            source.volume = Levels[cue] * Effects;
            source.Play();
        }

        public static AudioClip Clip(SoundCue cue)
        {
            if (Clips.TryGetValue(cue, out var clip) && clip != null) return clip;
            clip = Make(cue);
            Clips[cue] = clip;
            return clip;
        }

        static AudioSource NextSource()
        {
            if (_root == null)
            {
                _root = new GameObject("[DrMole] Lab Audio");
                Object.DontDestroyOnLoad(_root);
                Pool.Clear();
                for (int i = 0; i < PoolSize; i++)
                {
                    var go = new GameObject("Cue " + i);
                    go.transform.SetParent(_root.transform, false);
                    var source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 1f;
                    source.dopplerLevel = 0f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                    source.minDistance = 0.3f;
                    source.maxDistance = 3f;
                    Pool.Add(source);
                }
            }
            var next = Pool[_next];
            _next = (_next + 1) % Pool.Count;
            return next;
        }

        static AudioClip Make(SoundCue cue)
        {
            switch (cue)
            {
                // Two low falling blips: "no".
                case SoundCue.Reject: return Synth("Reject", 0.22f, (t, u) =>
                {
                    float blip = t < 0.08f ? Env(t, 0.08f) : t > 0.12f ? Env(t - 0.12f, 0.1f) : 0f;
                    return Square(t, t < 0.1f ? 240f : 200f) * blip * 0.25f;
                });
                // A rising three-note sparkle.
                case SoundCue.Sample: return Notes("Sample", new[] { 660f, 880f, 1175f }, 0.07f, 0.35f);
                // A soft whoosh into two bright notes.
                case SoundCue.React: return Synth("React", 0.55f, (t, u) =>
                {
                    float whoosh = Noise() * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.25f)) * 0.18f;
                    float bell = t > 0.22f ? Tone(t, t > 0.36f ? 1047f : 784f) * Mathf.Exp(-(t - 0.22f) * 7f) * 0.35f : 0f;
                    return whoosh + bell;
                });
                case SoundCue.Save: return Notes("Save", new[] { 523f, 784f }, 0.09f, 0.3f);
                case SoundCue.Press: return Synth("Press", 0.035f, (t, u) => Tone(t, 1400f) * (1f - u) * 0.3f);
                case SoundCue.Celebrate: return Notes("Celebrate", new[] { 523f, 659f, 784f, 1047f }, 0.08f, 0.45f);
                case SoundCue.Break: return Sweep("Break", 0.095f, 600f, 160f);
                default: return Sweep("Join", 0.14f, 440f, 740f);
            }
        }

        // Boiling: a seamless two-second loop of random soft pops over a faint hiss.
        public static AudioClip BoilLoop()
        {
            if (_boil != null) return _boil;
            var random = new System.Random(7);
            const float seconds = 2f;
            var samples = new float[(int)(Rate * seconds)];
            for (int i = 0; i < samples.Length; i++) samples[i] = ((float)random.NextDouble() * 2f - 1f) * 0.02f;
            for (int pop = 0; pop < 26; pop++)
            {
                int start = random.Next(samples.Length);
                float frequency = 300f + (float)random.NextDouble() * 500f;
                int length = Rate / 25;
                for (int k = 0; k < length; k++)
                {
                    float t = (float)k / Rate;
                    samples[(start + k) % samples.Length] += Mathf.Sin(2f * Mathf.PI * frequency * (1f + t * 6f) * t) * Mathf.Exp(-t * 70f) * 0.3f;
                }
            }
            _boil = AudioClip.Create("Boil", samples.Length, 1, Rate, false);
            _boil.SetData(samples, 0);
            return _boil;
        }

        // Ambience: a quiet, seamless eight-second room tone (low hum and slow filtered air).
        public static AudioClip AmbienceLoop()
        {
            if (_ambience != null) return _ambience;
            var random = new System.Random(11);
            const int seconds = 8;
            int fade = Rate / 2;
            // One fade's worth extra, folded onto the start, so the trimmed loop is exactly eight seconds.
            var samples = new float[Rate * seconds + fade];
            float lowpass = 0f;
            var air = new float[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                lowpass += (((float)random.NextDouble() * 2f - 1f) - lowpass) * 0.02f;
                air[i] = lowpass;
            }
            // Crossfade the ends so the noise loops without a click; the hum frequencies fit whole cycles.
            for (int i = 0; i < samples.Length; i++)
            {
                float a = air[i];
                if (i < fade) a = Mathf.Lerp(air[samples.Length - fade + i], a, (float)i / fade);
                float t = (float)i / Rate;
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / seconds);
                samples[i] = (a * 0.5f + Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.05f + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.025f) * swell;
            }
            _ambience = AudioClip.Create("Ambience", samples.Length - fade, 1, Rate, false);
            var trimmed = new float[samples.Length - fade];
            System.Array.Copy(samples, trimmed, trimmed.Length);
            _ambience.SetData(trimmed, 0);
            return _ambience;
        }

        static AudioClip _boil, _ambience;
        static readonly System.Random Random = new System.Random(3);

        static float Noise() => (float)Random.NextDouble() * 2f - 1f;
        static float Tone(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t) + 0.2f * Mathf.Sin(4f * Mathf.PI * f * t);
        static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.6f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.4f;
        static float Env(float t, float length) => Mathf.Min(t / 0.005f, 1f) * Mathf.Pow(Mathf.Clamp01(1f - t / length), 2f);

        static AudioClip Notes(string name, float[] notes, float spacing, float duration) => Synth(name, duration, (t, u) =>
        {
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float start = n * spacing;
                if (t >= start) sum += Tone(t - start, notes[n]) * Mathf.Min((t - start) / 0.004f, 1f) * Mathf.Exp(-(t - start) * 9f);
            }
            return sum * 0.28f;
        });

        static AudioClip Sweep(string name, float duration, float from, float to)
        {
            float phase = 0f;
            return Synth(name, duration, (t, u) =>
            {
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, u) / Rate;
                return (Mathf.Sin(phase) + 0.18f * Mathf.Sin(phase * 2f)) * Mathf.Min(t / 0.006f, 1f) * Mathf.Pow(1f - u, 2f) * 0.45f;
            });
        }

        static AudioClip Synth(string name, float duration, System.Func<float, float, float> sample)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Clamp(sample((float)i / Rate, (float)i / (samples.Length - 1)), -1f, 1f);
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }

    // F14 controller haptics. Only interactors driven by a controller carry a HapticImpulsePlayer (the starter rig's
    // Left/Right Controller); hand tracking has none, so pulses are skipped there. Haptics only ever repeat a visible cue.
    public static class LabHaptics
    {
        public static bool Enabled = true;
        public static int Sent { get; private set; }

        public const float Light = 0.2f;
        public const float Medium = 0.4f;
        public const float Strong = 0.6f;

        public static bool Pulse(Object interactor, float amplitude, float duration = 0.05f)
        {
            if (!Enabled || interactor == null) return false;
            var component = interactor as Component;
            if (component == null) return false;
            var player = component.GetComponentInParent<HapticImpulsePlayer>();
            if (player == null || !player.isActiveAndEnabled) return false;
            Sent++;
            return player.SendHapticImpulse(amplitude, duration);
        }
    }

    // F14 room tone: a looping 2D ambience while a lab is open, at the Ambience level.
    public sealed class LabAmbience : MonoBehaviour
    {
        AudioSource _source;
        public bool Playing { get; private set; }

        public static LabAmbience Create(Transform parent)
        {
            var go = Shapes.Empty("Ambience", parent);
            var ambience = go.AddComponent<LabAmbience>();
            ambience._source = go.AddComponent<AudioSource>();
            ambience._source.playOnAwake = false;
            ambience._source.loop = true;
            ambience._source.spatialBlend = 0f;
            ambience._source.clip = LabAudio.AmbienceLoop();
            return ambience;
        }

        public void SetPlaying(bool playing)
        {
            Playing = playing;
            if (playing && !_source.isPlaying) _source.Play();
            else if (!playing) _source.Stop();
        }

        void Update() => _source.volume = 0.12f * LabAudio.Ambience;
    }
}
