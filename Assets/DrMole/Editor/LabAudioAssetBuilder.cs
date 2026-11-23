using System;
using System.IO;
using System.Linq;
using DrMole.Presentation;
using UnityEditor;
using UnityEngine;

namespace DrMole.Editor
{
    // F14 audio: applies mobile import settings to the authored sound effects (tools/art/lab_sfx.py) and music loops
    // (tools/art/music_loop.py), then serializes them into Resources/LabAudioAssets.asset so both players include them.
    // Idempotent: unity run . -- -executeMethod DrMole.Editor.LabAudioAssetBuilder.Build
    public static class LabAudioAssetBuilder
    {
        public const string Root = "Assets/DrMole/Art/Audio";
        const string CatalogPath = "Assets/DrMole/Resources/LabAudioAssets.asset";

        [MenuItem("DrMole/Audio/Build lab audio catalog")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var cues = Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>()
                .Select(cue => Effect(cue.ToString())).ToArray();
            var roomTone = Effect("RoomTone", loop: true);
            var vrRoomTone = Effect("VRRoomTone", loop: true);
            var catalog = AssetDatabase.LoadAssetAtPath<LabAudioAssets>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<LabAudioAssets>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.Configure(cues, roomTone, vrRoomTone,
                Music("Title"), Music("LabMR"), Music("LabVR"), Music("Experiment"));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DrMole] Lab audio catalog: {cues.Length} cues, 2 room tones and 4 music loops for PICO and Quest.");
        }

        // Short cues decompress once (no per-play decode); the longer room-tone loops stay compressed in memory.
        static AudioClip Effect(string name, bool loop = false)
        {
            string path = Root + "/SFX/" + name + ".wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new FileNotFoundException("Run python3 tools/art/lab_sfx.py first.", path);
            importer.forceToMono = true;
            importer.loadInBackground = loop;
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.6f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // Music streams from disk so a two-minute stereo loop never sits decoded in memory.
        static AudioClip Music(string name)
        {
            string path = Root + "/Music/" + name + ".ogg";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new FileNotFoundException("Run python3 tools/art/music_loop.py first.", path);
            importer.forceToMono = false;
            importer.loadInBackground = true;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.5f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
