using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Drives real XRI selection callbacks without a headset. Not a substitute for device comfort/stereo checks.
    public sealed class FeedbackTestInteractor : XRBaseInteractor
    {
        public IXRInteractable Target;
        public bool Selecting;
        public override bool isSelectActive => Selecting;
        public override void GetValidTargets(List<IXRInteractable> targets)
        {
            targets.Clear();
            if (Target != null) targets.Add(Target);
        }
    }

    public class MoleculeFeedbackTests
    {
        GameObject _root;
        LabTheme _theme;
        Material _material;
        GraphEditor _editor;
        PreviewGate _gate;
        WorkspacePresenter _workspace;
        MoleculeFeedback _feedback;
        FeedbackTestInteractor _hand, _other;
        XRInteractionManager _manager;
        Tracking _tracking;
        string _a, _b;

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
            // Lab scene tests leave their XR rig active. Isolate the camera and interaction manager so
            // feedback billboards and captures use the same viewer, regardless of test execution order.
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = UnityEngine.SceneManagement.SceneManager.CreateScene("Molecule feedback " + Guid.NewGuid().ToString("N"));
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            // Keep Unity's initial test scene: it owns the runner in a focused test invocation.
            if (previous.IsValid() && previous.isLoaded
                && (previous.name == "LabMain" || previous.name.StartsWith("Molecule feedback ", StringComparison.Ordinal)))
                yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(previous);
            _root = new GameObject("Feedback test lab");
            _manager = _root.AddComponent<XRInteractionManager>();
#if UNITY_EDITOR
            _theme = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<LabTheme>("Assets/DrMole/Art/LabTheme.asset"));
#else
            _theme = ScriptableObject.CreateInstance<LabTheme>();
#endif
            _material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
#if !UNITY_EDITOR
            _theme.atomH = _theme.atomC = _theme.atomO = _theme.bond = _theme.trim =
                _theme.ghostBond = _theme.hover = _theme.tether = _material;
#endif
            var light = new GameObject("Feedback test light");
            light.transform.SetParent(_root.transform);
            light.transform.rotation = Quaternion.Euler(35, -25, 0);
            light.AddComponent<Light>().type = LightType.Directional;
            var camera = new GameObject("Feedback test viewer");
            camera.transform.SetParent(_root.transform);
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0.5f, -0.6f);
            camera.AddComponent<Camera>();
            camera.AddComponent<AudioListener>();
            Assert.AreSame(camera.GetComponent<Camera>(), Camera.main);
            _editor = new GraphEditor();
            _gate = new PreviewGate(_editor);
            _tracking = new Tracking();
            var ctx = new LabContext(ContentLoader.LoadBundled(), _editor, _gate, null, null,
                _tracking, _theme, _root.transform);
            _workspace = WorkspacePresenter.Create(ctx, _root.transform);
            ctx.Workspace = _workspace;
            // The cradle is a separate tool; place it where the old bench layout had it.
            _workspace.CreateCradle(_root.transform).transform.localPosition = new Vector3(0, 0, -0.12f);
            _feedback = _workspace.GetComponentInChildren<MoleculeFeedback>();
            var hand = new GameObject("Feedback test hand");
            hand.transform.SetParent(_root.transform);
            _hand = hand.AddComponent<FeedbackTestInteractor>();
            _hand.interactionManager = _manager;
            _a = _editor.Apply(new GraphCommand.AddAtom(Element.O), _editor.Current.Revision).CreatedIds[0];
            _b = _editor.Apply(new GraphCommand.AddAtom(Element.H), _editor.Current.Revision).CreatedIds[0];
            _workspace.SetPose(_a, new Vector3(-0.15f, 0.3f, 0));
            _workspace.SetPose(_b, new Vector3(0.15f, 0.3f, 0));
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _hand.Selecting = false;
            _hand.Target = null;
            Object.Destroy(_root);
            yield return null;
            Object.Destroy(_theme);
            Object.Destroy(_material);
            yield return null;
        }

        ModelView Model(string id) => _workspace.Models.First(m => m.Contains(id));
        AtomView Atom(string id) => Model(id).Atoms.First(a => a.AtomId == id);
        Transform Ghost => _feedback.transform.Find("Dashed join preview");
        AudioSource ActiveVoice => _feedback.GetComponentsInChildren<AudioSource>().FirstOrDefault();

        void Select(XRBaseInteractable target)
        {
            target.interactionManager = _manager;
            if (target is XRGrabInteractable grab) grab.attachEaseInTime = 0;
            _hand.transform.position = target.transform.position;
            _hand.Target = target;
            _hand.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
        }

        void Release(XRBaseInteractable target, bool cancel = false)
        {
            _hand.Selecting = false;
            _hand.Target = null;
            if (cancel) _manager.SelectCancel((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
            else _manager.SelectExit((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
        }

        IEnumerator Approach()
        {
            Select(Model(_a).Grab);
            yield return null;
            _hand.transform.position += Atom(_b).transform.position + Vector3.left * 0.075f - Atom(_a).transform.position;
            yield return null;
            yield return null;
            Assert.IsTrue(Model(_a).IsHeld, "Test interactor must retain selection.");
            Assert.That(_gate.Active?.Kind, Is.EqualTo(PreviewKind.Join),
                "Atom distance=" + Vector3.Distance(Atom(_a).transform.position, Atom(_b).transform.position));
            Assert.IsTrue(Ghost.gameObject.activeSelf, "Valid close models show a ghost connection.");
            Assert.IsTrue(Model(_a).HeldIndicator.enabled, "The held component is marked.");
            Assert.IsFalse(Model(_b).HeldIndicator.enabled, "An unheld component is not marked.");
            Assert.IsNull(ActiveVoice, "Preview is silent.");
        }

        [UnityTest]
        public IEnumerator Join_ShowsDashedPreview_FormsAndPlaysOnce_ThenCleansUp()
        {
            yield return Approach();
            var dashes = Ghost.GetComponentsInChildren<Renderer>();
            Assert.Greater(dashes.Length, 1, "Preview has actual separated geometry.");
            Capture("join-preview", (Atom(_a).transform.position + Atom(_b).transform.position) * 0.5f);
            Release(Model(_a).Grab);
            Assert.That(_editor.Current.Bonds.Count, Is.EqualTo(1));
            Assert.IsFalse(Ghost.gameObject.activeSelf);
            Assert.That(ActiveVoice.clip.name, Is.EqualTo("Bond forming"));
            yield return null;
            yield return null;
            var bond = _workspace.transform.Find("Model/Bond " + _editor.Current.Bonds[0].Id + "/Part 0");
            Assert.IsNotNull(bond);
            float initialLength = bond.localScale.y;
            yield return new WaitForSecondsRealtime(0.36f);
            Assert.Greater(bond.localScale.y, initialLength, "Connector grows into place.");
            Capture("joined", Model(_a).Centroid());
            Assert.IsNull(ActiveVoice, "Effect and voice return to the pool.");
            Assert.IsFalse(Model(_a).HeldIndicator.enabled);
        }

        [UnityTest]
        public IEnumerator TrackingLoss_AndCancelledSelection_NeverJoinOrPlaySuccess()
        {
            yield return Approach();
            _tracking.Lose();
            Release(Model(_a).Grab);
            yield return null;
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.IsFalse(Ghost.gameObject.activeSelf);
            Assert.IsNull(ActiveVoice);
            yield return Approach();
            Release(Model(_a).Grab, cancel: true);
            yield return null;
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.IsFalse(Ghost.gameObject.activeSelf);
            Assert.IsNull(ActiveVoice);
        }

        IEnumerator DockBondedModel()
        {
            _workspace.SetPose(_a, new Vector3(-0.03f, 0.3f, 0));
            _workspace.SetPose(_b, new Vector3(0.03f, 0.3f, 0));
            Assert.IsTrue(_editor.Apply(new GraphCommand.AddBond(_a, _b), _editor.Current.Revision).Ok);
            yield return null;
            yield return null;
            var model = Model(_a);
            Select(model.Grab);
            yield return null;
            _hand.transform.position += _root.transform.TransformPoint(new Vector3(0, 0.1f, -0.12f)) - model.Centroid();
            yield return null;
            yield return null;
            Release(model.Grab);
            yield return null;
            yield return null;
            Assert.IsTrue(_workspace.HasDocked);
        }

        IEnumerator HoldWithTwoHands()
        {
            _workspace.SetPose(_a, new Vector3(-0.06f, 0.3f, 0));
            _workspace.SetPose(_b, new Vector3(0.06f, 0.3f, 0));
            Assert.IsTrue(_editor.Apply(new GraphCommand.AddBond(_a, _b), _editor.Current.Revision).Ok);
            yield return null;
            yield return null;
            var model = Model(_a);
            var anchor = Atom(_a);
            var pulled = Atom(_b);
            model.Grab.interactionManager = _manager;
            model.Grab.attachEaseInTime = 0;
            _hand.transform.position = anchor.transform.position;
            _hand.Target = model.Grab;
            _hand.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)_hand, model.Grab);
            yield return null;
            var otherObject = new GameObject("Second hand");
            otherObject.transform.SetParent(_root.transform);
            var other = otherObject.AddComponent<FeedbackTestInteractor>();
            _other = other;
            other.interactionManager = _manager;
            other.transform.position = pulled.transform.position;
            other.Target = model.Grab;
            other.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)other, model.Grab);
            yield return null;
            Assert.That(model.Grab.interactorsSelecting.Count, Is.EqualTo(2));
            Assert.AreSame(anchor, model.HeldAtom, "First pinch anchors oxygen.");
            Assert.IsTrue(model.PullIndicator.enabled, "Second pinch must arm a fragment pull; hand=" + other.transform.position
                + " atom=" + pulled.transform.position);
        }

        [UnityTest]
        public IEnumerator TwoHands_PullsFragmentWithoutScaling_RetreatsAndBreaksOnRelease()
        {
            yield return HoldWithTwoHands();
            var model = Model(_a);
            var anchor = Atom(_a);
            var other = _other;
            var start = other.transform.position;
            var fixedPosition = anchor.transform.position;
            var scale = model.transform.localScale;
            other.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Assert.That(_gate.Active?.Kind, Is.EqualTo(PreviewKind.Detach));
            Assert.Less(Vector3.Distance(anchor.transform.position, fixedPosition), 0.002f);
            Assert.AreEqual(scale, model.transform.localScale, "Two hands must not scale the molecule.");
            Assert.IsTrue(model.HeldIndicator.enabled);
            Assert.IsTrue(model.PullIndicator.enabled);
            Capture("two-hand-stretch", model.Centroid());
            other.transform.position = start;
            yield return null;
            yield return null;
            Assert.IsNull(_gate.Active, "Retreat cancels the cut.");
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
            other.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            other.Selecting = false;
            other.Target = null;
            _manager.SelectExit((IXRSelectInteractor)other, model.Grab);
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.AreEqual("Bond pop", ActiveVoice.clip.name);
            yield return null;
            Assert.AreEqual(2, _workspace.Models.Count());
            Assert.IsTrue(Model(_a).IsHeld, "The anchoring hand keeps its fragment after the split.");
            _hand.Target = Model(_a).Grab;
            yield return null;
            Assert.Less(Vector3.Distance(Atom(_a).transform.position, fixedPosition), 0.002f);
        }

        [UnityTest]
        public IEnumerator TwoHands_AnchorReleaseCancelsWithoutCutting()
        {
            yield return HoldWithTwoHands();
            _other.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Assert.That(_gate.Active?.Kind, Is.EqualTo(PreviewKind.Detach));
            Release(Model(_a).Grab);
            Assert.IsNull(_gate.Active);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
            Assert.IsNull(ActiveVoice);
            _other.Selecting = false;
            _other.Target = null;
            _manager.SelectExit((IXRSelectInteractor)_other, Model(_a).Grab);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [UnityTest]
        public IEnumerator TwoHands_TrackingLossCancelsAndRequiresFreshSelection()
        {
            yield return HoldWithTwoHands();
            _other.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Assert.That(_gate.Active?.Kind, Is.EqualTo(PreviewKind.Detach));
            _tracking.Lose();
            yield return null;
            yield return null;
            Assert.IsNull(_gate.Active);
            Assert.IsFalse(Model(_a).HeldIndicator.enabled);
            Assert.IsFalse(Model(_a).PullIndicator.enabled);
            _other.Selecting = false;
            _other.Target = null;
            _manager.SelectExit((IXRSelectInteractor)_other, Model(_a).Grab);
            Release(Model(_a).Grab);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
            Assert.IsNull(ActiveVoice);
        }

        [UnityTest]
        public IEnumerator ReferenceStyle_WaterHasGlossyAtoms_BlueThinBonds_AndCompactLabel()
        {
            var second = _editor.Apply(new GraphCommand.AddAtom(Element.H), _editor.Current.Revision).CreatedIds[0];
            _workspace.SetPose(_a, new Vector3(0, 0.3f, 0));
            _workspace.SetPose(_b, new Vector3(-0.07f, 0.26f, 0));
            _workspace.SetPose(second, new Vector3(0.07f, 0.26f, 0));
            _editor.Apply(new GraphCommand.AddBond(_a, _b), _editor.Current.Revision);
            _editor.Apply(new GraphCommand.AddBond(_a, second), _editor.Current.Revision);
            yield return new WaitForSecondsRealtime(0.6f);
            var model = Model(_a);
            Assert.That(model.NameTag.text, Is.EqualTo("Dihydrogen Oxide · H2O"));
            Assert.IsTrue(model.NameTag.gameObject.activeSelf);
            Assert.That(Atom(_a).GetComponent<Renderer>().sharedMaterial.shader.name, Is.EqualTo("DrMole/MoleculeSurface"));
            Assert.IsTrue(Atom(_a).GetComponent<Renderer>().sharedMaterial.shader.isSupported);
            Assert.IsFalse(Atom(_a).transform.Find("Symbol").gameObject.activeSelf,
                "Idle spheres stay clear when model labels provide identification.");
            Capture("water-reference-style", model.Centroid());
        }

        [UnityTest]
        public IEnumerator Pull_TurnsConnectorRed_RetreatCancels_CommitPops()
        {
            yield return DockBondedModel();
            var atom = Atom(_b);
            Select(atom.PullHandle);
            _hand.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Assert.That(_gate.Active?.Kind, Is.EqualTo(PreviewKind.Detach));
            var connector = _workspace.transform.Find("Model/Bond " + _editor.Current.Bonds[0].Id + "/Part 0").GetComponent<Renderer>();
            Assert.AreSame(_feedback.StretchedMaterial, connector.sharedMaterial);
            Capture("stretched-red", Model(_a).Centroid());
            Assert.IsTrue(Model(_b).HeldIndicator.enabled);
            Assert.IsNull(ActiveVoice);
            _hand.transform.position -= Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Assert.IsNull(_gate.Active, "Retreat cancels without changing chemistry.");
            Assert.AreSame(_theme.Connection, connector.sharedMaterial);
            Assert.That(_editor.Current.Bonds.Count, Is.EqualTo(1));
            _hand.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Release(atom.PullHandle);
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.That(ActiveVoice.clip.name, Is.EqualTo("Bond pop"));
            var half = ActiveVoice.transform.Find("Connector left");
            float initialLength = half.localScale.y;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.Less(half.localScale.y, initialLength, "Broken connector recoils and shrinks.");
            Capture("connector-pop", ActiveVoice.transform.position);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsNull(ActiveVoice);
        }

        [UnityTest]
        public IEnumerator Pull_PastTheRedZoneSnapsWhileStillHeld()
        {
            yield return DockBondedModel();
            var atom = Atom(_b);
            Select(atom.PullHandle);
            _hand.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            Assert.That(_gate.Active?.Kind, Is.EqualTo(PreviewKind.Detach));
            Assert.That(_editor.Current.Bonds.Count, Is.EqualTo(1), "Inside the red zone the cut still waits for the release.");
            _hand.transform.position += Vector3.right * (LabMetrics.DetachSnapDistance - 0.08f + 0.02f);
            yield return null;
            Assert.IsEmpty(_editor.Current.Bonds, "Past the red zone the bond breaks while the pinch is held.");
            Assert.That(ActiveVoice.clip.name, Is.EqualTo("Bond pop"));
            yield return null;
            yield return null;
            Assert.AreEqual(2, _workspace.Models.Count());
            Assert.IsTrue(Model(_b).IsHeld, "The pulling hand carries the freed atom.");
            Assert.IsFalse(Model(_b).Docked);
            Assert.IsTrue(Model(_a).Docked, "The rest of the model stays on the cradle.");
            _hand.Target = Model(_b).Grab;
            yield return null;
            Release(Model(_b).Grab);
            yield return null;
            Assert.IsEmpty(_editor.Current.Bonds, "Letting go afterwards changes nothing more.");
        }

        [UnityTest]
        public IEnumerator TwoHands_PastTheRedZoneSnapsAndEachHandKeepsItsPiece()
        {
            yield return HoldWithTwoHands();
            _other.transform.position += Vector3.right * (LabMetrics.DetachSnapDistance + 0.02f);
            yield return null;
            yield return null;
            Assert.IsEmpty(_editor.Current.Bonds, "Pulled past the red zone, the cut happens without a release.");
            yield return null;
            yield return null;
            Assert.AreEqual(2, _workspace.Models.Count());
            Assert.IsTrue(Model(_a).IsHeld, "The anchoring hand keeps its fragment.");
            Assert.IsTrue(Model(_b).IsHeld, "The pulling hand keeps the freed fragment.");
            Assert.AreNotSame(Model(_a), Model(_b));
        }

        void Capture(string name, Vector3 center)
        {
            var camera = _root.GetComponentInChildren<Camera>();
            camera.transform.position = center + new Vector3(0, 0.08f, -0.5f);
            camera.transform.LookAt(center);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.045f, 0.07f);
            camera.fieldOfView = 40f;
            var target = RenderTexture.GetTemporary(960, 640, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(960, 640, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
                image.Apply();
                var directory = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,
                    "../artifacts/tests/molecule-feedback"));
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }

        [UnityTest]
        public IEnumerator RecenterWhileHeld_CannotRearmUntilFreshSelection()
        {
            yield return Approach();
            _gate.InvalidateSpace();
            yield return null;
            yield return null;
            Assert.IsNull(_gate.Active);
            Assert.IsFalse(Ghost.gameObject.activeSelf);
            Release(Model(_a).Grab);
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.IsNull(ActiveVoice);
        }

        [UnityTest]
        public IEnumerator LeavingJoinRange_ClearsPreview_AndEffectsStayBounded()
        {
            yield return Approach();
            _hand.transform.position += Vector3.left * 0.25f;
            yield return null;
            yield return null;
            Assert.IsFalse(Ghost.gameObject.activeSelf);
            Release(Model(_a).Grab);
            Assert.IsEmpty(_editor.Current.Bonds);
            for (int i = 0; i < 12; i++) _feedback.PlayBreak(Vector3.zero, Vector3.right * 0.1f);
            Assert.AreEqual(4, _feedback.GetComponentsInChildren<AudioSource>().Length);
            _feedback.Clear();
            Assert.IsNull(ActiveVoice);
        }

        [UnityTest]
        public IEnumerator StaleDetach_DoesNotPopOrLeavePendingFragmentPoses()
        {
            yield return DockBondedModel();
            var atom = Atom(_b);
            Select(atom.PullHandle);
            _hand.transform.position += Vector3.right * 0.08f;
            yield return null;
            yield return null;
            var rest = _workspace.FramePose(_a);
            _editor.Apply(new GraphCommand.AddAtom(Element.H), _editor.Current.Revision);
            Release(atom.PullHandle); // stale between Update and the select-exit callback
            Assert.That(_editor.Current.Bonds.Count, Is.EqualTo(1));
            Assert.IsNull(ActiveVoice);
            Assert.That(Vector3.Distance(rest, _workspace.FramePose(_a)), Is.LessThan(0.001f));
        }
    }
}
