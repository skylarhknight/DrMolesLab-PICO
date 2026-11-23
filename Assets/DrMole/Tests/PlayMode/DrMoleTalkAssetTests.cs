#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Verify the real imported lip and mouth lining, independent of the speech state machine.
    public sealed class DrMoleTalkAssetTests
    {
        const int Fps = 24, Layer = 29, Width = 768, Height = 576;
        const string Folder = "artifacts/dr-mole-talk/unity";
        static readonly string[] OtherClips = { "Idle", "Idle_PawDrum", "Idle_LookAround", "Wave", "Approve",
            "Disapprove", "DigDown", "PopUp", "Hide_Peek", "Chemistry" };
        GameObject _root, _model;
        Transform _jaw, _head;
        SkinnedMeshRenderer _skin, _mouth;
        Mesh _scratch;
        Camera _camera;
        Quaternion _closedJaw;
        Vector3[] _lipRest, _liningRest;
        Matrix4x4 _restHeadInverse;
        int[] _lipIndices;

        [Serializable] sealed class Report
        {
            public string unityVersion;
            public int fps, uniqueFrames, lowerLipVertices, liningVertices, distinctOpeningBeats, strongestFrame;
            public float durationSeconds, strongestJawDegrees, maximumLipDisplacementMm, maximumLiningDisplacementMm,
                seamLipDisplacementMm, seamLiningDisplacementMm, largestAdjacentLipChangeMm, largestPriorClipJawDegrees;
            public bool recordedAllFrames;
        }

        [UnityTest]
        public IEnumerator ImportedTalkOpensLowerLipLoopsClosedAndPreservesOtherPerformances()
        {
            var catalog = DrMoleCharacterAssets.Load();
            var talk = catalog.GetClip("Talk");
            Assert.IsTrue(talk.legacy);
            Assert.AreEqual(WrapMode.Loop, talk.wrapMode);
            Assert.AreEqual(11, catalog.ClipCount);
            int count = Mathf.RoundToInt(talk.length * Fps);
            Assert.Greater(count, 12);
            Directory.CreateDirectory(Folder);
            bool record = Environment.GetEnvironmentVariable("DRMOLE_RECORD_PREVIEW") == "1";
            if (record) Directory.CreateDirectory(Path.Combine(Folder, "frames"));
            var oldMode = RenderSettings.ambientMode;
            var oldAmbient = RenderSettings.ambientLight;
            _root = new GameObject("Authored talk review");
            _root.transform.position = new Vector3(8, 4, 10);
            _scratch = new Mesh();
            try
            {
                _model = catalog.Create(_root.transform);
                _model.GetComponent<Animation>().Stop();
                _model.GetComponent<Animation>().enabled = false;
                _head = catalog.FindHead(_model);
                _jaw = _head.Find("Jaw");
                Assert.IsNotNull(_jaw, "Jaw must inherit the repaired Head rig.");
                var skins = _model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                _skin = skins.Single(r => r.name == "Mole_Skin");
                _mouth = skins.Single(r => r.name == "Mouth_Interior");
                Assert.Contains(_jaw, _mouth.bones);
                foreach (Transform t in _model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                SetUpCamera();
                catalog.GetClip("Idle").SampleAnimation(_model, 0);
                _closedJaw = _jaw.localRotation;
                _restHeadInverse = _head.worldToLocalMatrix;
                _lipRest = BakeWorld(_skin);
                _liningRest = BakeWorld(_mouth);
                _lipIndices = Enumerable.Range(0, _lipRest.Length).Where(i =>
                {
                    var p = _model.transform.InverseTransformPoint(_lipRest[i]);
                    // Neutral lower lip below the nose. Original Blender units map (x,y,z) => (-x,z,-y).
                    return p.x >= -.067f && p.x <= -.005f && p.y >= .203f && p.y <= .225f && p.z >= .390f && p.z <= .455f;
                }).ToArray();
                Assert.GreaterOrEqual(_lipIndices.Length, 4, "The fixed lower-lip region must include real Mole_Skin vertices.");
                Assert.GreaterOrEqual(_liningRest.Length, 6);
                var report = new Report { unityVersion = UnityEngine.Application.unityVersion, fps = Fps, uniqueFrames = count,
                    durationSeconds = talk.length, lowerLipVertices = _lipIndices.Length, liningVertices = _liningRest.Length,
                    recordedAllFrames = record };
                var csv = new List<string> { "frame_zero_based,seconds,jaw_angle_deg,lower_lip_max_mm,lining_max_mm" };
                var lip = new float[count];
                // Sample every authored frame without the repeated endpoint (the PNG run can loop as-is).
                for (int f = 0; f < count; f++)
                {
                    talk.SampleAnimation(_model, f / (float)Fps);
                    var movement = Measure();
                    float angle = Quaternion.Angle(_closedJaw, _jaw.localRotation);
                    lip[f] = movement.x;
                    if (movement.x > report.maximumLipDisplacementMm)
                    {
                        report.maximumLipDisplacementMm = movement.x;
                        report.strongestFrame = f;
                    }
                    report.strongestJawDegrees = Mathf.Max(report.strongestJawDegrees, angle);
                    report.maximumLiningDisplacementMm = Mathf.Max(report.maximumLiningDisplacementMm, movement.y);
                    csv.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1:F5},{2:F4},{3:F4},{4:F4}", f, f / (float)Fps, angle, movement.x, movement.y));
                    if (record)
                    {
                        // The native skinned draw buffers refresh during the player loop after SampleAnimation.
                        yield return null;
                        yield return null;
                        Capture(Path.Combine(Folder, "frames", "frame-" + f.ToString("D4") + ".png"), false);
                    }
                }
                for (int f = 0; f < count; f++)
                    report.largestAdjacentLipChangeMm = Mathf.Max(report.largestAdjacentLipChangeMm, Mathf.Abs(lip[f] - lip[(f + 1) % count]));
                bool armed = true;
                foreach (float displacement in lip)
                {
                    if (armed && displacement >= report.maximumLipDisplacementMm * .45f) { report.distinctOpeningBeats++; armed = false; }
                    if (displacement < report.maximumLipDisplacementMm * .25f) armed = true;
                }
                // Exactly clip.length can wrap to frame zero and conceal a broken final pose.
                talk.SampleAnimation(_model, talk.length - .0001f);
                var seam = Measure();
                report.seamLipDisplacementMm = seam.x;
                report.seamLiningDisplacementMm = seam.y;
                foreach (string name in OtherClips)
                {
                    var clip = catalog.GetClip(name);
                    foreach (float phase in new[] { 0f, .25f, .5f, .75f, .999f })
                    {
                        // Begin wide open: this also proves the prior clip explicitly resets Jaw.
                        talk.SampleAnimation(_model, report.strongestFrame / (float)Fps);
                        clip.SampleAnimation(_model, phase * clip.length);
                        report.largestPriorClipJawDegrees = Mathf.Max(report.largestPriorClipJawDegrees, Quaternion.Angle(_closedJaw, _jaw.localRotation));
                    }
                }
                foreach (bool open in new[] { false, true })
                {
                    talk.SampleAnimation(_model, open ? report.strongestFrame / (float)Fps : 0);
                    yield return null;
                    yield return null;
                    string state = open ? "open" : "closed";
                    Capture(Path.Combine(Folder, state + ".png"), false);
                    Capture(Path.Combine(Folder, state + "-detail.png"), true);
                }
                File.WriteAllLines(Path.Combine(Folder, "mouth-motion.csv"), csv);
                File.WriteAllText(Path.Combine(Folder, "mouth-motion.json"), JsonUtility.ToJson(report, true));
                Assert.Greater(report.strongestJawDegrees, 3f, "Talk must articulate the jaw in the imported clip.");
                Assert.Greater(report.maximumLipDisplacementMm, 3f, "The actual lower facial surface must move, not just the bone.");
                Assert.Greater(report.maximumLiningDisplacementMm, 3f, "The real mouth lining must move with the gape.");
                Assert.GreaterOrEqual(report.distinctOpeningBeats, 2, "Speech requires multiple articulated open/close beats.");
                Assert.Less(lip[0], .5f, "Talk starts with the neutral lower lip.");
                Assert.Less(report.seamLipDisplacementMm, .5f, "The final lip pose must meet the next loop's neutral pose.");
                Assert.Less(report.seamLiningDisplacementMm, .5f, "The mouth lining must also meet across the seam.");
                Assert.Less(report.largestAdjacentLipChangeMm, report.maximumLipDisplacementMm * .60f + 1f,
                    "No single 24fps sample may pop through the majority of the mouth opening.");
                Assert.Less(report.largestPriorClipJawDegrees, .15f, "Existing clips must leave the new jaw at rest, even after Talk.");
            }
            finally
            {
                RenderSettings.ambientMode = oldMode;
                RenderSettings.ambientLight = oldAmbient;
                Object.Destroy(_root);
                Object.Destroy(_scratch);
            }
        }

        Vector3[] BakeWorld(SkinnedMeshRenderer renderer)
        {
            renderer.BakeMesh(_scratch, false);
            var vertices = _scratch.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = renderer.transform.TransformPoint(vertices[i]);
            return vertices;
        }

        Vector2 Measure()
        {
            Matrix4x4 headMotion = _head.localToWorldMatrix * _restHeadInverse;
            var skin = BakeWorld(_skin);
            var lining = BakeWorld(_mouth);
            float lip = 0, interior = 0;
            foreach (int i in _lipIndices) lip = Mathf.Max(lip, Vector3.Distance(skin[i], headMotion.MultiplyPoint3x4(_lipRest[i])));
            for (int i = 0; i < lining.Length; i++) interior = Mathf.Max(interior, Vector3.Distance(lining[i], headMotion.MultiplyPoint3x4(_liningRest[i])));
            return new Vector2(lip, interior) * 1000f;
        }

        void SetUpCamera()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.58f, .58f, .58f);
            var camera = new GameObject("Talk review camera");
            camera.transform.SetParent(_root.transform, false);
            _camera = camera.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.stereoTargetEye = StereoTargetEyeMask.None;
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(.085f, .115f, .13f);
            _camera.cullingMask = 1 << Layer;
            _camera.nearClipPlane = .02f;
            _camera.farClipPlane = 4;
            var key = new GameObject("Talk review light");
            key.transform.SetParent(_root.transform, false);
            key.transform.rotation = Quaternion.LookRotation(new Vector3(-.4f, -.5f, -.8f));
            var light = key.AddComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << Layer;
            light.intensity = 1.2f;
        }

        void Capture(string path, bool detail)
        {
            var focus = _model.transform.TransformPoint(detail ? new Vector3(-.02f, .265f, .335f) : new Vector3(0, .273f, .15f));
            // The complete character is seen from a slightly elevated tabletop viewpoint;
            // the diagnostic close-up looks gently under the nose to inspect the actual lip seam.
            var direction = detail ? new Vector3(.18f, -.10f, 1f) : new Vector3(.16f, .27f, 1f);
            _camera.transform.position = focus + direction.normalized * 1.45f;
            _camera.transform.LookAt(focus, Vector3.up);
            _camera.orthographicSize = detail ? .131f : .39f;
            var target = RenderTexture.GetTemporary(Width, Height, 24);
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                _camera.targetTexture = target;
                _camera.aspect = Width / (float)Height;
                _camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                _camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(texture);
            }
        }
    }
}
#endif
