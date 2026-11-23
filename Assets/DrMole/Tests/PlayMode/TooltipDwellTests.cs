using System.Collections;
using DrMole.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Actual XRI hover registration and Unity lifecycle. The Toolkit integration
    // tests separately exercise this component on the shipped inventory grid.
    public class TooltipDwellTests
    {
        const float ShortDwell = .5f;
        GameObject _root;
        XRInteractionManager _manager;
        FeedbackTestInteractor _first, _second;
        XRSimpleInteractable _target;
        Tooltip _tip;
        float _textScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _textScale = Shapes.TextScale;
            _root = new GameObject("Tooltip dwell test");
            _manager = _root.AddComponent<XRInteractionManager>();
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "Continuous tooltip target";
            target.transform.SetParent(_root.transform);
            target.transform.localScale = Vector3.one * .1f;
            _tip = Tooltip.Add(target, "A tool and its current state.").HoverOnly().Dwell(ShortDwell);
            _target = target.GetComponent<XRSimpleInteractable>();
            _target.interactionManager = _manager;
            _first = Hand("First pointer");
            _second = Hand("Second pointer");
            yield return null;
        }

        FeedbackTestInteractor Hand(string name)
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
            Object.Destroy(_root);
            Shapes.TextScale = _textScale;
            yield return null;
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

        Transform Card => GameObject.Find("Tooltip " + _target.name)?.transform;

        [UnityTest]
        public IEnumerator TwoSecondDwellShowsOnlyDuringContinuousHover()
        {
            _tip.Dwell(2f);
            Hover(_first);
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.IsFalse(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.IsTrue(_tip.IsVisible);
            Leave(_first);
            Assert.IsFalse(_tip.IsVisible, "A completed dwell tooltip hides on the last actual hover exit.");
        }

        [UnityTest]
        public IEnumerator ExitBeforeDeadlineCannotFinishDuringTheOldHideGrace()
        {
            Hover(_first);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.IsFalse(_tip.IsVisible);
            Leave(_first);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.IsFalse(_tip.IsVisible, "The tooltip must not appear after its pointer has left.");
            Hover(_first);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsFalse(_tip.IsVisible, "Time before the interruption must not count toward the next dwell.");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator SameFrameExitAndReenterStartsAFreshDwell()
        {
            Hover(_first);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(_tip.IsVisible);
            Leave(_first);
            Hover(_first);
            Assert.IsFalse(_tip.IsVisible, "Actual XRI exits reset the dwell even without an Update between events.");
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsFalse(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator AnotherHoveringPointerKeepsTheTooltipVisible()
        {
            Hover(_first);
            Hover(_second);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(_tip.IsVisible);
            Leave(_first);
            yield return null;
            Assert.IsTrue(_tip.IsVisible, "One pointer still continuously hovers this target.");
            Leave(_second);
            Assert.IsFalse(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator DisableAndReopenDoNotReuseThePreviousDwell()
        {
            Hover(_first);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(_tip.IsVisible);
            _target.gameObject.SetActive(false);
            _first.Target = null;
            Assert.IsFalse(_tip.IsVisible);
            yield return null;
            _target.gameObject.SetActive(true);
            Hover(_first);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsFalse(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator FocusLossAndPauseHideAndRestartTheDwell()
        {
            Hover(_first);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(_tip.IsVisible);
            foreach (string message in new[] { "OnApplicationFocus", "OnApplicationPause" })
            {
                bool interruptedValue = message == "OnApplicationPause";
                _tip.SendMessage(message, interruptedValue, SendMessageOptions.RequireReceiver);
                Assert.IsFalse(_tip.IsVisible);
                yield return new WaitForSecondsRealtime(.6f);
                Assert.IsFalse(_tip.IsVisible, "Stale XRI hover lists cannot show a tooltip while suspended.");
                _tip.SendMessage(message, !interruptedValue, SendMessageOptions.RequireReceiver);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.IsFalse(_tip.IsVisible, "Returning to the app requires a fresh dwell.");
                yield return new WaitForSecondsRealtime(.4f);
                Assert.IsTrue(_tip.IsVisible);
            }
        }

        [UnityTest]
        public IEnumerator PointedTextChangeAndEmptyGapEachRestartTheDwell()
        {
            string pointedText = "First tool";
            Tooltip.AddAt(_target.gameObject, _ => pointedText).HoverOnly().Dwell(ShortDwell);
            Hover(_first);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(_tip.IsVisible);
            pointedText = "Second tool";
            yield return null;
            Assert.IsFalse(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreEqual(pointedText, Card.Find("Text").GetComponent<TextMeshPro>().text);
            pointedText = null;
            yield return null;
            Assert.IsFalse(_tip.IsVisible);
            pointedText = "Second tool";
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsFalse(_tip.IsVisible, "An empty cell interrupts dwell even when the same text returns.");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator ImmediateTooltipKeepsItsExistingExitGrace()
        {
            _tip.Dwell(0f);
            Hover(_first);
            yield return null;
            Assert.IsTrue(_tip.IsVisible);
            Leave(_first);
            Assert.IsTrue(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.IsTrue(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.IsFalse(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator FlashStillOverridesDwellAndSurvivesHoverExit()
        {
            _tip.Dwell(2f);
            Hover(_first);
            _tip.Flash("Tool returned.");
            yield return null;
            Assert.IsTrue(_tip.IsVisible);
            Assert.AreEqual("Tool returned.", Card.Find("Text").GetComponent<TextMeshPro>().text);
            Leave(_first);
            Assert.IsTrue(_tip.IsVisible, "Explicit action feedback is independent of hover.");
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsTrue(_tip.IsVisible);
            yield return new WaitForSecondsRealtime(2.4f);
            Assert.IsFalse(_tip.IsVisible);
        }

        [UnityTest]
        public IEnumerator ChangingTextSizeRefitsTheVisibleCardWithoutChangingItsText()
        {
            _tip.Dwell(0f);
            Hover(_first);
            yield return null;
            Assert.IsTrue(_tip.IsVisible);
            float height = Card.Find("Back").localScale.y;
            var label = Card.Find("Text").GetComponent<TextMeshPro>();
            float fontSize = label.fontSize;
            Shapes.TextScale = _textScale * 1.5f;
            yield return null;
            Assert.AreEqual(fontSize * 1.5f, label.fontSize, .00001f);
            Assert.Greater(Card.Find("Back").localScale.y, height, "Large text needs a backing sized to the new font.");
        }
    }
}
