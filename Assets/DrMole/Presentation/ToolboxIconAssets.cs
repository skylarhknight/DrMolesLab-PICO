using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrMole.Presentation
{
    // Dedicated inventory miniatures. Their meshes/materials are cosmetic; the
    // inventory and full-size tool retain all interaction and scientific state.
    public sealed class ToolboxIconAssets : ScriptableObject
    {
        static readonly string[] Required =
        {
            "PeriodicTable", "Cradle", "MatterMaker", "ThermalChamber", "WhyLens",
            "ComparisonStand", "DiscoveryCabinet", "RecoveryTray", "ReactionStation"
        };

        [SerializeField] string[] _names;
        [SerializeField] GameObject[] _prefabs;
        static ToolboxIconAssets _loaded;

        public int Count => _names?.Length ?? 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _loaded = null;

        public void Configure(string[] names, GameObject[] prefabs)
        {
            if (names == null || prefabs == null || names.Length != Required.Length || names.Length != prefabs.Length)
                throw new ArgumentException("The toolbox icon catalog requires exactly nine tool icons, excluding Dr. Mole.");
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < names.Length; i++)
                if (Array.IndexOf(Required, names[i]) < 0 || !unique.Add(names[i]) || prefabs[i] == null)
                    throw new ArgumentException("Missing, unknown or duplicate toolbox icon: " + names[i]);
            _names = (string[])names.Clone();
            _prefabs = (GameObject[])prefabs.Clone();
        }

        // Normalized, static art. The inventory fits this instance into its icon
        // cell; it does not instantiate a working tool or an interaction component.
        public static GameObject Create(ToolId id, Transform parent)
        {
            string name = id.ToString();
            if (Array.IndexOf(Required, name) < 0)
                throw new ArgumentOutOfRangeException(nameof(id), id, "Dr. Mole uses his preserved character icon; this catalog contains only the nine other tools.");
            if (_loaded == null) _loaded = Resources.Load<ToolboxIconAssets>("ToolboxIconAssets");
            if (_loaded == null)
                throw new InvalidOperationException("Missing ToolboxIconAssets. Run ToolboxIconAssetBuilder.Build.");
            if (_loaded._names == null || _loaded._prefabs == null || _loaded._names.Length != _loaded._prefabs.Length)
                throw new InvalidOperationException("Invalid ToolboxIconAssets catalog. Run ToolboxIconAssetBuilder.BuildRuntimeCatalog.");
            int index = Array.IndexOf(_loaded._names, name);
            if (index < 0 || _loaded._prefabs[index] == null)
                throw new InvalidOperationException("Missing authored toolbox icon: " + name);
            var instance = Instantiate(_loaded._prefabs[index], parent, false);
            instance.name = "Toolbox Icon - " + name;
            return instance;
        }
    }
}
