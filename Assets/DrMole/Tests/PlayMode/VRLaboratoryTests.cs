#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DrMole.App;
using DrMole.Application;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Real packaged room and LabMain lifecycle. These tests establish Editor behavior, not headset frame timing.
    public partial class VRLaboratoryTests
    {
        static readonly string[] IntPrefs = {
            LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey, LabSettings.NameLabelsKey,
            LabSettings.ElectronViewKey, LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.LargeTextKey,
            LabSettings.ReducedMotionKey, LabSettings.SeatedKey, LabSettings.ShortReachKey, LabSettings.MutedKey,
            LabSettings.HapticsKey, LabSettings.CelebrationsKey, LabSettings.VirtualLabKey, LabSettings.CaptionSizeKey,
            LabSettings.OcclusionKey, LabSettings.RememberSpotKey };
        static readonly string[] FloatPrefs = {
            LabSettings.VolumeKey, LabSettings.EffectsVolumeKey, LabSettings.AmbienceVolumeKey, LabSettings.WorkHeightKey };
        readonly Dictionary<string, int?> _ints = new Dictionary<string, int?>();
        readonly Dictionary<string, float?> _floats = new Dictionary<string, float?>();
        LabBootstrap _lab;
        LabEnvironment _room;
        Toolkit _kit;
        GameObject _objects;
        Texture2D _sentinelMap;
        LightmapData[] _mapsAtBoot;
        LightmapsMode _mapModeAtBoot;
        Light[] _lightsAtBoot;
        bool[] _lightsEnabledAtBoot;
        SimulatedSurface _savedSurface;
        string _folder, _savedSessionOverride, _savedDiscoveryOverride;
        float _savedVolume, _savedTextScale, _savedCaptionScale, _savedEffects, _savedAmbience;
        bool _savedReduced, _savedHaptics;

        [UnitySetUp]
        public IEnumerator BootToTitle()
        {
            _lab = null; _room = null; _kit = null; _objects = null; _sentinelMap = null;
            _mapsAtBoot = null; _lightsAtBoot = null;
            _ints.Clear(); _floats.Clear();
            foreach (string key in IntPrefs)
            { _ints[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null; PlayerPrefs.SetInt(key, 0); }
            foreach (string key in FloatPrefs)
            { _floats[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : (float?)null; PlayerPrefs.SetFloat(key, 0); }
            _savedVolume = AudioListener.volume;
            _savedTextScale = Shapes.TextScale;
            _savedCaptionScale = Shapes.CaptionScale;
            _savedReduced = LabMotion.Reduced;
            _savedHaptics = LabHaptics.Enabled;
            _savedEffects = LabAudio.Effects;
            _savedAmbience = LabAudio.Ambience;
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedSessionOverride = LabBootstrap.SessionDirectoryOverride;
            _savedDiscoveryOverride = LabBootstrap.DiscoveryDirectoryOverride;
            _folder = Path.Combine(Path.GetTempPath(), "drmole-vrlab-test-" + Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = _folder;
            // These suites cover the optional cradle and sample tools, which the shipped lab leaves out.
            LabBootstrap.CradleOverride = LabBootstrap.SampleToolsOverride = true;
            SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;
            Assert.IsNotNull(Resources.Load<GameObject>("VRLaboratoryRoom"), "Build the approved laboratory room before running its PlayMode tests.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/LabMain.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            { _lab = Object.FindFirstObjectByType<LabBootstrap>(); yield return null; }
            Assert.IsNotNull(_lab?.Context, "Real lab booted.");
            Assert.IsTrue(_lab.Title.IsOpen);
            _room = _lab.Environment;
            _kit = _lab.Context.Toolkit;
            Assert.IsNotNull(_room);
            Assert.IsFalse(_room.gameObject.activeSelf, "MR starts without the cosmetic room.");
            Assert.AreEqual(0, _room.GetComponentsInChildren<Renderer>(true).Length, "An MR-only session must not instantiate the VR furniture or characters.");
            _objects = new GameObject("VR laboratory test objects");
            _mapsAtBoot = LightmapSettings.lightmaps;
            _mapModeAtBoot = LightmapSettings.lightmapsMode;
            _lightsAtBoot = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _lightsEnabledAtBoot = _lightsAtBoot.Select(l => l.enabled).ToArray();
            AudioListener.volume = 0;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_room != null) _room.gameObject.SetActive(false);
            if (_mapsAtBoot != null) { LightmapSettings.lightmaps = _mapsAtBoot; LightmapSettings.lightmapsMode = _mapModeAtBoot; }
            if (_lightsAtBoot != null)
                for (int i = 0; i < _lightsAtBoot.Length; i++)
                    if (_lightsAtBoot[i] != null) _lightsAtBoot[i].enabled = _lightsEnabledAtBoot[i];
            if (_lab != null)
            {
                if (_lab.Context?.LabRoot != null) Object.Destroy(_lab.Context.LabRoot.gameObject);
                Object.Destroy(_lab.gameObject);
            }
            if (_room != null) Object.Destroy(_room.gameObject);
            if (_objects != null) Object.Destroy(_objects);
            if (_sentinelMap != null) Object.Destroy(_sentinelMap);
            yield return null;
            foreach (var pair in _ints)
                if (pair.Value.HasValue) PlayerPrefs.SetInt(pair.Key, pair.Value.Value); else PlayerPrefs.DeleteKey(pair.Key);
            foreach (var pair in _floats)
                if (pair.Value.HasValue) PlayerPrefs.SetFloat(pair.Key, pair.Value.Value); else PlayerPrefs.DeleteKey(pair.Key);
            LabBootstrap.SessionDirectoryOverride = _savedSessionOverride;
            LabBootstrap.CradleOverride = LabBootstrap.SampleToolsOverride = false;
            LabBootstrap.DiscoveryDirectoryOverride = _savedDiscoveryOverride;
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            AudioListener.volume = _savedVolume;
            Shapes.TextScale = _savedTextScale;
            Shapes.CaptionScale = _savedCaptionScale;
            LabMotion.Reduced = _savedReduced;
            LabHaptics.Enabled = _savedHaptics;
            LabAudio.Effects = _savedEffects;
            LabAudio.Ambience = _savedAmbience;
            if (_folder != null && Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        IEnumerator EnterVR()
        {
            _lab.Settings.VirtualLab = true;
            _lab.NewLab();
            yield return Frames(3);
            Assert.IsTrue(_room.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator PackagedRoom_HasApprovedFamiliesResearchersAndBoundedGeometry()
        {
            // Capture from the isolated LabMain session using both representative device-origin poses.
            if (UnityEditor.SessionState.GetBool("DrMole.CaptureVRLaboratory", false))
            {
                UnityEditor.SessionState.EraseBool("DrMole.CaptureVRLaboratory");
                yield return ExerciseDeviceOriginPostures(true);
            }
            else yield return EnterVR();
            Assert.AreEqual(49, _room.SourceFamilyCount, "All approved source families are packaged.");
            Assert.AreEqual(227, _room.AuthoredPlacementCount, "The floating top reuses F07 as one additional component placement.");
            Assert.AreEqual(3, _room.ResearcherCount);
            var renderers = _room.GetComponentsInChildren<Renderer>(true);
            Assert.LessOrEqual(renderers.Length, 60, "Conservative count includes inactive surroundings and particles.");
            Assert.AreEqual(0, _room.GetComponentsInChildren<Collider>(true).Length, "Cosmetic art owns no gameplay collisions.");
            Assert.AreEqual(0, _room.GetComponentsInChildren<Rigidbody>(true).Length);
            long triangles = 0;
            foreach (var filter in _room.GetComponentsInChildren<MeshFilter>(true))
            {
                Assert.IsNotNull(filter.sharedMesh, filter.name);
                for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                {
                    Assert.AreEqual(MeshTopology.Triangles, filter.sharedMesh.GetTopology(i), filter.name);
                    triangles += (long)filter.sharedMesh.GetIndexCount(i) / 3;
                }
            }
            foreach (var renderer in _room.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.IsNotNull(renderer.sharedMesh, renderer.name);
                for (int i = 0; i < renderer.sharedMesh.subMeshCount; i++)
                {
                    Assert.AreEqual(MeshTopology.Triangles, renderer.sharedMesh.GetTopology(i), renderer.name);
                    triangles += (long)renderer.sharedMesh.GetIndexCount(i) / 3;
                }
            }
            Assert.Greater(triangles, 0);
            Assert.LessOrEqual(triangles, 90000, "Counts every placed static and skinned mesh, including inactive surroundings.");
            Assert.Greater(_room.BakedMapCount, 0, "The room requires actual baked lightmaps.");
            int lightmapped = 0, probeLit = 0;
            foreach (var renderer in renderers.Where(r => r is MeshRenderer || r is SkinnedMeshRenderer))
            {
                Assert.AreEqual(1, renderer.sharedMaterials.Length, renderer.name);
                var material = renderer.sharedMaterial;
                Assert.IsNotNull(material, renderer.name);
                Assert.IsNotNull(material.shader, renderer.name);
                CollectionAssert.Contains(new[] { "DrMole/Laboratory", "DrMole/LaboratoryGlass" }, material.shader.name, renderer.name);
                var texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                if (texture != null) { Assert.LessOrEqual(texture.width, 512); Assert.LessOrEqual(texture.height, 512); }
                // Only the explicitly authored background panes/jar shells use the cheap unlit glass shader.
                if (material.shader.name == "DrMole/LaboratoryGlass") continue;
                if (renderer.lightmapIndex >= 0 && renderer.lightmapIndex < LightmapSettings.lightmaps.Length)
                {
                    Assert.IsNotNull(LightmapSettings.lightmaps[renderer.lightmapIndex].lightmapColor, renderer.name);
                    Assert.Greater(renderer.lightmapScaleOffset.x, 0, renderer.name);
                    Assert.Greater(renderer.lightmapScaleOffset.y, 0, renderer.name);
                    lightmapped++;
                }
                else
                {
                    Assert.AreEqual(LightProbeUsage.CustomProvided, renderer.lightProbeUsage, renderer.name + " needs a room probe if it has no lightmap.");
                    var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
                    Assert.IsFalse(block.isEmpty, renderer.name + " has no custom lighting coefficients.");
                    probeLit++;
                }
            }
            Assert.Greater(lightmapped, 0);
            Assert.AreEqual(14, probeLit, "The moving worktop, surround, researchers and seven moving station meshes require room probes.");
            var animations = _room.GetComponentsInChildren<Animation>(true);
            Assert.AreEqual(3, animations.Length);
            Assert.AreEqual(3, _room.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
            AssertRepertoire(animations);
            var dust = _room.GetComponentsInChildren<ParticleSystem>(true);
            Assert.IsNotEmpty(dust, "The approved atmosphere has a bounded dust system.");
            Assert.LessOrEqual(dust.Sum(p => p.main.maxParticles), LabEnvironment.DustParticleLimit);
            foreach (var particles in dust)
            {
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(renderer?.sharedMaterial);
                Assert.AreEqual("DrMole/LaboratoryDust", renderer.sharedMaterial.shader.name);
            }
        }

        [UnityTest]
        public IEnumerator RepeatedModeSwitches_RestoreOriginalLightsAndLightmapsWithoutAccumulation()
        {
            var on = MakeLight("Enabled MR directional", LightType.Directional, true);
            var off = MakeLight("Disabled MR directional", LightType.Directional, false);
            var point = MakeLight("MR point light", LightType.Point, true);
            _sentinelMap = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var original = _mapsAtBoot.Concat(new[] { new LightmapData { lightmapColor = _sentinelMap } }).ToArray();
            LightmapSettings.lightmaps = original;
            LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
            _lab.NewLab();
            for (int cycle = 0; cycle < 3; cycle++)
            {
                _lab.Settings.VirtualLab = true;
                yield return Frames(2);
                Assert.AreEqual(original.Length + _room.BakedMapCount, LightmapSettings.lightmaps.Length, "Lightmaps must not accumulate each VR entry.");
                for (int i = 0; i < original.Length; i++) Assert.AreSame(original[i].lightmapColor, LightmapSettings.lightmaps[i].lightmapColor);
                Assert.IsFalse(on.enabled);
                Assert.IsFalse(off.enabled);
                Assert.IsTrue(point.enabled, "The room only suspends external directional lights.");
                _lab.Settings.VirtualLab = false;
                yield return Frames(2);
                AssertLightmapsEqual(original, LightmapSettings.lightmaps);
                Assert.AreEqual(LightmapsMode.NonDirectional, LightmapSettings.lightmapsMode);
                Assert.IsTrue(on.enabled);
                Assert.IsFalse(off.enabled, "An originally disabled light stays disabled.");
                Assert.IsTrue(point.enabled);
            }
        }

        [UnityTest]
        public IEnumerator DeviceOrigin_ElevatedCameraOffsetPreservesFloorAndReachAtBothPostures()
        {
            yield return ExerciseDeviceOriginPostures(false);
        }

        IEnumerator ExerciseDeviceOriginPostures(bool capture)
        {
            Assert.AreEqual(TargetRuntime.None, _lab.Runtime, "This Editor fixture controls the simulated camera pose.");
            var head = Camera.main.transform;
            var offset = head.parent;
            var floor = _room.transform.parent;
            Assert.IsNotNull(floor);
            Assert.AreNotSame(offset, floor, "A camera offset carrying eye height cannot serve as the room floor.");
            Assert.IsTrue(offset.IsChildOf(floor), "The XR Origin floor owns the camera offset.");
            var transforms = new List<Transform> { floor, offset, head };
            var idleControllers = new List<Transform>();
            if (capture)
            {
                // The Starter Assets rig stores untracked controllers at Camera Offset's origin,
                // coincident with the simulated head. Supply idle poses just as we do for the head.
                foreach (bool left in new[] { true, false })
                {
                    if (HandPoses.TryGetController(left, out _)) continue;
                    var controller = offset.Find(left ? "Left Controller" : "Right Controller");
                    Assert.IsNotNull(controller, "The capture fixture needs the untracked controller root.");
                    idleControllers.Add(controller);
                    transforms.Add(controller);
                }
            }
            var oldPositions = transforms.Select(t => t.localPosition).ToArray();
            var oldRotations = transforms.Select(t => t.localRotation).ToArray();
            try
            {
                if (capture) UnityEditor.SessionState.SetString("DrMole.VRLabReviewSession", Guid.NewGuid().ToString("N"));
                foreach (var controller in idleControllers)
                {
                    float side = controller.name == "Left Controller" ? -1f : 1f;
                    controller.localPosition = new Vector3(side * .28f, -.45f, .04f);
                    controller.localRotation = Quaternion.Euler(55f, side * 45f, 0);
                }
                floor.SetPositionAndRotation(new Vector3(1.8f,.27f,-.6f), Quaternion.Euler(0,73,0));
                foreach (bool seated in new[] { false, true })
                {
                    float eyeHeight = seated ? 1.20f : 1.65f;
                    // Device-origin tracking puts height on Camera Offset; the tracked camera can have a zero local pose.
                    offset.SetPositionAndRotation(floor.TransformPoint(Vector3.up * eyeHeight), floor.rotation);
                    head.localPosition = Vector3.zero; head.localRotation = Quaternion.identity;
                    _lab.Settings.Seated = seated;
                    yield return EnterVR();
                    var bench = _kit.Bench;
                    Assert.IsTrue(bench.IsOn); Assert.AreEqual(BenchMode.Digital, bench.Mode);
                    bench.ConfirmPlacement();
                    yield return Frames(2);
                    AssertPose(_room.transform, floor.position, floor.rotation, "The floor follows the translated/yawed XR Origin once.");
                    Assert.Less(Vector3.Distance(_room.transform.InverseTransformPoint(head.position), Vector3.up * eyeHeight), .001f,
                        "Device-origin eye height is counted exactly once.");
                    Assert.Less(Vector3.Distance(head.InverseTransformPoint(bench.transform.position), new Vector3(0,-.38f,.5f)), .001f,
                        "The genuine digital workbench is within reach of the simulated head.");
                    Assert.AreEqual(eyeHeight - .38f, _room.transform.InverseTransformPoint(bench.transform.position).y, .001f);
                    Assert.IsTrue(_room.BenchSurround.gameObject.activeInHierarchy);
                    AssertPose(_room.BenchSurround, bench.transform.position, bench.transform.rotation, "The surround follows the confirmed bench.");
                    AssertFloatingTopCoversBench(bench);
                    if (capture)
                    {
                        // Review a common two-tool task with the center of the confirmed tabletop clear.
                        _kit.StowAll();
                        PlaceReviewTool(ToolId.Cradle, -.23f, .05f);
                        PlaceReviewTool(ToolId.ThermalChamber, .23f, .08f);
                        yield return Frames(3);
                        UnityEditor.SessionState.SetBool("DrMole.VRLabAppendSeatedReview", seated);
                        Assert.IsTrue(UnityEditor.EditorApplication.ExecuteMenuItem("DrMole/VR Laboratory/Capture running room"));
                    }
                }
            }
            finally
            {
                if (capture)
                {
                    UnityEditor.SessionState.EraseBool("DrMole.VRLabAppendSeatedReview");
                    UnityEditor.SessionState.EraseString("DrMole.VRLabReviewSession");
                }
                for (int i = 0; i < transforms.Count; i++)
                { transforms[i].localPosition = oldPositions[i]; transforms[i].localRotation = oldRotations[i]; }
            }
        }

        void PlaceReviewTool(ToolId id, float x, float z)
        {
            var tool = _kit.Get(id);
            var bench = _kit.Bench.transform;
            float baseOffset = tool.transform.InverseTransformPoint(tool.BasePoint).y;
            var position = bench.TransformPoint(new Vector3(x,-baseOffset,z));
            _kit.Place(id, _kit.Frame.InverseTransformPoint(position), 0);
            Assert.IsTrue(tool.transform.IsChildOf(bench), id + " should rest on the live digital workbench.");
        }

        void AssertFloatingTopCoversBench(BenchController bench)
        {
            var top = _room.FloatingWorktop;
            Assert.IsNotNull(top);
            AssertPose(top, bench.transform.position, bench.transform.rotation, "The floating top must follow the live resting plane.");
            Assert.IsTrue(top.gameObject.activeInHierarchy);
            var renderers = top.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(1, renderers.Length, "The worktop reuses one visible source mesh.");
            var renderer = renderers[0];
            Assert.IsTrue(renderer.enabled && !renderer.forceRenderingOff);
            AssertLegacyBenchVisible(bench, false);

            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var toBench = bench.transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            var vertices = mesh.vertices.Select(v => toBench.MultiplyPoint3x4(v)).ToArray();
            Assert.AreEqual(0f, vertices.Max(v => v.y), .001f, "The visible top must meet the gameplay snap height.");
            var upper = vertices.Where(v => Mathf.Abs(v.y) <= .001f).ToArray();
            Assert.GreaterOrEqual(upper.Length, 4);
            Assert.AreEqual(-.45f, upper.Min(v => v.x), .001f, "Left edge of the supported surface");
            Assert.AreEqual(.45f, upper.Max(v => v.x), .001f, "Right edge of the supported surface");
            Assert.AreEqual(-.25f, upper.Min(v => v.z), .001f, "Near edge of the supported surface");
            Assert.AreEqual(.25f, upper.Max(v => v.z), .001f, "Far edge of the supported surface");
            float area = 0f;
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
                if (Mathf.Abs(a.y) <= .001f && Mathf.Abs(b.y) <= .001f && Mathf.Abs(c.y) <= .001f)
                    area += Mathf.Abs(Vector3.Cross(b - a, c - a).y) * .5f;
            }
            Assert.AreEqual(.90f * .50f, area, .002f, "The top face covers the playable footprint up to its small corner bevels.");
        }

        static void AssertLegacyBenchVisible(BenchController bench, bool expected)
        {
            foreach (string name in new[] { "Chemistry Art - Workbench", "Legs" })
            {
                var part = bench.transform.Find(name);
                Assert.IsNotNull(part, name);
                var renderers = part.GetComponentsInChildren<MeshRenderer>(true);
                Assert.IsNotEmpty(renderers, name);
                foreach (var renderer in renderers)
                    Assert.AreEqual(expected, renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy, name);
            }
        }

        [UnityTest]
        public IEnumerator Alignment_RespectsRotatedTrackingFloorAndDoesNotMoveTheWorkspace()
        {
            yield return EnterVR();
            var tracking = new GameObject("Translated and yawed tracking floor").transform;
            tracking.SetParent(_objects.transform, false);
            tracking.SetPositionAndRotation(new Vector3(1.8f, .27f, -.6f), Quaternion.Euler(0, 73, 0));
            _room.transform.SetParent(tracking, true);
            var frame = _kit.Frame;
            var position = frame.position; var rotation = frame.rotation;
            _room.AlignToWorkspace(frame);
            AssertPose(frame, position, rotation, "Alignment must not reposition the gameplay frame.");
            Assert.AreEqual(0, _room.transform.localPosition.y, .0001f, "Floor uses the tracking parent's floor level.");
            Assert.Greater(Vector3.Dot(_room.transform.up, Vector3.up), .9999f);
            var floorPosition = _room.transform.position; var roomRotation = _room.transform.rotation;
            _lab.Settings.WorkHeight = LabSettings.WorkHeightLimit;
            yield return Frames(2);
            Assert.AreEqual(position.y + LabSettings.WorkHeightLimit, frame.position.y, .001f, "Work height moves gameplay.");
            AssertPose(_room.transform, floorPosition, roomRotation, "Work height must not lift or turn the room.");
            position = frame.position; rotation = frame.rotation;
            _room.AlignToWorkspace(frame);
            AssertPose(_room.transform, floorPosition, roomRotation, "Explicit realignment after a height change keeps the floor stable.");
            AssertPose(frame, position, rotation, "Explicit realignment leaves gameplay untouched.");
        }

        [UnityTest]
        public IEnumerator ReducedMotionFocusAndPause_ClearDustAndHoldTheAuthoredRestPose()
        {
            yield return EnterVR();
            _room.SendMessage("OnApplicationFocus", true);
            _room.SendMessage("OnApplicationPause", false);
            _room.SetAmbientPaused(false);
            Assert.IsFalse(_room.AmbientMotionStopped);
            EmitDust();
            _lab.Settings.ReducedMotion = true;
            yield return AssertRestAndClearedDust();
            _room.SetAmbientPaused(true);
            _lab.Settings.ReducedMotion = false;
            yield return AssertRestAndClearedDust();
            _room.SetAmbientPaused(false);
            yield return null;
            Assert.IsFalse(_room.AmbientMotionStopped);
            EmitDust();
            _room.SendMessage("OnApplicationFocus", false);
            yield return AssertRestAndClearedDust();
            _room.SendMessage("OnApplicationPause", true);
            _room.SendMessage("OnApplicationFocus", true);
            yield return AssertRestAndClearedDust();
            _room.SendMessage("OnApplicationPause", false);
            yield return null;
            Assert.IsFalse(_room.AmbientMotionStopped, "Motion resumes only when every pause reason is cleared.");
        }

        [UnityTest]
        public IEnumerator BenchSurround_FollowsOnlyTheVisibleDigitalBenchInsideTheRoom()
        {
            yield return EnterVR();
            var bench = _kit.Bench;
            var surround = _room.BenchSurround;
            Assert.IsNotNull(surround);
            var position = _room.transform.TransformPoint(new Vector3(.3f, .9f, .6f));
            var rotation = _room.transform.rotation * Quaternion.Euler(0, 25, 0);
            bench.RestoreDigital(position, rotation);
            yield return Frames(2);
            Assert.IsTrue(surround.gameObject.activeSelf);
            AssertPose(surround, position, rotation, "The cosmetic surround follows the existing bench.");
            AssertFloatingTopCoversBench(bench);
            bench.EnterScanning();
            yield return Frames(2);
            Assert.IsFalse(surround.gameObject.activeSelf, "Scanning is not a placed digital bench.");
            Assert.IsFalse(_room.FloatingWorktop.gameObject.activeInHierarchy);
            bench.PreviewOnSurface(position);
            bench.CommitTable(new SurfacePlane("test tabletop", position.x, position.y, position.z, 1, 0, .5f, .3f, true, SurfaceKind.Other));
            yield return Frames(2);
            Assert.IsFalse(surround.gameObject.activeSelf, "A real tabletop never receives the VR surround.");
            Assert.IsFalse(_room.FloatingWorktop.gameObject.activeInHierarchy);
            AssertLegacyBenchVisible(bench, false);
            bench.RestoreDigital(_room.transform.TransformPoint(new Vector3(2.5f, .9f, .6f)), rotation);
            yield return Frames(2);
            Assert.IsFalse(surround.gameObject.activeSelf, "A bench outside the room does not drag furniture through its walls.");
            AssertFloatingTopCoversBench(bench);
            bench.RestoreDigital(_room.transform.TransformPoint(new Vector3(.3f, .2f, .6f)), rotation);
            yield return Frames(2);
            Assert.IsFalse(surround.gameObject.activeSelf, "An out-of-range bench height hides the surround.");
            AssertFloatingTopCoversBench(bench);
            bench.RestoreDigital(position, rotation);
            yield return Frames(2);
            Assert.IsTrue(surround.gameObject.activeSelf);
            _lab.SetWorkbench(false);
            yield return Frames(2);
            Assert.IsFalse(surround.gameObject.activeSelf);
            Assert.IsFalse(_room.FloatingWorktop.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator NewLabInVR_EnablesBenchWithoutChangingMRPreference_AndRestoresOffOnReturn()
        {
            Assert.IsFalse(_kit.Bench.IsOn);
            Assert.IsFalse(_lab.Settings.Workbench);
            _lab.Settings.VirtualLab = true;
            _lab.NewLab();
            yield return Frames(3);
            Assert.IsTrue(_kit.Bench.IsOn);
            Assert.AreEqual(BenchMode.Digital, _kit.Bench.Mode);
            Assert.IsFalse(_lab.Settings.Workbench, "The VR default is temporary, not a changed MR preference.");
            Assert.AreEqual(0, PlayerPrefs.GetInt(LabSettings.WorkbenchKey));
            _lab.Settings.VirtualLab = false;
            yield return Frames(2);
            Assert.IsFalse(_kit.Bench.IsOn, "Returning to MR restores the previous off state.");
            Assert.AreEqual(0, PlayerPrefs.GetInt(LabSettings.WorkbenchKey));
        }

        [UnityTest]
        public IEnumerator ExplicitBenchCommands_OverrideTheTemporaryVRDefault()
        {
            yield return EnterVR();
            _lab.SetWorkbench(false);
            _lab.Settings.ReducedMotion = true;
            yield return Frames(2);
            Assert.IsFalse(_kit.Bench.IsOn, "An unrelated settings change must not undo an explicit Workbench off command.");
            _lab.SetWorkbench(true);
            yield return Frames(2);
            Assert.IsTrue(_kit.Bench.IsOn);
            Assert.IsTrue(_lab.Settings.Workbench);
            Assert.AreEqual(1, PlayerPrefs.GetInt(LabSettings.WorkbenchKey));
            _lab.Settings.VirtualLab = false;
            yield return Frames(2);
            Assert.IsTrue(_kit.Bench.IsOn, "An explicitly enabled bench survives the return to MR.");
            Assert.IsTrue(_lab.Settings.Workbench);
            Assert.AreEqual(BenchMode.Digital, _kit.Bench.Mode, "Denied table detection restores the MR digital bench.");
            _kit.Bench.RestoreDigital(_room.transform.TransformPoint(new Vector3(0,.9f,.5f)), _room.transform.rotation);
            yield return Frames(2);
            AssertLegacyBenchVisible(_kit.Bench, true);
            Assert.IsFalse(_room.FloatingWorktop.gameObject.activeInHierarchy);
            var table = _kit.Bench.transform.position;
            _kit.Bench.PreviewOnSurface(table);
            _kit.Bench.CommitTable(new SurfacePlane("MR table", table.x, table.y, table.z, 1, 0, .5f, .3f, true, SurfaceKind.Other));
            yield return Frames(2);
            AssertLegacyBenchVisible(_kit.Bench, false);
            Assert.IsFalse(_room.FloatingWorktop.gameObject.activeInHierarchy);
            Assert.IsFalse(_room.BenchSurround.gameObject.activeInHierarchy);
        }

        IEnumerator AssertRestAndClearedDust()
        {
            yield return Frames(2);
            Assert.IsTrue(_room.AmbientMotionStopped);
            foreach (var particles in _room.GetComponentsInChildren<ParticleSystem>(true))
            { Assert.AreEqual(0, particles.particleCount); Assert.IsTrue(particles.isStopped); }
            var animations = _room.GetComponentsInChildren<Animation>(true);
            Assert.AreEqual(3, animations.Length);
            foreach (var animation in animations)
            {
                Assert.IsTrue(animation["WorkingRest"].enabled);
                Assert.AreEqual(0, animation["WorkingRest"].time, .0001f);
                Assert.AreEqual(0, animation["WorkingRest"].speed, .0001f);
                foreach (AnimationState state in animation)
                    if (state.name != "WorkingRest") Assert.IsFalse(state.enabled, state.name + " still contributes during a motion pause.");
            }
            var bones = _room.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Distinct().ToArray();
            var positions = bones.Select(b => b.localPosition).ToArray();
            var rotations = bones.Select(b => b.localRotation).ToArray();
            yield return Frames(3);
            for (int i = 0; i < bones.Length; i++)
            {
                Assert.Less(Vector3.Distance(positions[i], bones[i].localPosition), .00001f, bones[i].name + " moved while paused.");
                Assert.Less(Quaternion.Angle(rotations[i], bones[i].localRotation), .001f, bones[i].name + " turned while paused.");
            }
        }

        void EmitDust()
        {
            var dust = _room.GetComponentsInChildren<ParticleSystem>(true);
            Assert.IsNotEmpty(dust);
            foreach (var particles in dust) particles.Emit(2);
            Assert.Greater(dust.Sum(p => p.particleCount), 0, "Seeded particles ensure the pause actually clears live dust.");
        }
        Light MakeLight(string name, LightType type, bool enabled)
        {
            var go = new GameObject(name); go.transform.SetParent(_objects.transform, false);
            var light = go.AddComponent<Light>(); light.type = type; light.enabled = enabled; return light;
        }
        static void AssertLightmapsEqual(LightmapData[] expected, LightmapData[] actual)
        {
            Assert.AreEqual(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreSame(expected[i].lightmapColor, actual[i].lightmapColor);
                Assert.AreSame(expected[i].lightmapDir, actual[i].lightmapDir);
                Assert.AreSame(expected[i].shadowMask, actual[i].shadowMask);
            }
        }
        static void AssertPose(Transform transform, Vector3 position, Quaternion rotation, string message)
        {
            Assert.Less(Vector3.Distance(transform.position, position), .0001f, message);
            Assert.Less(Quaternion.Angle(transform.rotation, rotation), .01f, message);
        }
        static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }
    }
}
#endif
