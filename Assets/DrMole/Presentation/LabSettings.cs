using System;
using UnityEngine;

namespace DrMole.Presentation
{
    // Start screen Settings, remembered between launches (PlayerPrefs). Unreadable or unwritable prefs fall
    // back to the defaults: workbench off, right-handed (menu on the left palm), intro for first-time users,
    // name labels on, full volume.
    public sealed class LabSettings
    {
        public const string WorkbenchKey = "drmole.workbench";
        public const string LeftHandedKey = "drmole.lefthanded";
        public const string IntroKey = "drmole.intro";
        public const string VolumeKey = "drmole.volume";
        public const string NameLabelsKey = "drmole.namelabels";
        public const float VolumeStep = 0.1f;

        public event Action Changed;

        // Turn the workbench on when a lab starts (the palm menu toggles it during the lab).
        public bool Workbench
        {
            get => GetInt(WorkbenchKey, 0) == 1;
            set => SetInt(WorkbenchKey, value ? 1 : 0);
        }

        // Left-handed: the menu opens on the right palm and default tool slots mirror.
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

        // New Lab plays the guided intro; until chosen, only users who have not finished it get it.
        public bool Intro(bool introCompleted)
        {
            int stored = GetInt(IntroKey, -1);
            return stored < 0 ? !introCompleted : stored == 1;
        }

        public void SetIntro(bool on) => SetInt(IntroKey, on ? 1 : 0);

        public float Volume
        {
            get => Mathf.Clamp01(GetFloat(VolumeKey, 1f));
            set
            {
                // Whole steps so repeated +/- presses land on round percentages.
                float stepped = Mathf.Round(Mathf.Clamp01(value) / VolumeStep) * VolumeStep;
                try
                {
                    PlayerPrefs.SetFloat(VolumeKey, stepped);
                    PlayerPrefs.Save();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DrMole] Could not save a setting: " + e.Message);
                }
                Apply();
                Changed?.Invoke();
            }
        }

        // Settings with an engine-wide effect.
        public void Apply() => AudioListener.volume = Volume;

        static int GetInt(string key, int fallback)
        {
            try { return PlayerPrefs.GetInt(key, fallback); }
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
