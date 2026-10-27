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
        FeedbackTestInteractor _hand;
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
            Assert.AreSame(_theme.bond, connector.sharedMaterial);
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
