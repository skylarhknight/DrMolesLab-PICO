using System;
using UnityEngine;

namespace DrMole.Presentation
{
    // Background music tracks (F14). None plays nothing.
    public enum MusicTrack { None, Title, LabMR, LabVR, Experiment }

    // One serialized catalog of the authored lab audio (tools/art/lab_sfx.py cues and room tones, and the
    // tools/art/music_loop.py music loops), built by LabAudioAssetBuilder. Loaded by resource name so the clips are
    // included in both players. Missing entries fall back to LabAudio's procedural sounds, so a missing catalog never
    // silences required feedback or breaks a lab.
    public sealed class LabAudioAssets : ScriptableObject
    {
        public const string ResourceName = "LabAudioAssets";

        [SerializeField] AudioClip[] _cues = Array.Empty<AudioClip>();
        [SerializeField] AudioClip _roomTone, _vrRoomTone;
        [SerializeField] AudioClip _title, _labMR, _labVR, _experiment;

        static LabAudioAssets _loaded;
        static bool _tried;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            _loaded = null;
            _tried = false;
        }

        // Cues are indexed by SoundCue; the builder fills them in enum order.
        public void Configure(AudioClip[] cues, AudioClip roomTone, AudioClip vrRoomTone,
            AudioClip title, AudioClip labMR, AudioClip labVR, AudioClip experiment)
        {
            if (cues == null || cues.Length != Enum.GetValues(typeof(SoundCue)).Length)
                throw new ArgumentException("The audio catalog needs one clip per SoundCue.");
            _cues = (AudioClip[])cues.Clone();
            _roomTone = roomTone;
            _vrRoomTone = vrRoomTone;
            _title = title;
            _labMR = labMR;
            _labVR = labVR;
            _experiment = experiment;
        }

        public static LabAudioAssets Loaded
        {
            get
            {
                if (!_tried)
                {
                    _tried = true;
                    _loaded = Resources.Load<LabAudioAssets>(ResourceName);
                    if (_loaded == null) Debug.LogWarning("[DrMole] No LabAudioAssets catalog; using procedural sounds and no music.");
                }
                return _loaded;
            }
        }

        public AudioClip Cue(SoundCue cue)
        {
            int index = (int)cue;
            return index >= 0 && index < _cues.Length ? _cues[index] : null;
        }

        public AudioClip RoomTone(bool virtualLab) => virtualLab && _vrRoomTone != null ? _vrRoomTone : _roomTone;

        public AudioClip Music(MusicTrack track) => track switch
        {
            MusicTrack.Title => _title,
            MusicTrack.LabMR => _labMR,
            MusicTrack.LabVR => _labVR,
            MusicTrack.Experiment => _experiment,
            _ => null,
        };
    }
}
