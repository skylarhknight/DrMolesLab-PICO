using System;
using UnityEngine;

namespace DrMole.Presentation
{
    // Start screen Settings, remembered between launches (PlayerPrefs). Unreadable or unwritable prefs fall
    // back to the defaults: workbench off, right-handed (menu on the left hand), hints on,
    // name labels on, electron view off, full volume, normal text, full motion, standing,
    // normal reach, effects and ambience at full level, music at 80%, sound not muted, controller haptics on, and the headset's
    // language when it is Simplified Chinese (otherwise English).
    public sealed class LabSettings
    {
        public const string WorkbenchKey = "drmole.workbench";
        public const string LeftHandedKey = "drmole.lefthanded";
        public const string IntroKey = "drmole.intro";
        public const string VolumeKey = "drmole.volume";
        public const string NameLabelsKey = "drmole.namelabels";
        public const string ElectronViewKey = "drmole.electrons";
        public const string HintsKey = "drmole.hints";
        public const string HintsDoneKey = "drmole.hintsdone";
        // Before text size had steps it was on/off; an old "on" reads as Large.
        public const string LargeTextKey = "drmole.largetext";
        public const string TextSizeKey = "drmole.textsize";
        public const string ReducedMotionKey = "drmole.reducedmotion";
        public const string SeatedKey = "drmole.seated";
        public const string ShortReachKey = "drmole.shortreach";
        public const string EffectsVolumeKey = "drmole.effectsvolume";
        public const string VoiceVolumeKey = "drmole.voicevolume";
        public const string AmbienceVolumeKey = "drmole.ambiencevolume";
        public const string MusicVolumeKey = "drmole.musicvolume";
        public const float DefaultMusicVolume = 0.8f;
        public const string MutedKey = "drmole.muted";
        public const string HapticsKey = "drmole.haptics";
        public const string CelebrationsKey = "drmole.celebrations";
        public const string VirtualLabKey = "drmole.virtuallab";
        public const string WorkHeightKey = "drmole.workheight";
        public const string CaptionSizeKey = "drmole.captionsize";
        public const string OcclusionKey = "drmole.occlusion";
        public const string RememberSpotKey = "drmole.rememberspot";
        public const string LanguageKey = "drmole.language";
        // Caption size steps: Normal, Large, Largest (multiplies with Large text).
        public static readonly float[] CaptionScales = { 1f, 1.25f, 1.5f };
        public static readonly string[] CaptionNames = { "Normal", "Large", "Largest" };
        public const float WorkHeightStep = 0.05f;
        public const float WorkHeightLimit = 0.2f;
        public const float VolumeStep = 0.1f;
        // F15 text size steps: Normal, Large, Largest multiply every lab label's size.
        public const float LargeTextScale = 1.3f;
        public static readonly float[] TextScales = { 1f, LargeTextScale, 1.5f };
        public static readonly string[] TextSizeNames = { "Normal", "Large", "Largest" };

        public event Action Changed;

        // Turn the workbench on when a lab starts (the hand menu toggles it during the lab).
        public bool Workbench
        {
            get => GetInt(WorkbenchKey, 0) == 1;
            set => SetInt(WorkbenchKey, value ? 1 : 0);
        }

        // Left-handed: the menu opens on the right hand and default tool slots mirror.
        public bool LeftHanded
        {
            get => GetInt(LeftHandedKey, 0) == 1;
            set => SetInt(LeftHandedKey, value ? 1 : 0);
        }

        // Name above each assembled molecule, or the element above a lone atom.
        public bool NameLabels
        {
            get => GetInt(NameLabelsKey, 1) == 1;
            set => SetInt(NameLabelsKey, value ? 1 : 0);
        }

        // F19: electron clouds and dots on every model (off by default).
        public bool ElectronView
        {
            get => GetInt(ElectronViewKey, 0) == 1;
            set => SetInt(ElectronViewKey, value ? 1 : 0);
        }

        // Legacy preference for programmatic callers of NewLab(). The title screen asks for a mode per new lab.
        public bool Intro(bool introCompleted) => GetInt(IntroKey, 0) == 1;

        // F09 in-sandbox hints for take, join, move, detach and undo.
        public bool Hints
        {
            get => GetInt(HintsKey, 1) == 1;
            set => SetInt(HintsKey, value ? 1 : 0);
        }

        // Which hints the user has already done (SandboxHints.DoneMask), so they are not repeated next launch.
        public int HintsDone
        {
            get => GetInt(HintsDoneKey, 0);
            set => SetInt(HintsDoneKey, value);
        }

        // F15 text size (index into TextScales), on the main Settings page.
        public int TextSize
        {
            get => Mathf.Clamp(GetInt(TextSizeKey, GetInt(LargeTextKey, 0) == 1 ? 1 : 0), 0, TextScales.Length - 1);
            set => SetInt(TextSizeKey, Mathf.Clamp(value, 0, TextScales.Length - 1));
        }

        // Any size above Normal; setting it on chooses Large.
        public bool LargeText
        {
            get => TextSize > 0;
            set => TextSize = value ? 1 : 0;
        }

        public float TextScale => TextScales[TextSize];

        // Shortens or removes cosmetic motion (settle easing, bobbing cues, chamber particle speed); chemistry and
        // feedback are unchanged (EXPERIENCE <chemistry_feedback>).
        public bool ReducedMotion
        {
            get => GetInt(ReducedMotionKey, 0) == 1;
            set => SetInt(ReducedMotionKey, value ? 1 : 0);
        }

        // Seated: tools and screens appear lower and closer to the head's height.
        public bool Seated
        {
            get => GetInt(SeatedKey, 0) == 1;
            set => SetInt(SeatedKey, value ? 1 : 0);
        }

        // Short reach: tools appear closer.
        public bool ShortReach
        {
            get => GetInt(ShortReachKey, 0) == 1;
            set => SetInt(ShortReachKey, value ? 1 : 0);
        }

        public void SetIntro(bool on) => SetInt(IntroKey, on ? 1 : 0);

        // F14 master volume; effects and ambience are levels under it.
        public float Volume
        {
            get => Mathf.Clamp01(GetFloat(VolumeKey, 1f));
            set => SetLevel(VolumeKey, value);
        }

        // Action sounds: joins, breaks, samples, reactions, buttons.
        public float EffectsVolume
        {
            get => Mathf.Clamp01(GetFloat(EffectsVolumeKey, 1f));
            set => SetLevel(EffectsVolumeKey, value);
        }

        public float VoiceVolume
        {
            get => Mathf.Clamp01(GetFloat(VoiceVolumeKey, 1f));
            set => SetLevel(VoiceVolumeKey, value);
        }

        // The lab's quiet room tone.
        public float AmbienceVolume
        {
            get => Mathf.Clamp01(GetFloat(AmbienceVolumeKey, 1f));
            set => SetLevel(AmbienceVolumeKey, value);
        }

        // F14 background music level (starts a little below full so it sits under the lab's sounds).
        public float MusicVolume
        {
            get => Mathf.Clamp01(GetFloat(MusicVolumeKey, DefaultMusicVolume));
            set => SetLevel(MusicVolumeKey, value);
        }

        // Silences everything without losing the levels.
        public bool Muted
        {
            get => GetInt(MutedKey, 0) == 1;
            set => SetInt(MutedKey, value ? 1 : 0);
        }

        // Controller vibration on joins, breaks and rejected joins (hands have none).
        public bool Haptics
        {
            get => GetInt(HapticsKey, 1) == 1;
            set => SetInt(HapticsKey, value ? 1 : 0);
        }

        // F01: the immersive virtual laboratory instead of passthrough (mixed reality is the default).
        public bool VirtualLab
        {
            get => GetInt(VirtualLabKey, 0) == 1;
            set => SetInt(VirtualLabKey, value ? 1 : 0);
        }

        // F15: meters added to the height the lab is laid out at (-0.2 to +0.2 in 5 cm steps).
        public float WorkHeight
        {
            get => Mathf.Clamp(GetFloat(WorkHeightKey, 0f), -WorkHeightLimit, WorkHeightLimit);
            set
            {
                float stepped = Mathf.Round(Mathf.Clamp(value, -WorkHeightLimit, WorkHeightLimit) / WorkHeightStep) * WorkHeightStep;
                try
                {
                    PlayerPrefs.SetFloat(WorkHeightKey, stepped);
                    PlayerPrefs.Save();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DrMole] Could not save a setting: " + e.Message);
                }
                Changed?.Invoke();
            }
        }

        // F15: size of Dr. Mole's guide captions and status line (index into CaptionScales).
        public int CaptionSize
        {
            get => Mathf.Clamp(GetInt(CaptionSizeKey, 0), 0, CaptionScales.Length - 1);
            set => SetInt(CaptionSizeKey, Mathf.Clamp(value, 0, CaptionScales.Length - 1));
        }

        // F17: in mixed reality, real things in front of a model (hands, furniture) hide it where the headset
        // reports depth. Has no effect where depth is unavailable or in the virtual lab.
        public bool Occlusion
        {
            get => GetInt(OcclusionKey, 1) == 1;
            set => SetInt(OcclusionKey, value ? 1 : 0);
        }

        // F17: Load Lab puts the lab back where it was in the room (a spatial anchor) when the headset finds it.
        public bool RememberSpot
        {
            get => GetInt(RememberSpotKey, 1) == 1;
            set => SetInt(RememberSpotKey, value ? 1 : 0);
        }

        // Interface language (LabText.Languages); empty follows the headset's system language.
        public string Language
        {
            get => GetString(LanguageKey, "");
            set
            {
                try
                {
                    PlayerPrefs.SetString(LanguageKey, value ?? "");
                    PlayerPrefs.Save();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DrMole] Could not save a setting: " + e.Message);
                }
                ApplyLanguage();
                Changed?.Invoke();
            }
        }

        // The language labels are shown in now (the setting resolved against the system language).
        public string ActiveLanguage => LabText.Resolve(Language, UnityEngine.Application.systemLanguage);

        public void ApplyLanguage() => LabText.Use(ActiveLanguage);

        // F12: a short chime and note the first time each catalog compound is built.
        public bool Celebrations
        {
            get => GetInt(CelebrationsKey, 1) == 1;
            set => SetInt(CelebrationsKey, value ? 1 : 0);
        }

        void SetLevel(string key, float value)
        {
            // Whole steps so repeated +/- presses land on round percentages.
            float stepped = Mathf.Round(Mathf.Clamp01(value) / VolumeStep) * VolumeStep;
            try
            {
                PlayerPrefs.SetFloat(key, stepped);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Could not save a setting: " + e.Message);
            }
            Apply();
            Changed?.Invoke();
        }

        // Settings with an engine-wide effect.
        public void Apply()
        {
            AudioListener.volume = Muted ? 0f : Volume;
            LabAudio.Effects = EffectsVolume;
            LabAudio.Voice = VoiceVolume;
            LabAudio.Ambience = AmbienceVolume;
            LabAudio.Music = MusicVolume;
            LabHaptics.Enabled = Haptics;
            Shapes.TextScale = TextScale;
            Shapes.CaptionScale = CaptionScales[CaptionSize];
            LabMotion.Reduced = ReducedMotion;
            ApplyLanguage();
        }

        static int GetInt(string key, int fallback)
        {
            try { return PlayerPrefs.GetInt(key, fallback); }
            catch (Exception) { return fallback; }
        }

        static string GetString(string key, string fallback)
        {
            try { return PlayerPrefs.GetString(key, fallback); }
            catch (Exception) { return fallback; }
        }

        static float GetFloat(string key, float fallback)
        {
            try { return PlayerPrefs.GetFloat(key, fallback); }
            catch (Exception) { return fallback; }
        }

        void SetInt(string key, int value)
        {
            try
            {
                PlayerPrefs.SetInt(key, value);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DrMole] Could not save a setting: " + e.Message);
            }
            Changed?.Invoke();
        }
    }
}
