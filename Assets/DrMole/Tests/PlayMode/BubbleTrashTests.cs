using System;
using System.Collections;
using System.Linq;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Uses XRI selection callbacks and real workspace/tool owners. Device reach and comfort remain device checks.
    public class BubbleTrashTests
    {
        GameObject _root;
        LabTheme _theme;
        Material _material;
        LabContext _ctx;
        GraphEditor _editor;
        PreviewGate _gate;
        WorkspacePresenter _workspace;
        BubbleTrash _trash;
        Toolkit _kit;
        XRInteractionManager _manager;
        FeedbackTestInteractor _hand, _other;
        Tracking _tracking;
        bool _reduced;
        string _oxygen, _hydrogen, _unrelated;

        sealed class Tracking : ITrackingMonitor
        {
            double _loss = double.NegativeInfinity;
            public double Now => Time.realtimeSinceStartupAsDouble;
            public CapabilityState Hands => new CapabilityState(Availability.Available);
            public bool LostSince(double time) => _loss >= time;
            public event Action TrackingLost;
            public void Lose() { _loss = Now; TrackingLost?.Invoke(); }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.CreateScene("Bubble trash " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(scene);
            // Preserve the initial test scene because a focused invocation keeps its runner there.
            if (previous.IsValid() && previous.isLoaded && (previous.name == "LabMain"
                || previous.name.StartsWith("Molecule feedback ", StringComparison.Ordinal)
                || previous.name.StartsWith("Bubble trash ", StringComparison.Ordinal)))
                yield return SceneManager.UnloadSceneAsync(previous);
            _reduced = LabMotion.Reduced;
            LabMotion.Reduced = false;
            _root = new GameObject("Trash test lab");
            _manager = _root.AddComponent<XRInteractionManager>();
#if UNITY_EDITOR
            _theme = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<LabTheme>("Assets/DrMole/Art/LabTheme.asset"));
#else
            _theme = ScriptableObject.CreateInstance<LabTheme>();
#endif
            _material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
#if !UNITY_EDITOR
            _theme.atomH = _theme.atomC = _theme.atomO = _theme.bond = _theme.trim =
                _theme.ghostBond = _theme.hover = _theme.tether = _theme.enamel = _material;
#endif
            Tooltip.Init(_theme);
            var camera = new GameObject("Trash test viewer");
            camera.transform.SetParent(_root.transform);
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, .5f, -.6f);
            camera.AddComponent<Camera>();
            camera.AddComponent<AudioListener>();
            Assert.AreSame(camera.GetComponent<Camera>(), Camera.main);
            var light = new GameObject("Trash test key light");
            light.transform.SetParent(_root.transform);
            light.transform.rotation = Quaternion.Euler(35, -25, 0);
            light.AddComponent<Light>().type = LightType.Directional;
            _editor = new GraphEditor();
            _gate = new PreviewGate(_editor);
            _tracking = new Tracking();
            var content = ContentLoader.LoadBundled();
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: true));
            var guide = new GuideFlow(_editor, samples, content.Catalog, "water");
            _ctx = new LabContext(content, _editor, _gate, samples, guide, _tracking, _theme, _root.transform);
            _kit = new Toolkit(_ctx, _root.transform);
            _ctx.Toolkit = _kit;
            _workspace = WorkspacePresenter.Create(_ctx, _root.transform);
            _ctx.Workspace = _workspace;
            _trash = BubbleTrash.Create(_ctx);
            _ctx.Trash = _trash;
            // Step only the cosmetic clock explicitly, so slow CI frames cannot finish a disposal before assertions.
            _trash.Visual.enabled = false;
            _hand = Interactor("First hand");
            _oxygen = Add(Element.O);
            _hydrogen = Add(Element.H);
            _unrelated = Add(Element.C);
            Assert.IsTrue(_editor.Apply(new GraphCommand.AddBond(_oxygen, _hydrogen), _editor.Current.Revision).Ok);
            _workspace.SetPose(_oxygen, new Vector3(-.17f, .3f, 0));
            _workspace.SetPose(_hydrogen, new Vector3(-.11f, .3f, 0));
            _workspace.SetPose(_unrelated, new Vector3(.35f, .3f, .3f));
            yield return Frames(2);
            Assert.IsFalse(_trash.IsVisible, "Trash appears only during an eligible grab.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hand != null) { _hand.Selecting = false; _hand.Target = null; }
            if (_other != null) { _other.Selecting = false; _other.Target = null; }
            if (_trash != null) _trash.Cancel();
            _ctx?.Guide.Dispose();
            Object.Destroy(_root);
            yield return null;
            Object.Destroy(_theme);
            Object.Destroy(_material);
            LabMotion.Reduced = _reduced;
            yield return null;
        }

        string Add(Element element) => _editor.Apply(new GraphCommand.AddAtom(element), _editor.Current.Revision).CreatedIds[0];
        ModelView Model(string id) => _workspace.Models.First(m => m.Contains(id));
        Transform Copy => _trash.transform.Find("Disposal Copy");
        static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }

        FeedbackTestInteractor Interactor(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            var interactor = go.AddComponent<FeedbackTestInteractor>();
            interactor.interactionManager = _manager;
            return interactor;
        }

        void Select(XRGrabInteractable grab, Vector3 point, FeedbackTestInteractor hand = null)
        {
            if (hand == null) hand = _hand;
            grab.interactionManager = _manager;
            grab.attachEaseInTime = 0;
            hand.transform.position = point;
            hand.Target = grab;
            hand.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)hand, grab);
        }

        void Release(XRGrabInteractable grab, bool canceled = false, FeedbackTestInteractor hand = null)
        {
            if (hand == null) hand = _hand;
            hand.Selecting = false;
            hand.Target = null;
            if (canceled) _manager.SelectCancel((IXRSelectInteractor)hand, grab);
            else _manager.SelectExit((IXRSelectInteractor)hand, grab);
        }

        IEnumerator ApproachModel(Vector3 offset = default)
        {
            var model = Model(_oxygen);
            Select(model.Grab, model.Atoms.First(a => a.AtomId == _oxygen).transform.position);
            yield return Frames(2);
            Assert.IsTrue(_trash.IsVisible);
            _hand.transform.position += _trash.TargetPosition + offset - model.HeldAtom.transform.position;
            yield return Frames(3);
            Assert.IsTrue(model.IsHeld, "XRI must retain the actual model selection.");
            Assert.IsTrue(_trash.IsReady, "Held atom distance=" + Vector3.Distance(model.HeldAtom.transform.position, _trash.TargetPosition));
            Assert.IsNull(_gate.Active, "A trash target cannot simultaneously propose a bond or cut.");
            _trash.Visual.Advance(.3f);
        }

        ToolBody CreateTool(out GameObject companion)
        {
            var root = new GameObject("Reusable test tool");
            root.transform.SetParent(_root.transform);
            Shapes.Primitive(PrimitiveType.Cube, "Tool body", root.transform, new Vector3(0, .06f, 0),
                new Vector3(.18f, .12f, .03f), _theme.trim);
            var tool = ToolBody.Attach(_ctx, _kit, root, ToolId.WhyLens, "Test tool", "Reusable", Vector3.zero, snaps: false);
            companion = new GameObject("Tool companion");
            companion.transform.SetParent(_root.transform);
            tool.AddCompanion(companion);
            tool.Show(new Vector3(-.2f, .2f, .1f), Quaternion.identity);
            return tool;
        }

        IEnumerator ApproachTool(ToolBody tool)
        {
            Select(tool.Grab, tool.GripPoint.position);
            yield return Frames(2);
            Assert.IsTrue(_trash.IsVisible);
            _hand.transform.position += _trash.TargetPosition - tool.GripPoint.position;
            yield return Frames(3);
            Assert.IsTrue(tool.IsHeld);
            Assert.IsTrue(_trash.IsReady, "The point where the hand holds the tool, rather than its root, enters the target.");
            Assert.Greater(Vector3.Distance(tool.transform.position, _trash.TargetPosition), .1f);
        }

        void AssertUnchanged(int revision)
        {
            Assert.AreEqual(revision, _editor.Current.Revision);
            Assert.IsNotNull(_editor.Current.FindAtom(_oxygen));
            Assert.IsNotNull(_editor.Current.FindAtom(_hydrogen));
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
            Assert.IsFalse(_trash.LastCommitSucceeded);
            Assert.IsNull(Copy, "Canceled or refused gestures create no success snapshot.");
        }

        [UnityTest]
        public IEnumerator ModelRelease_RemovesWholeComponentOnce_AnimatesRenderOnlyCopy_AndUndoRestores()
        {
            var original = _editor.Current;
            _ctx.Guide.ResumeTutorial(nameof(GuideStep.TrashAtom));
            int changes = 0;
            _editor.WorkspaceChanged += _ => changes++;
            yield return ApproachModel(Vector3.left * .035f);
            Assert.AreEqual(GuideStep.TrashAtom, _ctx.Guide.Step, "Hovering over the open can cannot complete disposal.");
            CaptureReady();
            var model = Model(_oxygen);
            Release(model.Grab);
            Assert.AreEqual(original.Revision + 1, _editor.Current.Revision);
            Assert.AreEqual(1, changes);
            Assert.IsInstanceOf<GraphCommand.RemoveModel>(_editor.LastCommand);
            Assert.IsNull(_editor.Current.FindAtom(_oxygen));
            Assert.IsNull(_editor.Current.FindAtom(_hydrogen));
            Assert.AreSame(original.FindAtom(_unrelated), _editor.Current.FindAtom(_unrelated));
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.IsTrue(_trash.LastCommitSucceeded);
            Assert.AreEqual(GuideStep.TryLens, _ctx.Guide.Step, "Releasing a model into the can advances the guide.");
            var copy = Copy;
            Assert.IsNotNull(copy);
            Assert.IsNotEmpty(copy.GetComponentsInChildren<MeshRenderer>());
            Assert.IsEmpty(copy.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(copy.GetComponentsInChildren<Rigidbody>(true));
            Assert.IsEmpty(copy.GetComponentsInChildren<MonoBehaviour>(true), "A disposal snapshot has no gameplay ownership.");
            Assert.IsFalse(_trash.ReleaseModel(model, _hand, false), "A duplicate callback cannot consume the same model twice.");
            Assert.AreEqual(1, changes);
            var scale = copy.localScale.magnitude;
            _trash.Visual.Advance(.225f);
            Assert.Less(copy.localScale.magnitude, scale * .8f);
            _trash.Visual.Advance(2f);
            yield return Frames(2);
            Assert.IsNull(Copy);
            Assert.IsFalse(_trash.IsVisible);
            Assert.AreEqual(1, changes);
            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            CollectionAssert.AreEqual(original.Atoms, _editor.Current.Atoms);
            CollectionAssert.AreEqual(original.Bonds, _editor.Current.Bonds);
            yield return Frames(2);
            Assert.IsTrue(Model(_oxygen).Contains(_hydrogen));
            Assert.IsNull(Copy, "Undo restores domain views, not the consumed cosmetic copy.");
        }

        [UnityTest]
        public IEnumerator LeavingTheBubbleBeforeRelease_PreservesTheEntireModel()
        {
            int revision = _editor.Current.Revision;
            yield return ApproachModel();
            _hand.transform.position += Vector3.left * .2f;
            yield return Frames(3);
            Assert.IsFalse(_trash.IsReady);
            _trash.Visual.Advance(.35f);
            Assert.AreEqual(BubbleVisual.VisualState.Idle, _trash.Visual.State);
            Release(Model(_oxygen).Grab);
            yield return Frames(2);
            AssertUnchanged(revision);
        }

        [UnityTest]
        public IEnumerator CancelledXriSelection_NeverDeletes()
        {
            int revision = _editor.Current.Revision;
            yield return ApproachModel();
            Release(Model(_oxygen).Grab, canceled: true);
            yield return Frames(2);
            AssertUnchanged(revision);
            Assert.IsFalse(_trash.IsVisible);
        }

        [UnityTest]
        public IEnumerator TrackingLoss_InvalidatesAnArmedGestureUntilAFreshGrab()
        {
            int revision = _editor.Current.Revision;
            yield return ApproachModel();
            _tracking.Lose();
            yield return Frames(2);
            Assert.IsFalse(_trash.IsReady);
            Assert.IsFalse(_trash.IsVisible);
            Release(Model(_oxygen).Grab);
            yield return Frames(2);
            AssertUnchanged(revision);
        }

        [UnityTest]
        public IEnumerator RecenterImmediatelyBeforeRelease_InvalidatesTheCapturedSpaceRevision()
        {
            int revision = _editor.Current.Revision;
            yield return ApproachModel();
            _gate.InvalidateSpace();
            Release(Model(_oxygen).Grab);
            yield return Frames(2);
            AssertUnchanged(revision);
        }

        [UnityTest]
        public IEnumerator GraphEditImmediatelyBeforeRelease_RejectsTheStaleMoleculeGesture()
        {
            yield return ApproachModel();
            var model = Model(_oxygen);
            string added = Add(Element.H);
            int revision = _editor.Current.Revision;
            Release(model.Grab);
            yield return Frames(2);
            AssertUnchanged(revision);
            Assert.IsNotNull(_editor.Current.FindAtom(added));
            Assert.IsInstanceOf<GraphCommand.AddAtom>(_editor.LastCommand);
        }

        [UnityTest]
        public IEnumerator ASecondHandCancelsTrash_AndItsReleaseCannotDeleteTheAnchoredModel()
        {
            int revision = _editor.Current.Revision;
            yield return ApproachModel();
            var model = Model(_oxygen);
            _other = Interactor("Second hand");
            Select(model.Grab, model.Atoms.First(a => a.AtomId == _hydrogen).transform.position, _other);
            yield return Frames(2);
            Assert.AreEqual(2, model.Grab.interactorsSelecting.Count);
            Assert.IsFalse(_trash.IsReady);
            Release(model.Grab, canceled: true, hand: _other);
            Release(model.Grab);
            yield return Frames(2);
            AssertUnchanged(revision);
        }

        [UnityTest]
        public IEnumerator EnteringAndReleasingWithoutADisplayedReadyFrame_DoesNotDelete()
        {
            int revision = _editor.Current.Revision;
            var model = Model(_oxygen);
            Select(model.Grab, model.Atoms[0].transform.position);
            yield return Frames(2);
            Assert.IsFalse(_trash.IsReady);
            // A pose can arrive immediately before selectExited; it has not shown the red/open-lid cue yet.
            model.transform.position += _trash.TargetPosition - model.HeldAtom.transform.position;
            Assert.Less(Vector3.Distance(model.HeldAtom.transform.position, _trash.TargetPosition), .001f);
            Release(model.Grab);
            yield return Frames(2);
            AssertUnchanged(revision);
        }

        [UnityTest]
        public IEnumerator ToolRelease_StowsTheReusableInstanceAndCompanion_OnlyOnce()
        {
            int revision = _editor.Current.Revision;
            var tool = CreateTool(out var companion);
            int stows = 0;
            tool.Stowing += () => stows++;
            yield return ApproachTool(tool);
            Release(tool.Grab);
            yield return Frames(2);
            Assert.IsFalse(tool.IsOut);
            Assert.IsFalse(companion.activeSelf);
            Assert.AreSame(tool, _kit.Get(ToolId.WhyLens));
            Assert.AreEqual(1, _kit.All.Count);
            Assert.AreEqual(1, stows);
            Assert.AreEqual(revision, _editor.Current.Revision, "Putting a tool away is not a chemistry edit.");
            Assert.IsTrue(_trash.LastCommitSucceeded);
            Assert.IsNotNull(Copy);
            Assert.IsFalse(_trash.ReleaseTool(tool, _hand, false));
            Assert.AreEqual(1, stows);
            _trash.Visual.Advance(2f);
            yield return Frames(2);
            Assert.IsNull(Copy);
            _kit.TakeOut(ToolId.WhyLens);
            Assert.IsTrue(tool.IsOut);
            Assert.IsTrue(companion.activeSelf);
            Assert.AreSame(tool, _kit.Get(ToolId.WhyLens));
            Assert.AreEqual(1, _kit.All.Count);
        }

        [UnityTest]
        public IEnumerator CancelledToolRelease_LeavesToolAndCompanionAvailable()
        {
            var tool = CreateTool(out var companion);
            yield return ApproachTool(tool);
            Release(tool.Grab, canceled: true);
            yield return Frames(2);
            Assert.IsTrue(tool.IsOut);
            Assert.IsTrue(companion.activeSelf);
            Assert.IsFalse(_trash.LastCommitSucceeded);
            Assert.IsNull(Copy);
        }

        [UnityTest]
        public IEnumerator RecenterBetweenToolReleaseAndDeferredStow_CancelsThePendingDisposal()
        {
            var tool = CreateTool(out var companion);
            yield return ApproachTool(tool);
            Release(tool.Grab);
            Assert.IsTrue(tool.IsOut, "XRI must finish restoring its parent before tool stow runs.");
            _gate.InvalidateSpace();
            yield return Frames(2);
            Assert.IsTrue(tool.IsOut);
            Assert.IsTrue(companion.activeSelf);
            Assert.IsFalse(_trash.LastCommitSucceeded);
            Assert.IsNull(Copy);
        }

        [UnityTest]
        public IEnumerator FocusAndPauseLoss_RejectOldHoldsAfterRecovery()
        {
            int revision = _editor.Current.Revision;
            foreach (string message in new[] { "OnApplicationFocus", "OnApplicationPause" })
            {
                // Return the test model to its initial location before a new deliberate approach.
                var model = Model(_oxygen);
                model.transform.position += new Vector3(-.17f, .3f, 0) - model.Atoms[0].transform.position;
                yield return ApproachModel();
                bool lostValue = message == "OnApplicationPause";
                _trash.SendMessage(message, lostValue);
                Assert.IsFalse(_trash.IsVisible);
                _trash.SendMessage(message, !lostValue);
                yield return Frames(2);
                Assert.IsFalse(_trash.IsReady, "Regaining focus cannot rearm an old grab.");
                Release(model.Grab);
                yield return Frames(2);
                AssertUnchanged(revision);
            }
        }

        [UnityTest]
        public IEnumerator DisableDuringDisposal_CleansCopy_AndReenableDoesNotReplayTheCommit()
        {
            yield return ApproachModel();
            Release(Model(_oxygen).Grab);
            int revision = _editor.Current.Revision;
            Assert.IsNotNull(Copy);
            _trash.gameObject.SetActive(false);
            yield return Frames(2);
            Assert.IsNull(Copy);
            _trash.gameObject.SetActive(true);
            yield return Frames(2);
            Assert.IsFalse(_trash.IsVisible);
            Assert.AreEqual(revision, _editor.Current.Revision);
            Assert.IsNull(_editor.Current.FindAtom(_oxygen));
            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), revision).Ok);
            yield return Frames(2);
            Assert.IsTrue(Model(_oxygen).Contains(_hydrogen));
        }

        [UnityTest]
        public IEnumerator HandheldWhyLens_CancelPreservesIt_ReleaseStowsDockAndLens_ReturnsInspectionCopy_AndCanRetake()
        {
#if !UNITY_EDITOR
            _theme.lensMask = _theme.revealO = _theme.revealH = _theme.revealBond = _theme.revealHighlight =
                _theme.liquid = _theme.glass = _theme.button = _material;
#endif
            var content = _ctx.Content;
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: true));
            var guide = new GuideFlow(_editor, samples, content.Catalog, "water");
            var context = new LabContext(content, _editor, _gate, samples, guide, _tracking, _theme, _root.transform)
            { Workspace = _workspace, Toolkit = _kit, Trash = _trash };
            try
            {
                var chamber = ThermalChamber.Create(context, _root.transform);
                var water = content.Catalog.Find("water").Graph;
                var made = samples.Create(new ModelSnapshot(water.Atoms, water.Bonds, water.Stereo), "room");
                Assert.IsTrue(made.Ok, made.Detail);
                chamber.Show(made.Sample.Id);
                var lens = WhyLens.Create(context, _root.transform, chamber);
                var tool = ToolBody.Attach(context, _kit, lens.Dock.gameObject, ToolId.WhyLens, "Why Lens", "Inspect models",
                    Vector3.zero);
                tool.AddCompanion(lens.gameObject);
                tool.Stowing += lens.Stow;
                tool.Show(new Vector3(-.2f, .2f, .1f), Quaternion.identity);
                yield return Frames(2);
                var grab = lens.GetComponent<XRGrabInteractable>();
                var grip = lens.transform.Find("Handle");
                int revision = _editor.Current.Revision;

                // The handheld companion, rather than its dock's ToolBody grab, owns this selection.
                Select(grab, grip.position);
                yield return Frames(2);
                Assert.IsFalse(tool.IsHeld);
                Assert.IsTrue(_trash.IsVisible);
                _hand.transform.position += _trash.TargetPosition - grip.position;
                yield return Frames(3);
                Assert.IsTrue(_trash.IsReady);
                Release(grab, canceled: true);
                yield return Frames(2);
                Assert.IsTrue(tool.IsOut);
                Assert.IsTrue(lens.gameObject.activeInHierarchy);
                Assert.IsFalse(_trash.LastCommitSucceeded);
                Assert.IsNull(Copy);

                lens.Stow();
                Select(grab, grip.position);
                yield return Frames(2);
                // Sample inspection now chooses the nearest subject; keep the chamber closer than the workspace atoms.
                chamber.transform.position = lens.transform.position + Vector3.forward * .04f - Vector3.up * (ThermalChamber.Height / 2f);
                yield return Frames(2);
                var representative = chamber.Field.RepresentativeHandle;
                Assert.IsTrue(representative.enabled, "The held lens reveals the chamber's representative molecule.");
                representative.interactionManager = _manager;
                _other = Interactor("Representative pinch");
                _other.transform.position = representative.transform.position;
                _other.Target = representative;
                _other.Selecting = true;
                _manager.SelectEnter((IXRSelectInteractor)_other, representative);
                _other.Selecting = false;
                _other.Target = null;
                _manager.SelectExit((IXRSelectInteractor)_other, representative);
                var inspection = _root.GetComponentInChildren<InspectionCopy>();
                Assert.IsNotNull(inspection, "A real representative pinch creates the read-only inspection copy.");

                _hand.transform.position += _trash.TargetPosition - grip.position;
                yield return Frames(3);
                Assert.IsTrue(_trash.IsReady);
                Release(grab);
                yield return Frames(2);
                Assert.IsFalse(tool.IsOut);
                Assert.IsFalse(lens.gameObject.activeSelf);
                Assert.IsTrue(inspection == null, "Stowing the lens returns its independent inspection copy.");
                Assert.IsTrue(_trash.LastCommitSucceeded);
                Assert.IsNotNull(Copy);
                Assert.AreEqual(revision, _editor.Current.Revision, "Read-only lens content never edits the workspace.");
                Assert.AreSame(made.Sample, samples.Find(made.Sample.Id), "The chamber's sample remains intact.");
                _trash.Visual.Advance(2f);
                yield return Frames(2);
                Assert.IsNull(Copy);
                _kit.TakeOut(ToolId.WhyLens);
                yield return Frames(2);
                Assert.AreSame(tool, _kit.Get(ToolId.WhyLens));
                Assert.IsTrue(tool.IsOut);
                Assert.IsTrue(lens.gameObject.activeInHierarchy);
                Assert.Less(Vector3.Distance(lens.transform.position, lens.Dock.position + lens.Dock.up * .15f), .001f);
                Assert.IsNull(_root.GetComponentInChildren<InspectionCopy>());
            }
            finally { guide.Dispose(); }
        }

        void CaptureReady()
        {
#if UNITY_EDITOR
            // A separate camera leaves the tracked viewer and its interaction placement untouched.
            var cameraObject = new GameObject("Trash ready capture");
            cameraObject.transform.SetParent(_root.transform);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.transform.position = _trash.TargetPosition + new Vector3(.045f, .045f, -.25f);
            camera.transform.LookAt(_trash.TargetPosition + Vector3.left * .015f);
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.04f, .06f, .08f);
            camera.fieldOfView = 35f;
            var target = RenderTexture.GetTemporary(1280, 960, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(1280, 960, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.aspect = 1280f / 960f;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
                image.Apply();
                var pixels = image.GetPixels32();
                var background = pixels[0];
                int visible = 0;
                for (int y = 240; y < 720; y += 8)
                    for (int x = 320; x < 960; x += 8)
                    {
                        var pixel = pixels[y * 1280 + x];
                        if (Mathf.Abs(pixel.r - background.r) + Mathf.Abs(pixel.g - background.g)
                            + Mathf.Abs(pixel.b - background.b) > 20) visible++;
                    }
                Assert.Greater(visible, 50, "The ready-state capture must contain visible geometry in its center.");
                var directory = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,
                    "../artifacts/bubble-menu/integration"));
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, "live-trash-ready.png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
                Object.Destroy(cameraObject);
            }
#endif
        }
    }
}
