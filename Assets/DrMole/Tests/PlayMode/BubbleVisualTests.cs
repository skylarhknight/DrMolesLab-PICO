#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Real imported art, sampled deterministically. These checks do not establish headset stereo,
    // comfort, interaction targeting, or successful deletion of a live lab object.
    public class BubbleVisualTests
    {
        const string RootPath = "Assets/DrMole/Art/BubbleMenu";
        static readonly string[] Icons =
        {
            "Home", "Toolkit", "ConfirmBench", "Experiments", "Hint", "EndExperiment", "Workbench",
            "Electrons", "Undo", "Redo", "Reset", "Undock", "Compare", "SaveDiscovery", "SkipTour",
            "WaterTour", "Hints", "MoveBench", "SwapHands", "Trash"
        };

        GameObject _root;
        bool _previousReduced;

        [SetUp]
        public void SetUp()
        {
            _previousReduced = LabMotion.Reduced;
            LabMotion.Reduced = false;
            _root = new GameObject("Bubble visual test objects");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            LabMotion.Reduced = _previousReduced;
        }

        static GameObject Asset(string icon)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RootPath + "/Prefabs/Bubble_" + icon + ".prefab");
            Assert.IsNotNull(prefab, "Generate the authored Bubble Menu prefabs before running this suite: " + icon);
            return prefab;
        }

        BubbleVisual Create(string icon)
        {
            var instance = Object.Instantiate(Asset(icon), _root.transform);
            var visual = instance.GetComponent<BubbleVisual>();
            Assert.IsNotNull(visual, icon + " prefab needs its presentation component.");
            // Tests sample within one frame; no wall-clock waits or concurrent Update ticks are needed.
            foreach (var source in instance.GetComponentsInChildren<AudioSource>(true)) source.mute = true;
            visual.PreviewIdle();
            return visual;
        }

        static Transform Part(BubbleVisual visual, string name)
        {
            var part = visual.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == name);
            Assert.IsNotNull(part, "Missing authored part: " + name);
            return part;
        }

        static MaterialPropertyBlock Film(BubbleVisual visual)
        {
            var block = new MaterialPropertyBlock();
            Part(visual, "Shell").GetComponent<Renderer>().GetPropertyBlock(block);
            return block;
        }

        static void SameVector(Vector3 expected, Vector3 actual, string detail)
            => Assert.That(Vector3.Distance(expected, actual), Is.LessThan(0.0001f), detail);

        [TestCaseSource(nameof(Icons))]
        public void AuthoredPrefab_HasMeshesMaterialsClipsAndSoundReferences(string icon)
        {
            var prefab = Asset(icon);
            Assert.IsNotNull(prefab.GetComponent<BubbleVisual>());
            Assert.IsTrue(prefab.GetComponentsInChildren<Component>(true).All(c => c != null),
                icon + " must not contain missing scripts.");
            var meshes = prefab.GetComponentsInChildren<MeshFilter>(true);
            Assert.IsNotEmpty(meshes, icon + " needs actual geometry.");
            foreach (var filter in meshes)
            {
                Assert.IsNotNull(filter.sharedMesh, icon + "/" + filter.name + " mesh");
                Assert.Greater(filter.sharedMesh.vertexCount, 0, icon + "/" + filter.name + " geometry");
            }
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                Assert.IsNotEmpty(renderer.sharedMaterials, icon + "/" + renderer.name + " materials");
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.IsNotNull(material, icon + "/" + renderer.name + " material");
                    Assert.IsNotNull(material.shader, material.name + " shader");
                    Assert.IsTrue(material.shader.isSupported, material.name + " shader support in the test editor");
                }
            }
            var animation = prefab.GetComponentInChildren<Animation>(true);
            Assert.IsNotNull(animation, icon + " needs imported model animations.");
            var clipNames = icon == "Trash"
                ? new[] { "Idle", "Hover", "Activate", "Ready", "Cancel", "Dispose" }
                : new[] { "Idle", "Hover", "Activate" };
            foreach (var name in clipNames)
            {
                var clip = animation.GetClip(name);
                Assert.IsNotNull(clip, icon + "/" + name + " clip reference");
                Assert.IsTrue(clip.legacy, icon + "/" + name + " must be usable by the Animation component.");
                Assert.Greater(clip.length, 0f, icon + "/" + name + " duration");
                Assert.IsNotEmpty(AnimationUtility.GetCurveBindings(clip), icon + "/" + name + " needs authored motion.");
            }
            var dependencies = AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(prefab));
            CollectionAssert.Contains(dependencies, RootPath + "/Audio/BubblePop.wav");
            if (icon == "Trash") CollectionAssert.Contains(dependencies, RootPath + "/Audio/TrashSwoosh.wav");
            Assert.IsFalse(prefab.GetComponent<AudioSource>().ignoreListenerVolume, "Respect the lab's sound volume.");
        }

        [Test]
        public void HomeHover_GrowsShellAndIcon_OpensDoor_AndLeavingRestoresAppearance()
        {
            var visual = Create("Home");
            var shell = Part(visual, "Shell");
            var icon = Part(visual, "IconWrapper");
            var door = Part(visual, "DoorHinge");
            var shellScale = shell.localScale;
            var iconScale = icon.localScale;
            var closedDoor = door.localRotation;
            var idleFilm = Film(visual);

            visual.SetHovered(true);
            visual.Advance(0.8f);
            Assert.Greater(shell.localScale.x, shellScale.x * 1.05f, "Bubble grows on hover.");
            Assert.Greater(icon.localScale.x, iconScale.x * 1.05f, "The model grows with its bubble.");
            Assert.Greater(Quaternion.Angle(closedDoor, door.localRotation), 45f, "House door must actually open.");
            var hovered = Film(visual);
            var tint = hovered.GetColor("_Tint");
            Assert.Greater(tint.g, tint.r * 2f, "Hover film is visibly teal.");
            Assert.Greater(hovered.GetFloat("_Glow"), idleFilm.GetFloat("_Glow"), "Hover has a glow cue.");
            visual.Advance(1.3f);
            Assert.Greater(visual.HoverSeconds, 2f, "The host can reveal its tooltip after two seconds.");

            visual.SetHovered(false);
            visual.Advance(1f);
            Assert.AreEqual(BubbleVisual.VisualState.Idle, visual.State);
            Assert.AreEqual(0f, visual.HoverSeconds);
            SameVector(shellScale, shell.localScale, "Leaving returns the shell to resting scale.");
            SameVector(iconScale, icon.localScale, "Leaving returns the icon to resting scale.");
            Assert.Less(Quaternion.Angle(closedDoor, door.localRotation), 0.1f, "The door reseats.");
            Assert.Less(Vector4.Distance(idleFilm.GetColor("_Tint"), Film(visual).GetColor("_Tint")), 0.0001f);
        }

        [Test]
        public void TrashApproachAndRetreat_OpensRedThenCloses_WithoutConsumingTheDummy()
        {
            var visual = Create("Trash");
            var lid = Part(visual, "LidHinge");
            var closed = lid.localRotation;
            var shell = Part(visual, "Shell");
            var scale = shell.localScale;
            var item = Part(visual, "PreviewItem");
            var itemPosition = item.localPosition;
            var itemScale = item.localScale;

            visual.SetTrashReady(true);
            visual.Advance(0.5f);
            Assert.Greater(Quaternion.Angle(closed, lid.localRotation), 60f);
            Assert.Greater(shell.localScale.x, scale.x * 1.08f);
            var readyTint = Film(visual).GetColor("_Tint");
            Assert.Greater(readyTint.r, readyTint.g * 2f, "Armed trash is red as well as open.");
            Assert.IsFalse(item.gameObject.activeSelf, "Approach alone must never start the intake.");

            visual.SetTrashReady(false);
            visual.Advance(1f);
            Assert.AreEqual(BubbleVisual.VisualState.Idle, visual.State);
            Assert.IsFalse(visual.IsPopped);
            Assert.Less(Quaternion.Angle(closed, lid.localRotation), 0.1f);
            SameVector(scale, shell.localScale, "Retreat restores the bubble size.");
            SameVector(itemPosition, item.localPosition, "Retreat must not move the item.");
            SameVector(itemScale, item.localScale, "Retreat must not shrink the item.");
            Assert.IsFalse(item.gameObject.activeSelf);
        }

        [Test]
        public void TrashDisposal_ShrinksDummyIntoCan_ClosesLid_ThenPops()
        {
            var visual = Create("Trash");
            var lid = Part(visual, "LidHinge");
            var closed = lid.localRotation;
            var item = Part(visual, "PreviewItem");
            var startScale = item.localScale;
            var target = Part(visual, "IntakeAnchor");
            var distance = Vector3.Distance(item.position, target.position);
            visual.SetTrashReady(true);
            visual.Advance(0.5f);
            var opened = Quaternion.Angle(closed, lid.localRotation);

            visual.PlayDisposal();
            visual.Advance(0.225f);
            Assert.IsTrue(item.gameObject.activeSelf);
            Assert.Less(item.localScale.magnitude, startScale.magnitude * 0.8f);
            Assert.Less(Vector3.Distance(item.position, target.position), distance * 0.8f);
            Assert.Greater(Quaternion.Angle(closed, lid.localRotation), opened * 0.9f,
                "The can stays open while the item enters.");
            Assert.IsFalse(visual.IsPopped);
            visual.Advance(0.30f);
            Assert.IsFalse(item.gameObject.activeSelf, "The dummy is hidden after entering the can.");
            Assert.AreEqual(BubbleVisual.VisualState.Dispose, visual.State, "Intake does not pop the bubble early.");
            Assert.Less(Quaternion.Angle(closed, lid.localRotation), opened * 0.9f, "Lid begins closing after intake.");
            visual.Advance(0.20f);
            Assert.Less(Quaternion.Angle(closed, lid.localRotation), opened * 0.25f);
            Assert.AreEqual(BubbleVisual.VisualState.Dispose, visual.State);
            visual.Advance(0.03f);
            Assert.AreEqual(BubbleVisual.VisualState.Pop, visual.State);
            Assert.IsFalse(visual.IsPopped, "Pop remains visible until its brief finish.");
            visual.Advance(0.31f);
            AssertHidden(visual);
            Assert.IsNotNull(item, "This asset demonstration hides its dummy; it does not delete a lab object.");
        }

        [Test]
        public void RuntimeCatalog_ContainsAllIcons_AndDisposalAnimatesOnlyTheSuppliedSnapshot()
        {
            var catalog = Resources.Load<BubbleAssets>("BubbleAssets");
            Assert.IsNotNull(catalog, "Both players must include the serialized runtime art catalog.");
            Assert.AreEqual(20, catalog.Count);
            foreach (string icon in Icons)
            {
                var instance = BubbleAssets.Create(icon, _root.transform);
                Assert.IsNotNull(instance);
                Assert.That(instance.transform.localScale.x, Is.EqualTo(.065f).Within(.0001f));
                Object.DestroyImmediate(instance.gameObject);
            }
            var trash = BubbleAssets.Create("Trash", _root.transform);
            var original = new GameObject("Unchanged live item").transform;
            original.SetParent(_root.transform, false);
            original.position = new Vector3(.2f, .1f, 0f);
            var copy = new GameObject("Cosmetic snapshot").transform;
            copy.SetParent(_root.transform, false);
            copy.position = original.position;
            var initial = original.position;
            trash.SetTrashReady(true);
            trash.PlayDisposal(copy);
            trash.Advance(.225f);
            Assert.Less(copy.localScale.magnitude, 1f);
            Assert.Less(Vector3.Distance(copy.position, trash.transform.position), initial.magnitude);
            SameVector(initial, original.position, "Visual effects never move the actual lab object.");
            SameVector(Vector3.one, original.localScale, "Visual effects never shrink the actual lab object.");
            Assert.IsFalse(Part(trash, "PreviewItem").gameObject.activeSelf, "Runtime never shows the gallery dummy.");
            trash.Advance(1f);
            Assert.IsTrue(trash.IsPopped);
            Assert.IsFalse(copy.gameObject.activeSelf);
            trash.PreviewIdle();
            Assert.IsFalse(copy.gameObject.activeSelf, "Reuse cannot resurrect a consumed snapshot.");
        }

        [Test]
        public void PreviewResetAndReenable_ClearCompletedPopAndHoverTimers()
        {
            var visual = Create("Trash");
            var item = Part(visual, "PreviewItem");
            var position = item.localPosition;
            var scale = item.localScale;
            visual.PlayDisposal();
            visual.Advance(2f);
            AssertHidden(visual);
            visual.PreviewIdle();
            AssertReset(visual, position, scale);
            visual.SetHovered(true);
            visual.Advance(2.1f);
            Assert.Greater(visual.HoverSeconds, 2f);
            visual.Pop();
            visual.Advance(1f);
            visual.gameObject.SetActive(false);
            visual.gameObject.SetActive(true);
            AssertReset(visual, position, scale);
        }

        [Test]
        public void ReducedMotion_HoldsIdleAndHoveredModelPosesWithoutPulse()
        {
            var visual = Create("Home");
            visual.ReducedMotionOverride = true;
            visual.PreviewIdle();
            visual.Advance(0.1f);
            AssertStableAcrossTime(visual);
            visual.SetHovered(true);
            visual.Advance(0.1f);
            AssertStableAcrossTime(visual);
            Assert.Greater(Part(visual, "Shell").localScale.x, 1.05f, "Reduced motion retains the static hover cue.");
        }

        [Test]
        public void ReducedMotion_DisposalFinishesWithoutDropletMotionAndCanBeReused()
        {
            var visual = Create("Trash");
            visual.ReducedMotionOverride = true;
            visual.PlayDisposal();
            visual.Advance(0.06f);
            Assert.IsFalse(Part(visual, "PreviewItem").gameObject.activeSelf);
            Assert.IsFalse(Part(visual, "PopRoot").gameObject.activeSelf);
            visual.Advance(0.05f);
            Assert.AreEqual(BubbleVisual.VisualState.Pop, visual.State);
            Assert.IsFalse(Part(visual, "PopRoot").gameObject.activeSelf, "Reduced motion omits flying droplets.");
            visual.Advance(0.05f);
            AssertHidden(visual);
            visual.Advance(100f);
            AssertHidden(visual);
            visual.PreviewIdle();
            Assert.AreEqual(BubbleVisual.VisualState.Idle, visual.State);
            AssertStableAcrossTime(visual);
        }

        [Test]
        public void SoapSurfaceClock_RemainsContinuousAcrossHoverAndTrashCancellation()
        {
            var visual = Create("Trash");
            Assert.AreEqual(0f, Film(visual).GetFloat("_SurfaceTime"), "The first frame has a deterministic soap shape.");
            visual.Advance(0.37f);
            visual.SetHovered(true);
            Assert.That(Film(visual).GetFloat("_SurfaceTime"), Is.EqualTo(0.37f).Within(0.00001f),
                "Hover must not restart the surface deformation.");
            visual.Advance(0.21f);
            visual.SetTrashReady(true);
            Assert.That(Film(visual).GetFloat("_SurfaceTime"), Is.EqualTo(0.58f).Within(0.00001f));
            visual.Advance(0.20f);
            visual.SetTrashReady(false);
            Assert.That(Film(visual).GetFloat("_SurfaceTime"), Is.EqualTo(0.78f).Within(0.00001f),
                "Retreat changes the trash state without snapping the soap shape.");
            visual.Advance(0.5f);
            Assert.AreEqual(BubbleVisual.VisualState.Hover, visual.State);
            Assert.That(Film(visual).GetFloat("_SurfaceTime"), Is.EqualTo(1.28f).Within(0.00001f));
            visual.PreviewIdle();
            Assert.AreEqual(0f, Film(visual).GetFloat("_SurfaceTime"), "Explicit reuse starts the surface afresh.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SoapSurfaceClock_ReducedMotionFreezesCurrentShape_AndResumesWithoutCatchup(bool globalSetting)
        {
            var visual = Create("Home");
            visual.Advance(0.65f);
            if (globalSetting) LabMotion.Reduced = true;
            else visual.ReducedMotionOverride = true;
            visual.Advance(1f);
            visual.SetHovered(true);
            visual.Advance(0.5f);
            Assert.That(Film(visual).GetFloat("_SurfaceTime"), Is.EqualTo(0.65f).Within(0.00001f),
                "Reduced motion freezes the current deformation instead of jumping to its first frame.");
            if (globalSetting) LabMotion.Reduced = false;
            else visual.ReducedMotionOverride = false;
            visual.Advance(0.35f);
            Assert.That(Film(visual).GetFloat("_SurfaceTime"), Is.EqualTo(1f).Within(0.00001f),
                "Resuming adds only new animation time, without catching up the paused interval.");
        }

        [UnityTest]
        public IEnumerator SoapShader_ChangesTheRenderedSilhouette_AndReducedMotionFreezesIt()
        {
            const int resolution = 256;
            var visual = Create("Home");
            var shell = Part(visual, "Shell");
            var shellRenderer = shell.GetComponent<Renderer>();
            var amplitude = shellRenderer.sharedMaterial.GetFloat("_WobbleAmplitude");
            Assert.That(amplitude, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.02f),
                "The authored shell needs a restrained, nonzero wobble.");
            var requiredExtent = shell.GetComponent<MeshFilter>().sharedMesh.bounds.extents * (1f + amplitude);
            var actualExtent = shellRenderer.localBounds.extents;
            Assert.IsTrue(actualExtent.x >= requiredExtent.x && actualExtent.y >= requiredExtent.y
                && actualExtent.z >= requiredExtent.z, "Culling bounds must include the shader-deformed shell.");
            // Only this shell is visible to this camera, including when other PlayMode suites leave a scene loaded.
            shell.gameObject.layer = 31;
            Part(visual, "IconWrapper").gameObject.SetActive(false);
            Part(visual, "PopRoot").gameObject.SetActive(false);
            var cameraObject = new GameObject("Isolated soap surface test camera");
            cameraObject.transform.SetParent(_root.transform);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << 31;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.orthographic = true;
            camera.orthographicSize = 0.038f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            camera.transform.position = shell.position + Vector3.back * 0.2f;
            camera.transform.LookAt(shell.position);

            var firstFrame = SurfaceContour(camera, resolution);
            Assert.Greater(firstFrame.Count(edge => edge >= 0), resolution,
                "The soap shell must already be visible on its first frame.");
            visual.Advance(0.3f);
            var early = SurfaceContour(camera, resolution);
            visual.Advance(2.7f);
            var later = SurfaceContour(camera, resolution);
            Assert.Greater(early.Zip(later, (a, b) => a != b ? 1 : 0).Sum(), 6,
                "Advancing the surface clock must change the actual shell outline, not only its colors.");

            visual.ReducedMotionOverride = true;
            visual.Advance(3f);
            CollectionAssert.AreEqual(later, SurfaceContour(camera, resolution),
                "Reduced motion must preserve the currently rendered shape.");
            // A real frame interval also catches accidental dependence on Unity's global shader time.
            yield return new WaitForSecondsRealtime(0.2f);
            CollectionAssert.AreEqual(later, SurfaceContour(camera, resolution),
                "The shell must remain frozen while the rest of Unity continues rendering.");
        }

        static void AssertHidden(BubbleVisual visual)
        {
            Assert.IsTrue(visual.IsPopped);
            Assert.IsFalse(Part(visual, "Shell").GetComponent<Renderer>().enabled);
            Assert.IsFalse(Part(visual, "IconWrapper").gameObject.activeSelf);
            Assert.IsFalse(Part(visual, "PopRoot").gameObject.activeSelf);
            Assert.IsFalse(Part(visual, "PreviewItem").gameObject.activeSelf);
        }

        static void AssertReset(BubbleVisual visual, Vector3 itemPosition, Vector3 itemScale)
        {
            Assert.AreEqual(BubbleVisual.VisualState.Idle, visual.State);
            Assert.AreEqual(0f, visual.StateTime);
            Assert.AreEqual(0f, visual.HoverSeconds);
            Assert.AreEqual(0f, Film(visual).GetFloat("_SurfaceTime"), "Reuse clears the shader's deformation clock.");
            Assert.IsFalse(visual.IsPopped);
            Assert.IsTrue(Part(visual, "Shell").GetComponent<Renderer>().enabled);
            Assert.IsTrue(Part(visual, "IconWrapper").gameObject.activeSelf);
            Assert.IsFalse(Part(visual, "PopRoot").gameObject.activeSelf);
            var item = Part(visual, "PreviewItem");
            Assert.IsFalse(item.gameObject.activeSelf);
            SameVector(itemPosition, item.localPosition, "Reset restores dummy position.");
            SameVector(itemScale, item.localScale, "Reset restores dummy scale.");
        }

        static void AssertStableAcrossTime(BubbleVisual visual)
        {
            var transforms = visual.GetComponentsInChildren<Transform>(true);
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var scales = transforms.Select(t => t.localScale).ToArray();
            var film = Film(visual);
            visual.Advance(3.17f);
            for (int i = 0; i < transforms.Length; i++)
            {
                SameVector(positions[i], transforms[i].localPosition, transforms[i].name + " must not bob.");
                SameVector(scales[i], transforms[i].localScale, transforms[i].name + " must not pulse.");
                Assert.Less(Quaternion.Angle(rotations[i], transforms[i].localRotation), 0.01f,
                    transforms[i].name + " must not continuously turn.");
            }
            Assert.AreEqual(film.GetFloat("_Glow"), Film(visual).GetFloat("_Glow"), "Reduced motion does not pulse the glow.");
            Assert.AreEqual(film.GetFloat("_SurfaceTime"), Film(visual).GetFloat("_SurfaceTime"),
                "Reduced motion also freezes shader animation, which transform comparisons cannot observe.");
        }

        static int[] SurfaceContour(Camera camera, int resolution)
        {
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(resolution, resolution, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                texture.Apply();
                var pixels = texture.GetPixels32();
                var edges = Enumerable.Repeat(-1, resolution * 2).ToArray();
                // Keep only the first/last visible pixel of each scan line. Rainbow or highlight movement
                // inside a stationary circle cannot pass the silhouette-change assertion.
                for (int y = 0; y < resolution; y++)
                    for (int x = 0; x < resolution; x++)
                    {
                        if (pixels[y * resolution + x].a < 8) continue;
                        if (edges[y * 2] < 0) edges[y * 2] = x;
                        edges[y * 2 + 1] = x;
                    }
                return edges;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
#endif
