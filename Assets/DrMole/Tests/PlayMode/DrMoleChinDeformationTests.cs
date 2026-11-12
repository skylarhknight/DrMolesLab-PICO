#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Imported production mesh, rig, controller and clips; all distances use the unscaled metric prefab.
    public sealed class DrMoleChinDeformationTests
    {
        [Serializable] sealed class Pose
        {
            public string name, region;
            public float headAngleDeg, meanTravelMm, meanRigidTravelMm, meanSlipMm, p95SlipMm, maxSlipMm;
        }
        [Serializable] sealed class Report
        {
            public string unityVersion, fbxSha256, units = "unscaled prefab millimetres";
            public int neutralSkinVertices, chinVertices, jawVertices;
            public float acceptableP95Mm, acceptableMaxMm;
            public Pose[] poses;
        }

        GameObject _root, _model;
        Transform _head, _viewer;
        SkinnedMeshRenderer _skin;
        Camera _camera;
        Mesh _baked;
        Vector3[] _neutral;
        int[] _chin, _jaw, _paleMuzzle;
        Matrix4x4 _neutralHeadInverse;
        Quaternion _neutralHeadRotation;
        string _folder;
        readonly List<Pose> _poses = new List<Pose>();
        readonly List<string> _landmarks = new List<string>();
        const int ReviewLayer = 29;
        const float P95LimitMm = .5f, MaxLimitMm = .5f;

        // Landmarks selected spatially from the neutral rendered mesh, never from its weights.
        // Unity axes: +Y up and +Z forward. Nose tip, arms, paws and torso are excluded.
        // Source topology probe: 57 welded lower-chin vertices and 44 lower cheek/jaw vertices,
        // all on the protruding muzzle; FBX can split vertices at UV seams. Source (x,y,z) -> (-x,z,-y).
        static bool InChin(Vector3 p) => p.x >= -.083f && p.x <= .055f && p.y >= .199f && p.y <= .249f
            && p.z >= .265f && p.z <= .440f;
        static bool InJaw(Vector3 p) => p.x >= -.150f && p.x <= .140f && p.y >= .210f && p.y <= .280f
            && p.z >= .240f && p.z <= .320f;

        [UnityTest]
        public IEnumerator ImportedChinFollowsTrackedAndAuthoredHeadTurns()
        {
            string stage = Environment.GetEnvironmentVariable("DRMOLE_CHIN_STAGE");
            if (stage != "before" && stage != "after") stage = "current";
            _folder = Path.GetFullPath(Path.Combine("artifacts/chin-repair", stage));
            Directory.CreateDirectory(_folder);
            var assets = DrMoleCharacterAssets.Load();
            var savedReduced = LabMotion.Reduced;
            var savedScale = Time.timeScale;
            var savedAmbientMode = RenderSettings.ambientMode;
            var savedAmbientLight = RenderSettings.ambientLight;
            _root = new GameObject("Chin deformation review");
            // Keep the review isolated even when another scene is open in the full PlayMode suite.
            _root.transform.position = new Vector3(8f, 4f, 10f);
            _baked = new Mesh();
            try
            {
                LabMotion.Reduced = false;
                Time.timeScale = 0;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.58f, .58f, .58f);
                _model = assets.Create(_root.transform);
                _head = assets.FindHead(_model);
                _skin = _model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Mole_Skin");
                foreach (Transform t in _model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ReviewLayer;
                _viewer = new GameObject("Tracked viewer").transform;
                _viewer.SetParent(_root.transform, false);
                var cameraObject = new GameObject("Fixed review camera");
                cameraObject.transform.SetParent(_root.transform, false);
                _camera = cameraObject.AddComponent<Camera>();
                _camera.enabled = false;
                _camera.stereoTargetEye = StereoTargetEyeMask.None;
                _camera.orthographic = true;
                _camera.orthographicSize = .283f;
                _camera.nearClipPlane = .02f;
                _camera.farClipPlane = 4f;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(.08f, .105f, .128f);
                _camera.cullingMask = 1 << ReviewLayer;
                var lightObject = new GameObject("Chin review key");
                lightObject.transform.SetParent(_root.transform, false);
                lightObject.transform.rotation = Quaternion.LookRotation(new Vector3(-.4f, -.6f, -.8f));
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.15f;
                light.cullingMask = 1 << ReviewLayer;
                var animation = _model.GetComponent<Animation>();
                var character = _model.AddComponent<DrMoleCharacter>();
                _viewer.position = _head.position + Vector3.forward;
                character.Configure(null, animation, _head, _viewer);
                character.SetAttention(true);
                yield return null;
                yield return null;
                _neutral = WorldVertices();
                _neutralHeadInverse = _head.worldToLocalMatrix;
                _neutralHeadRotation = _head.rotation;
                _chin = Enumerable.Range(0, _neutral.Length).Where(i => InChin(_model.transform.InverseTransformPoint(_neutral[i]))).ToArray();
                _jaw = Enumerable.Range(0, _neutral.Length).Where(i => InJaw(_model.transform.InverseTransformPoint(_neutral[i]))).ToArray();
                // Independent UV-confirmed pale facial landmarks, chosen on the untouched source,
                // above the jaw box where the chin shading meets the lower side of the muzzle.
                _paleMuzzle = new[] { NearestRestVertex(new Vector3(-.116f, .289f, .318f)),
                    NearestRestVertex(new Vector3(-.107f, .280f, .345f)) };
                Assert.GreaterOrEqual(_chin.Length, 25, "The neutral mesh must include the lower chin.");
                Assert.GreaterOrEqual(_jaw.Length, 25, "The neutral mesh must include the lower lateral cheeks/jaw.");
                _landmarks.Add("pose,region,vertex,rest_x_m,rest_y_m,rest_z_m,head_prediction_residual_mm");
                Capture("00-neutral");

                foreach (int direction in new[] { -1, 1 })
                {
                    _viewer.position = _head.position + new Vector3(direction * .85f, direction * .35f, 1f);
                    character.Advance(4f); // Full 4s idle loop: identical authored pose, settled real head tracking.
                    yield return null;
                    yield return null; // let Unity refresh native skinning before Camera.Render
                    Measure(direction < 0 ? "01-tracked-left" : "02-tracked-right");
                }
                character.enabled = false;
                var look = assets.GetClip("Idle_LookAround");
                foreach (int frame in new[] { 43, 96 })
                {
                    look.SampleAnimation(_model, (frame - 1) / 24f);
                    yield return null;
                    yield return null;
                    Measure(frame == 43 ? "03-lookaround-frame043" : "04-lookaround-frame096");
                }
                const string modelPath = "Assets/DrMole/Art/DrMoleCharacter/Models/DrMoleCharacter.fbx";
                string hash;
                using (var stream = File.OpenRead(modelPath))
                using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                var report = new Report { unityVersion = UnityEngine.Application.unityVersion, fbxSha256 = hash,
                    neutralSkinVertices = _neutral.Length, chinVertices = _chin.Length, jawVertices = _jaw.Length,
                    acceptableP95Mm = P95LimitMm, acceptableMaxMm = MaxLimitMm, poses = _poses.ToArray() };
                File.WriteAllText(Path.Combine(_folder, "deformation.json"), JsonUtility.ToJson(report, true));
                File.WriteAllLines(Path.Combine(_folder, "landmarks.csv"), _landmarks);
                foreach (var pose in _poses)
                {
                    Assert.Greater(pose.headAngleDeg, 15f, pose.name + " must actually turn the Head.");
                    Assert.Greater(pose.meanRigidTravelMm, 20f, pose.name + " must meaningfully exercise the chin.");
                    Assert.LessOrEqual(pose.p95SlipMm, P95LimitMm, pose.name + ": lower chin lags the head (P95 mm).");
                    Assert.LessOrEqual(pose.maxSlipMm, MaxLimitMm, pose.name + ": a lower-chin vertex lags the head (max mm).");
                }
            }
            finally
            {
                Time.timeScale = savedScale;
                LabMotion.Reduced = savedReduced;
                RenderSettings.ambientMode = savedAmbientMode;
                RenderSettings.ambientLight = savedAmbientLight;
                Object.Destroy(_baked);
                Object.Destroy(_root);
            }
        }

        Vector3[] WorldVertices()
        {
            _skin.BakeMesh(_baked, false);
            var vertices = _baked.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = _skin.transform.TransformPoint(vertices[i]);
            return vertices;
        }

        int NearestRestVertex(Vector3 point)
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < _neutral.Length; i++)
            {
                float distance = Vector3.Distance(_model.transform.InverseTransformPoint(_neutral[i]), point);
                if (distance < bestDistance) { best = i; bestDistance = distance; }
            }
            Assert.Less(bestDistance, .003f, "UV-confirmed neutral landmark not found: " + point);
            return best;
        }

        void Measure(string name)
        {
            var vertices = WorldVertices();
            Assert.AreEqual(_neutral.Length, vertices.Length);
            MeasureRegion(name, "chin", _chin, vertices);
            MeasureRegion(name, "lower-cheeks-jaw", _jaw, vertices);
            MeasureRegion(name, "pale-muzzle-landmarks", _paleMuzzle, vertices);
            Capture(name);
        }

        void MeasureRegion(string name, string region, int[] indices, Vector3[] vertices)
        {
            var rigid = _head.localToWorldMatrix * _neutralHeadInverse;
            float travel = 0, rigidTravel = 0;
            var errors = new float[indices.Length];
            for (int n = 0; n < indices.Length; n++)
            {
                int i = indices[n];
                var predicted = rigid.MultiplyPoint3x4(_neutral[i]);
                var rest = _model.transform.InverseTransformPoint(_neutral[i]);
                travel += Vector3.Distance(_neutral[i], vertices[i]) * 1000;
                rigidTravel += Vector3.Distance(_neutral[i], predicted) * 1000;
                errors[n] = Vector3.Distance(vertices[i], predicted) * 1000;
                _landmarks.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F6},{4:F6},{5:F6},{6:F4}",
                    name, region, i, rest.x, rest.y, rest.z, errors[n]));
            }
            Array.Sort(errors);
            _poses.Add(new Pose { name = name, region = region, headAngleDeg = Quaternion.Angle(_neutralHeadRotation, _head.rotation),
                meanTravelMm = travel / errors.Length, meanRigidTravelMm = rigidTravel / errors.Length,
                meanSlipMm = errors.Average(), p95SlipMm = errors[Mathf.CeilToInt(errors.Length * .95f) - 1], maxSlipMm = errors.Last() });
        }

        void Capture(string pose)
        {
            var views = new[] { new Vector3(0, .04f, 1), new Vector3(-.82f, -.26f, 1), new Vector3(.82f, -.26f, 1) };
            var names = new[] { "front", "low-left", "low-right" };
            var focus = _model.transform.TransformPoint(new Vector3(0, .32f, .18f));
            const int size = 768;
            var target = RenderTexture.GetTemporary(size, size, 24);
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                _camera.targetTexture = target;
                _camera.aspect = 1;
                for (int i = 0; i < views.Length; i++)
                {
                    _camera.transform.position = focus + views[i].normalized * 1.45f;
                    _camera.transform.LookAt(focus, Vector3.up);
                    _camera.Render();
                    RenderTexture.active = target;
                    texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    texture.Apply();
                    File.WriteAllBytes(Path.Combine(_folder, pose + "-" + names[i] + ".png"), texture.EncodeToPNG());
                }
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
