using System;
using UnityEngine;

namespace DrMole.Presentation
{
    // Authored appearance and complete clip data only; behavior belongs to DrMoleCharacter.
    public sealed class DrMoleCharacterAssets : ScriptableObject
    {
        [SerializeField] GameObject _prefab;
        [SerializeField] GameObject _iconPrefab;
        [SerializeField] string _headPath;
        [SerializeField] string[] _clipNames;
        [SerializeField] AnimationClip[] _clips;
        static DrMoleCharacterAssets _loaded;

        public GameObject Prefab => _prefab;
        public GameObject IconPrefab => _iconPrefab;
        public string HeadPath => _headPath;
        public int ClipCount => _clips?.Length ?? 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _loaded = null;

        public static DrMoleCharacterAssets Load()
        {
            if (_loaded == null) _loaded = Resources.Load<DrMoleCharacterAssets>("DrMoleCharacterAssets");
            if (_loaded == null)
                throw new InvalidOperationException("Missing DrMoleCharacterAssets. Run DrMoleCharacterAssetBuilder.Build.");
            return _loaded;
        }

        public void Configure(GameObject prefab, GameObject iconPrefab, string headPath, string[] names, AnimationClip[] clips)
        {
            if (prefab == null || iconPrefab == null || string.IsNullOrEmpty(headPath)
                || names == null || clips == null || names.Length != 10 || clips.Length != names.Length)
                throw new ArgumentException("The character requires its prefab, static icon, head path and all ten clips.");
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] == null || !clips[i].legacy || Array.IndexOf(names, names[i]) != i)
                    throw new ArgumentException("Missing, non-Legacy or duplicate character clip: " + names[i]);
            _prefab = prefab;
            _iconPrefab = iconPrefab;
            _headPath = headPath;
            _clipNames = (string[])names.Clone();
            _clips = (AnimationClip[])clips.Clone();
        }

        public AnimationClip GetClip(string name)
        {
            int index = Array.IndexOf(_clipNames, name);
            if (index < 0) throw new ArgumentException("Unknown Dr Mole clip: " + name, nameof(name));
            return _clips[index];
        }

        public GameObject Create(Transform parent)
        {
            var instance = Instantiate(_prefab, parent, false);
            instance.name = "Dr Mole Character";
            return instance;
        }

        public GameObject CreateIcon(Transform parent)
        {
            var instance = Instantiate(_iconPrefab, parent, false);
            instance.name = "Dr Mole Icon";
            return instance;
        }

        public Transform FindHead(GameObject instance)
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            var head = instance.transform.Find(_headPath);
            if (head == null) throw new InvalidOperationException("Dr Mole prefab has lost its Head bone: " + _headPath);
            return head;
        }
    }
}
