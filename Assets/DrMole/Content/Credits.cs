using System;
using UnityEngine;

namespace DrMole.Content
{
    // F18 credits (credits.json, written by tools/credits/generate_credits.py from docs/SOURCES.xml).
    [Serializable]
    public sealed class CreditsData
    {
        public int schemaVersion;
        public string art;
        public SoftwareCredit[] software;
        public SourceCredit[] sources;

        public const string ResourcePath = "DrMoleContent/credits";
        public const int SupportedSchema = 1;

        public static CreditsData LoadBundled()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) throw new ContentException($"Missing content resource '{ResourcePath}'.");
            return Parse(asset.text);
        }

        public static CreditsData Parse(string json)
        {
            CreditsData data;
            try { data = JsonUtility.FromJson<CreditsData>(json); }
            catch (ArgumentException e) { throw new ContentException("Credits could not be read: " + e.Message); }
            if (data == null || data.schemaVersion != SupportedSchema || data.software == null || data.sources == null)
                throw new ContentException("Credits file is incomplete or from another version.");
            return data;
        }
    }

    [Serializable]
    public sealed class SoftwareCredit
    {
        public string name, by, license, target;
    }

    [Serializable]
    public sealed class SourceCredit
    {
        public string id, title, url;
    }
}
