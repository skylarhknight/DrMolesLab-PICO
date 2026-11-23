using System.Collections;
using System.Collections.Generic;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Exercise the runtime controller with real legacy Animation sampling. These
    // isolated checks do not substitute for imported-art or headset validation.
    public class DrMoleCharacterTests
    {
        GameObject _root;
        Transform _head, _props, _viewer;
        Animation _animation;
        DrMoleCharacter _character;
        readonly List<AnimationClip> _clips = new List<AnimationClip>();
        bool _savedReduced;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savedReduced = LabMotion.Reduced;
            LabMotion.Reduced = false;
            _root = new GameObject("Dr Mole character test");
            _head = new GameObject("Head").transform;
            _head.SetParent(_root.transform, false);
            _props = new GameObject("Props").transform;
            _props.SetParent(_root.transform, false);
            _viewer = new GameObject("Viewer").transform;
            _viewer.SetParent(_root.transform, false);
            _viewer.localPosition = new Vector3(.2f, .1f, 1f);
            _animation = _root.AddComponent<Animation>();
            _animation.playAutomatically = false;
            _animation.cullingType = AnimationCullingType.AlwaysAnimate;
            AddClip("Idle", 1f);
            AddClip("Talk", 1f);
            AddClip("Idle_PawDrum", 1f);
            AddClip("Idle_LookAround", 1f);
            AddClip("Chemistry", 2f, props: true);
            AddClip("Wave", 1f);
            AddClip("Approve", 1f);
            AddClip("Disapprove", 1f);
            _animation.clip = _animation.GetClip("Idle");
            _character = _root.AddComponent<DrMoleCharacter>();
            _character.Configure(null, _animation, _head, _viewer);
            yield return null;
        }

        void AddClip(string name, float length, bool props = false)
        {
            var clip = new AnimationClip { name = name, legacy = true, frameRate = 24f };
            clip.SetCurve("Head", typeof(Transform), "localPosition.x",
                new AnimationCurve(new Keyframe(0, 0), new Keyframe(length * .5f, name == "Idle" ? 0 : .02f), new Keyframe(length, 0)));
            foreach (string axis in new[] { "x", "y", "z", "w" })
            {
                float value = axis == "w" ? 1f : 0f;
                clip.SetCurve("Head", typeof(Transform), "localRotation." + axis,
                    AnimationCurve.Constant(0, length, value));
            }
            foreach (string axis in new[] { "x", "y", "z" })
                clip.SetCurve("Props", typeof(Transform), "localScale." + axis,
                    new AnimationCurve(new Keyframe(0, 0), new Keyframe(length * .5f, props ? 1f : 0), new Keyframe(length, 0)));
            _animation.AddClip(clip, name);
            _clips.Add(clip);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            foreach (var clip in _clips) Object.Destroy(clip);
            _clips.Clear();
            LabMotion.Reduced = _savedReduced;
            yield return null;
        }

        [Test]
        public void ExplicitGestureFinishesAtIdleAndHidesChemistryProps()
        {
            _character.SetAttention(true);
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(1f);
            Assert.AreEqual("Chemistry", _character.CurrentClip);
            Assert.IsTrue(_character.IsPerforming);
            Assert.Greater(_props.localScale.x, .8f, "The real legacy clip exposes the prop during the gesture.");
            _character.Advance(2f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.IsFalse(_character.IsPerforming);
            Assert.Less(_props.localScale.sqrMagnitude, 1e-6f, "Returning to idle must reset prop visibility.");
        }

        [Test]
        public void TalkLoopsWhileTheLineIsSpokenAndKeepsFacingTheViewer()
        {
            _character.SpeakLine("Look at this atom.");
            _character.Advance(2.5f);
            Assert.AreEqual("Talk", _character.CurrentClip);
            Assert.AreEqual(.02f, _head.localPosition.x, 1e-4f, "Sample the middle of the third loop.");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, _head.rotation), 5f);
            _character.SpeakLine("现在看看这个原子。");
            Assert.AreEqual(2.5f, _character.ClipTime, 1e-4f, "A continuing line keeps the current pose.");
            _character.Advance(30f);
            Assert.AreEqual("Talk", _character.CurrentClip, "Only speech completion may end a long line.");
            _character.StopTalking();
            _character.Advance(.31f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.AreEqual(0f, _head.localPosition.x, 1e-4f);
        }

        [Test]
        public void ExplicitGesturesTakePriorityAndOnlyResumeLiveSpeech()
        {
            _character.SpeakLine("There goes the experiment!");
            Assert.IsTrue(_character.PlayGesture("Chemistry"), "An action can start in the first speech frame.");
            _character.Advance(1f);
            _character.SpeakLine("Watch those flasks.");
            Assert.AreEqual("Chemistry", _character.CurrentClip);
            Assert.Greater(_props.localScale.x, .8f);
            _character.StopTalking();
            _character.Advance(1.1f);
            Assert.AreEqual("Idle", _character.CurrentClip, "An already finished line must not start after the reaction.");
            _character.Advance(.31f);
            Assert.IsTrue(_character.PlayGesture("Wave"));
            _character.SpeakLine("Hello!");
            _character.Advance(1.1f);
            Assert.AreEqual("Talk", _character.CurrentClip, "A still-speaking guide resumes after the gesture.");
        }

        [Test]
        public void SpeechStopsOnReducedMotionOrStowAndFreshLinesCanUseAnOlderPrefab()
        {
            _character.SpeakLine("Look at this atom.");
            LabMotion.Reduced = true;
            _character.Advance(.01f);
            _character.SpeakLine("Quiet lab.");
            Assert.AreEqual("Idle", _character.CurrentClip);
            LabMotion.Reduced = false;
            _character.Advance(.01f);
            _character.SpeakLine("Welcome back.");
            Assert.AreEqual("Talk", _character.CurrentClip);
            _root.SetActive(false);
            _root.SetActive(true);
            Assert.AreEqual("Idle", _character.CurrentClip);
            _animation.RemoveClip("Talk");
            _character.Configure(null, _animation, _head, _viewer);
            _character.SpeakLine("An older rig can still display this line.");
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.IsTrue(_character.PlayGesture("Wave"));
        }

        [Test]
        public void AttentionSuppressesNewVariantsButDoesNotInterruptAnActiveGesture()
        {
            _character.SetAttention(true);
            for (int i = 0; i < 200; i++) _character.Advance(.1f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(.5f);
            _character.SetAttention(true);
            Assert.AreEqual("Chemistry", _character.CurrentClip);
            _character.Advance(3f);
            for (int i = 0; i < 200; i++) _character.Advance(.1f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.IsFalse(_character.IsPerforming);
        }

        [Test]
        public void ReducedMotionImmediatelyReturnsToStaticIdleAndSuppressesNewPerformances()
        {
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(1f);
            Assert.Greater(_props.localScale.x, .8f);
            LabMotion.Reduced = true;
            _character.Advance(.02f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.IsFalse(_character.IsPerforming);
            Assert.Less(_props.localScale.sqrMagnitude, 1e-6f);
            var rotation = _head.localRotation;
            var position = _head.localPosition;
            _viewer.localPosition = new Vector3(-.8f, .4f, -.6f);
            for (int i = 0; i < 200; i++) _character.Advance(.1f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.Less(Quaternion.Angle(rotation, _head.localRotation), .001f);
            Assert.Less(Vector3.Distance(position, _head.localPosition), 1e-6f);
        }

        [Test]
        public void UnknownGestureCannotReplaceOrResetTheCurrentPerformance()
        {
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(.5f);
            Assert.IsFalse(_character.PlayGesture("NotAnAuthoredClip"));
            Assert.AreEqual("Chemistry", _character.CurrentClip);
            Assert.IsTrue(_character.IsPerforming);
        }

        [Test]
        public void FocusAndPauseInterruptionsResetTransientPropsWithoutMovingTheToolRoot()
        {
            _root.transform.SetPositionAndRotation(new Vector3(1, 2, 3), Quaternion.Euler(0, 33f, 0));
            var position = _root.transform.position;
            var rotation = _root.transform.rotation;
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(1f);
            _root.SendMessage("OnApplicationFocus", false, SendMessageOptions.RequireReceiver);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.Less(_props.localScale.sqrMagnitude, 1e-6f);
            _root.SendMessage("OnApplicationFocus", true, SendMessageOptions.RequireReceiver);
            _character.Advance(1.6f);
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(1f);
            _root.SendMessage("OnApplicationPause", true, SendMessageOptions.RequireReceiver);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.Less(_props.localScale.sqrMagnitude, 1e-6f);
            Assert.Less(Vector3.Distance(position, _root.transform.position), 1e-6f);
            Assert.Less(Quaternion.Angle(rotation, _root.transform.rotation), .001f);
        }

        [Test]
        public void LogicalSuspensionResetsPropsAndCannotOverrideApplicationPause()
        {
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _character.Advance(1f);
            Assert.Greater(_props.localScale.x, .8f);
            _character.SetSuspended(true);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.Less(_props.localScale.sqrMagnitude, 1e-6f);
            _character.Advance(30f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.AreEqual(0f, _character.ClipTime);
            Assert.IsFalse(_character.PlayGesture("Chemistry"));
            _character.SetSuspended(false);
            Assert.IsTrue(_character.PlayGesture("Chemistry"));
            _root.SendMessage("OnApplicationPause", true, SendMessageOptions.RequireReceiver);
            _character.SetSuspended(true);
            _character.SetSuspended(false);
            _character.Advance(30f);
            Assert.AreEqual("Idle", _character.CurrentClip);
            Assert.AreEqual(0f, _character.ClipTime);
            Assert.IsFalse(_character.PlayGesture("Chemistry"), "A logical resume cannot clear an OS pause.");
        }

        [Test]
        public void IdleSchedulerUsesAuthoredVariationsAndPeriodicallyPerformsChemistry()
        {
            _character.SetAttention(false);
            var seen = new HashSet<string>();
            for (int i = 0; i < 1200; i++)
            {
                _character.Advance(.1f);
                seen.Add(_character.CurrentClip);
            }
            CollectionAssert.IsSubsetOf(new[] { "Idle", "Idle_PawDrum", "Idle_LookAround", "Chemistry" }, seen);
        }

        [Test]
        public void HeadAttentionRemainsBoundedAndDoesNotAccumulateAcrossSamples()
        {
            _character.SetAttention(true);
            _viewer.localPosition = new Vector3(2f, 1f, 1f);
            for (int i = 0; i < 200; i++) _character.Advance(.05f);
            float angle = Quaternion.Angle(Quaternion.identity, _head.localRotation);
            Assert.Greater(angle, 10f, "The idle head visibly attends to a nearby viewer.");
            Assert.Less(angle, 25f, "The additive look stays within its authored yaw/pitch limits.");
            var settled = _head.localRotation;
            for (int i = 0; i < 200; i++) _character.Advance(.05f);
            Assert.Less(Quaternion.Angle(settled, _head.localRotation), .01f,
                "Sampling a fresh authored pose prevents cumulative rotation drift.");
            Assert.Less(Quaternion.Angle(Quaternion.identity, _root.transform.rotation), .001f);
        }
    }
}
