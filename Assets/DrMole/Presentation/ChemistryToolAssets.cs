using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrMole.Presentation
{
    // Cosmetic models only. Tool factories retain ownership of colliders, controls and scientific state.
    public sealed class ChemistryToolAssets : ScriptableObject
    {
        static readonly string[] Required =
        {
            "Guide", "PeriodicTable", "Cradle", "MatterMaker", "ThermalChamber", "LensDock", "WhyLens",
            "ComparisonStand", "ReferenceVial", "ReactionStation", "DiscoveryCabinet", "RecoveryTray",
            "TemperatureDial", "Grip", "Workbench", "VillageGrip"
        };

        [SerializeField] string[] _names;
        [SerializeField] GameObject[] _prefabs;
        static ChemistryToolAssets _loaded;

        public int Count => _names?.Length ?? 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _loaded = null;

        public void Configure(string[] names, GameObject[] prefabs)
        {
            if (names == null || prefabs == null || names.Length != Required.Length || names.Length != prefabs.Length)
                throw new ArgumentException("The chemistry tool catalog requires all sixteen authored models, including the preserved original grip.");
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < names.Length; i++)
                if (Array.IndexOf(Required, names[i]) < 0 || !unique.Add(names[i]) || prefabs[i] == null)
                    throw new ArgumentException("Missing, unknown or duplicate chemistry tool model: " + names[i]);
            _names = (string[])names.Clone();
            _prefabs = (GameObject[])prefabs.Clone();
        }

        // Full tools are authored in meters at the existing factory's origin. Grip alone is a unit mesh.
        public static GameObject Create(string model, Transform parent)
        {
            if (_loaded == null) _loaded = Resources.Load<ChemistryToolAssets>("ChemistryToolAssets");
            if (_loaded == null)
                throw new InvalidOperationException("Missing ChemistryToolAssets. Run ChemistryToolAssetBuilder.Build.");
            int index = Array.IndexOf(_loaded._names, model);
            if (index < 0 || _loaded._prefabs[index] == null)
                throw new InvalidOperationException("Missing authored chemistry tool model: " + model);
            var instance = Instantiate(_loaded._prefabs[index], parent, false);
            instance.name = "Chemistry Art - " + model;
            return instance;
        }
    }
}
