using System.Collections;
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
    // Exercise real XRI callbacks against the shipped bubble prefab, including interruption of
    // its delayed action. These checks do not claim headset poke comfort or stereo validation.
    public class BubbleMenuInteractionTests
    {
        GameObject _root;
        XRInteractionManager _manager;
        FeedbackTestInteractor _first, _second;
        BubbleButton _button;
        XRSimpleInteractable _target;
        bool _wasReduced;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _wasReduced = LabMotion.Reduced;
            LabMotion.Reduced = false;
            _root = new GameObject("Bubble interaction test");
            _manager = _root.AddComponent<XRInteractionManager>();
            _button = BubbleButton.Create("Test home bubble", _root.transform, Vector3.zero, "Go home", "Home");
            _target = _button.GetComponent<XRSimpleInteractable>();
            _target.interactionManager = _manager;
            _first = MakeHand("First hand");
            _second = MakeHand("Second hand");
            yield return null;
        }

        FeedbackTestInteractor MakeHand(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform);
            var hand = go.AddComponent<FeedbackTestInteractor>();
            hand.interactionManager = _manager;
            return hand;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _first.Target = _second.Target = null;
            _first.Selecting = _second.Selecting = false;
            Object.Destroy(_root);
            LabMotion.Reduced = _wasReduced;
            yield return null;
        }

        // Menu bubbles take a select only after they have been shown for a moment and hovered briefly.
        IEnumerator Armed()
        {
            yield return new WaitForSecondsRealtime(BubbleButton.ShowGrace);
            Hover(_first);
            yield return new WaitForSecondsRealtime(BubbleButton.ArmSeconds + 0.02f);
        }

        void Hover(FeedbackTestInteractor hand)
        {
            hand.Target = _target;
            _manager.HoverEnter((IXRHoverInteractor)hand, (IXRHoverInteractable)_target);
        }

        void Leave(FeedbackTestInteractor hand)
        {
            hand.Target = null;
            _manager.HoverExit((IXRHoverInteractor)hand, (IXRHoverInteractable)_target);
        }

        void Select(FeedbackTestInteractor hand)
        {
            hand.Target = _target;
            hand.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)_target);
            hand.Target = null;
            hand.Selecting = false;
        }

        static bool TooltipShown()
        {
            var tooltip = GameObject.Find("Tooltip Test home bubble");
            return tooltip != null && tooltip.activeInHierarchy;
        }

        [UnityTest]
        public IEnumerator HoverRequiresHalfASecondOfContinuousHoverAndSurvivesOneOfTwoHandsLeaving()
        {
            Hover(_first);
            Hover(_second);
            _button.Visual.Advance(0.4f);
            yield return null;
            Assert.IsFalse(TooltipShown(), "A bubble tooltip must wait for a full continuous hover.");
            _button.Visual.Advance(0.2f);
            yield return null;
            Assert.IsTrue(TooltipShown());
            Leave(_first);
            Assert.AreEqual(BubbleVisual.VisualState.Hover, _button.Visual.State);
            Assert.Greater(_button.Visual.HoverSeconds, Tooltip.HoverDwell);
            yield return null;
            Assert.IsTrue(TooltipShown(), "The other hand is still hovering.");
            Leave(_second);
            Assert.AreEqual(0f, _button.Visual.HoverSeconds);
            yield return null;
            Assert.IsFalse(TooltipShown());
            Hover(_first);
            _button.Visual.Advance(0.3f);
            yield return null;
            Assert.IsFalse(TooltipShown(), "Tooltip hide grace must not preserve the previous dwell.");
            _button.Visual.Advance(0.3f);
            yield return null;
            Assert.IsTrue(TooltipShown());
        }

        [UnityTest]
        public IEnumerator SelectionLocksInputAndDeliversActionOnceAfterPop()
        {
            int actions = 0;
            _button.Pressed += () => actions++;
            yield return Armed();
            Select(_first);
            Assert.IsTrue(_button.IsPressing);
            Assert.AreEqual(BubbleVisual.VisualState.Pop, _button.Visual.State);
            Assert.IsFalse(_target.enabled);
            Assert.IsFalse(_button.GetComponent<Collider>().enabled);
            _button.Press();
            Assert.AreEqual(0, actions, "The menu action must wait until the pop is visible.");
            _button.Visual.Advance(0.4f);
            yield return null;
            Assert.AreEqual(1, actions);
            _button.Press();
            yield return null;
            Assert.AreEqual(1, actions, "A popped target cannot activate again.");
        }

        [UnityTest]
        public IEnumerator DisableDuringPopCancelsActionAndReenableHasOneFreshListener()
        {
            int actions = 0;
            _button.Pressed += () => actions++;
            yield return Armed();
            Select(_first);
            _button.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0, actions, "Closing a menu or losing focus must cancel its delayed action.");
            _button.gameObject.SetActive(true);
            Assert.IsFalse(_button.IsPressing);
            Assert.AreEqual(BubbleVisual.VisualState.Idle, _button.Visual.State);
            Assert.AreEqual(0f, _button.Visual.HoverSeconds);
            Assert.IsTrue(_target.enabled);
            yield return Armed();
            Select(_first);
            _button.Visual.Advance(0.4f);
            yield return null;
            Assert.AreEqual(1, actions, "Reenable must neither replay a cancelled action nor duplicate listeners.");
        }

        [UnityTest]
        public IEnumerator BenchFallbackKeepsWholeBubbleRingInFrontOfItsSupportingPanel()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                var viewer = new GameObject("Menu fallback viewer");
                viewer.transform.SetParent(_root.transform);
                viewer.tag = "MainCamera";
                camera = viewer.AddComponent<Camera>();
            }
            var theme = ScriptableObject.CreateInstance<LabTheme>();
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            theme.button = theme.hover = material;
            try
            {
                var ctx = new LabContext(null, null, null, null, null, null, theme, _root.transform);
                var menu = HandMenu.Create(ctx);
                foreach (var label in new[] { "Home", "Toolkit", "Experiments", "Hint", "Undo", "Redo", "Reset", "Swap hands" })
                    menu.Add(label, () => { });
                var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                var panelPosition = camera.transform.position + forward * 0.6f - Vector3.up * 0.3f;
                menu.AddToggle(_root.transform, panelPosition);
                var toggle = _root.GetComponentInChildren<PokeButton>();
                toggle.Press();
                yield return null;
                yield return null;
                Assert.IsTrue(menu.IsOpen);
                var towardViewer = -forward;
                foreach (var bubble in menu.GetComponentsInChildren<BubbleButton>())
                {
                    float centreClearance = Vector3.Dot(bubble.transform.position - panelPosition, towardViewer);
                    float expandedRadius = bubble.GetComponent<SphereCollider>().radius * 1.15f;
                    Assert.Greater(centreClearance - expandedRadius, 0.05f,
                        "Even the far side of a hovered bubble must clear the guide board's forward tilt.");
                }
            }
            finally
            {
                Object.Destroy(theme);
                Object.Destroy(material);
            }
        }

        // The hand menu's gesture is ignored while the menu hand holds a tool or molecule.
        [UnityTest]
        public IEnumerator MenuHandHolding_IsReportedPerHand()
        {
            var held = GameObject.CreatePrimitive(PrimitiveType.Cube);
            held.transform.SetParent(_root.transform);
            var grab = held.AddComponent<XRGrabInteractable>();
            grab.interactionManager = _manager;
            _first.handedness = InteractorHandedness.Left;
            _second.handedness = InteractorHandedness.Right;
            // The interactor list is refreshed about once a second.
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.IsFalse(HandPoses.IsHolding(true));
            _first.Target = grab;
            _first.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)_first, (IXRSelectInteractable)grab);
            Assert.IsTrue(HandPoses.IsHolding(true), "The left hand holds the cube.");
            Assert.IsFalse(HandPoses.IsHolding(false), "The right hand is free.");
            _first.Selecting = false;
            _first.Target = null;
            _manager.SelectExit((IXRSelectInteractor)_first, (IXRSelectInteractable)grab);
            Assert.IsFalse(HandPoses.IsHolding(true));
        }
    }
}
