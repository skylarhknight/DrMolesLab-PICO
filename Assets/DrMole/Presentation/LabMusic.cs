using UnityEngine;

namespace DrMole.Presentation
{
    // F14 background music: gentle looping tracks for the start screen, the passthrough lab, the virtual lab and
    // running experiments, at the Music level under the master volume. Two 2D sources crossfade between tracks.
    // The music ducks under Dr. Mole's voice and dips under a celebration chime, and it carries no information.
    public sealed class LabMusic : MonoBehaviour
    {
        public const float BaseLevel = 0.2f;
        public const float FadeSeconds = 2f;
        public const float SpeechDuck = 0.55f;
        public const float CelebrateDuck = 0.5f;
        const float CelebrateSeconds = 1.2f;
        const float DuckRate = 4f;

        readonly AudioSource[] _sources = new AudioSource[2];
        readonly float[] _fade = new float[2];
        int _current;
        float _duck = 1f;
        bool _paused;

        public MusicTrack Track { get; private set; } = MusicTrack.None;
        public AudioSource Current => _sources[_current];
        public float Duck => _duck;

        public static LabMusic Create(Transform parent)
        {
            var go = Shapes.Empty("Music", parent);
            var music = go.AddComponent<LabMusic>();
            for (int i = 0; i < music._sources.Length; i++)
            {
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.priority = 32;
                source.volume = 0f;
                music._sources[i] = source;
            }
            return music;
        }

        // Crossfades to the track; asking for the playing track again does nothing.
        public void SetTrack(MusicTrack track)
        {
            if (track == Track) return;
            Track = track;
            var clip = LabAudioAssets.Loaded != null ? LabAudioAssets.Loaded.Music(track) : null;
            if (clip == null)
            {
                Debug.Log($"[DrMole] Music: {track} (no clip)");
                return;
            }
            Debug.Log("[DrMole] Music: " + track);
            _current = 1 - _current;
            var next = _sources[_current];
            next.clip = clip;
            next.time = 0f;
            _fade[_current] = 0f;
            next.volume = 0f;
            if (!_paused) next.Play();
        }

        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            foreach (var source in _sources)
            {
                if (source.clip == null) continue;
                if (paused) source.Pause();
                else source.UnPause();
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float duckTarget = LabAudio.Speaking ? SpeechDuck : 1f;
            if (Time.unscaledTime - LabAudio.LastCelebrate < CelebrateSeconds) duckTarget = Mathf.Min(duckTarget, CelebrateDuck);
            _duck = Mathf.MoveTowards(_duck, duckTarget, dt * DuckRate);

            for (int i = 0; i < _sources.Length; i++)
            {
                var source = _sources[i];
                bool wanted = i == _current && Track != MusicTrack.None && source.clip != null;
                _fade[i] = Mathf.MoveTowards(_fade[i], wanted ? 1f : 0f, dt / FadeSeconds);
                // Equal-power fade, so the crossfade does not dip in the middle.
                source.volume = BaseLevel * LabAudio.Music * _duck * Mathf.Sin(_fade[i] * Mathf.PI * 0.5f);
                if (_fade[i] <= 0f && source.isPlaying) source.Stop();
            }
        }
    }
}
