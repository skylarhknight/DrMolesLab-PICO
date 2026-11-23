using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace DrMole.Presentation
{
    // F14 action sounds. Every cue mirrors something already shown on screen (tooltip, readout, animation), so
    // muting loses no information (EXPERIENCE <chemistry_feedback>).
    // Append new cues at the end: LabAudioAssets stores the authored clips in this order.
    public enum SoundCue
    {
        Join, Break, Reject, Sample, React, Save, Press, Celebrate,
        Pickup, PutDown, MenuOpen, MenuClose, PageTurn, Hover, Step, Undo, Critter,
    }

    // F14: shared lab sound through a small pool of spatial sources, with effects, ambience, voice and music levels
    // under the master volume (AudioListener). Cues use the original authored clips in LabAudioAssets
    // (tools/art/lab_sfx.py) and fall back to the procedural versions below. LabSettings sets the levels; everything
    // that plays lab sound multiplies its own level by Effects, Ambience, Voice or Music.
    public static class LabAudio
    {
        const int PoolSize = 8;
        const int Rate = 24000;

        // Effects, ambience, voice and music levels (0..1), applied under the master volume.
        public static float Effects = 1f;
        public static float Ambience = 1f;
        public static float Voice = 1f;
        public static float Music = 1f;

        // True while Dr. Mole's caption is being revealed; LabMusic ducks under his voice.
        public static bool Speaking;

        // When the last celebration chime played (LabMusic dips under it).
        public static float LastCelebrate { get; private set; } = -100f;

        // Hover ticks are rate-limited so sweeping a ray across a panel does not chatter.
        const float HoverInterval = 0.09f;
        static float _lastHover = -1f;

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
            { SoundCue.Pickup, 0.09f }, { SoundCue.PutDown, 0.09f }, { SoundCue.MenuOpen, 0.1f }, { SoundCue.MenuClose, 0.09f },
            { SoundCue.PageTurn, 0.08f }, { SoundCue.Hover, 0.04f }, { SoundCue.Step, 0.14f }, { SoundCue.Undo, 0.1f },
            { SoundCue.Critter, 0.12f },
        };

        // Pitch spread per cue so repeats are not identical; melodic cues stay in tune.
        static float PitchSpread(SoundCue cue) => cue switch
        {
            SoundCue.Celebrate or SoundCue.Save or SoundCue.Sample or SoundCue.Step or SoundCue.React => 0f,
            SoundCue.Critter => 0.12f,
            _ => 0.04f,
        };

        static readonly System.Random PitchRandom = new System.Random(5);

        public static void Play(SoundCue cue, Vector3 position)
        {
            if (cue == SoundCue.Hover)
            {
                if (Time.unscaledTime - _lastHover < HoverInterval) return;
                _lastHover = Time.unscaledTime;
            }
            LastCue = cue;
            Played++;
            if (cue == SoundCue.Celebrate) LastCelebrate = Time.unscaledTime;
            if (Effects <= 0f) return;
            var source = NextSource();
            source.transform.position = position;
            source.Stop();
            source.clip = Clip(cue);
            source.volume = Levels[cue] * Effects;
            float spread = PitchSpread(cue);
            source.pitch = 1f + spread * ((float)PitchRandom.NextDouble() * 2f - 1f);
            source.Play();
        }

        // The authored clip when the catalog has one, otherwise a procedural stand-in.
        public static AudioClip Clip(SoundCue cue)
        {
            var authored = LabAudioAssets.Loaded != null ? LabAudioAssets.Loaded.Cue(cue) : null;
            if (authored != null) return authored;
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
                case SoundCue.Pickup: return Sweep("Pickup", 0.12f, 520f, 780f);
                case SoundCue.PutDown: return Sweep("PutDown", 0.12f, 400f, 260f);
                case SoundCue.MenuOpen: return Notes("MenuOpen", new[] { 880f, 1319f }, 0.06f, 0.25f);
                case SoundCue.MenuClose: return Notes("MenuClose", new[] { 1319f, 880f }, 0.06f, 0.25f);
                case SoundCue.PageTurn: return Synth("PageTurn", 0.1f, (t, u) => Noise() * Mathf.Sin(Mathf.PI * u) * 0.25f);
                case SoundCue.Hover: return Synth("Hover", 0.03f, (t, u) => Tone(t, 2100f) * (1f - u) * 0.2f);
                case SoundCue.Step: return Notes("Step", new[] { 1175f, 1760f }, 0.09f, 0.4f);
                case SoundCue.Undo: return Sweep("Undo", 0.16f, 660f, 440f);
                case SoundCue.Critter: return Sweep("Critter", 0.09f, 2600f, 3400f);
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

        // Dr. Mole's babble: one short, original voiced blip per letter. Five vowel colors (a, e, i, o, u) with
        // their own pair of resonances, each in a few contour variants (flat, scoop up, droop). Formant synthesis
        // only, no recorded speech. Clips are shared across lines and lab sessions.
        public const int BabbleVowels = 5;
        public const int BabbleVariants = 3;
        const float BabblePitch = 262f;
        static readonly AudioClip[] Blips = new AudioClip[BabbleVowels * BabbleVariants];
        static readonly float[] FirstFormant = { 760f, 500f, 320f, 520f, 350f };
        static readonly float[] SecondFormant = { 1300f, 1850f, 2300f, 920f, 800f };
        static readonly string VowelNames = "aeiou";

        // Vowel color for a caption glyph: vowels map to themselves, consonants to a stable neighbor,
        // CJK and other scripts by code point.
        public static int BabbleVowel(char glyph)
        {
            int vowel = VowelNames.IndexOf(char.ToLowerInvariant(glyph));
            if (vowel >= 0) return vowel;
            return (char.ToLowerInvariant(glyph) * 7) % BabbleVowels;
        }

        public static AudioClip MoleBlip(int vowel, int variant)
        {
            vowel = ((vowel % BabbleVowels) + BabbleVowels) % BabbleVowels;
            variant = ((variant % BabbleVariants) + BabbleVariants) % BabbleVariants;
            int index = vowel * BabbleVariants + variant;
            if (Blips[index] != null) return Blips[index];
            var harmonics = new float[14];
            for (int h = 1; h < harmonics.Length; h++)
            {
                float hz = h * BabblePitch;
                float f1 = (hz - FirstFormant[vowel]) / 190f;
                float f2 = (hz - SecondFormant[vowel]) / 290f;
                harmonics[h] = (Mathf.Exp(-f1 * f1) + .65f * Mathf.Exp(-f2 * f2) + .12f) / Mathf.Sqrt(h);
            }
            // Contours: flat, a little upward scoop, a little droop.
            float from = variant == 1 ? .9f : variant == 2 ? 1.06f : 1f;
            float to = variant == 1 ? 1.1f : variant == 2 ? .92f : 1.02f;
            float phase = 0f;
            return Blips[index] = Synth($"Dr. Mole vowel {VowelNames[vowel]} {variant + 1}", .05f, (t, u) =>
            {
                phase += 2f * Mathf.PI * BabblePitch * Mathf.Lerp(from, to, u) / Rate;
                float sample = 0f;
                for (int h = 1; h < harmonics.Length; h++)
                    sample += harmonics[h] * Mathf.Sin(phase * h);
                float envelope = Mathf.Min(1f, t / .004f) * Mathf.SmoothStep(0f, 1f, (1f - u) * 2.2f);
                return sample * envelope * .3f;
            });
        }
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

    // F14 room tone: a looping 2D ambience while a lab is open, at the Ambience level. The virtual lab adds
    // distant birdsong through its windows; the passthrough lab keeps a plain, warm room bed.
    public sealed class LabAmbience : MonoBehaviour
    {
        AudioSource _source;
        public bool Playing { get; private set; }
        public bool Virtual { get; private set; }

        public static LabAmbience Create(Transform parent)
        {
            var go = Shapes.Empty("Ambience", parent);
            var ambience = go.AddComponent<LabAmbience>();
            ambience._source = go.AddComponent<AudioSource>();
            ambience._source.playOnAwake = false;
            ambience._source.loop = true;
            ambience._source.spatialBlend = 0f;
            ambience._source.clip = RoomClip(false);
            return ambience;
        }

        static AudioClip RoomClip(bool virtualLab)
        {
            var authored = LabAudioAssets.Loaded != null ? LabAudioAssets.Loaded.RoomTone(virtualLab) : null;
            return authored != null ? authored : LabAudio.AmbienceLoop();
        }

        public void SetVirtual(bool virtualLab)
        {
            Virtual = virtualLab;
            var clip = RoomClip(virtualLab);
            if (_source.clip == clip) return;
            bool playing = _source.isPlaying;
            _source.clip = clip;
            if (playing) _source.Play();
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
