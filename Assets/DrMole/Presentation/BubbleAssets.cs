using System;
using System.Collections.Generic;
using UnityEngine;

namespace DrMole.Presentation
{
    // One serialized reference catalog includes the authored prefabs and their dependencies in both players.
    // Only the catalog is loaded by resource name; individual model paths never enter runtime code.
    public sealed class BubbleAssets : ScriptableObject
    {
        [SerializeField] string[] _names;
        [SerializeField] BubbleVisual[] _prefabs;
        static BubbleAssets _loaded;

        public int Count => _names?.Length ?? 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _loaded = null;

        public void Configure(string[] names, BubbleVisual[] prefabs)
        {
            if (names == null || prefabs == null || names.Length != prefabs.Length || names.Length != 20)
                throw new ArgumentException("The bubble catalog requires all twenty authored icons.");
            var unique = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < names.Length; i++)
                if (string.IsNullOrEmpty(names[i]) || !unique.Add(names[i]) || prefabs[i] == null)
                    throw new ArgumentException("Missing or duplicate bubble catalog entry: " + names[i]);
            _names = (string[])names.Clone();
            _prefabs = (BubbleVisual[])prefabs.Clone();
        }

        public static BubbleVisual Create(string icon, Transform parent)
        {
            if (_loaded == null) _loaded = Resources.Load<BubbleAssets>("BubbleAssets");
            if (_loaded == null)
                throw new InvalidOperationException("Missing BubbleAssets catalog. Run BubbleAssetBuilder.BuildRuntimeCatalog.");
            int index = Array.IndexOf(_loaded._names, icon);
            if (index < 0 || _loaded._prefabs[index] == null)
                throw new InvalidOperationException("Missing authored bubble icon: " + icon);
            var visual = Instantiate(_loaded._prefabs[index], parent, false);
            visual.UseRuntimePresentation();
            return visual;
        }
    }
}
