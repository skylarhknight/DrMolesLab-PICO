using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DrMole.Application;
using DrMole.Domain;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // Real world-space meshes/TMP/XRI callbacks in an isolated scene. No claims
    // about headset stereo, physical reach or device performance are made here.
    public class DrMoleSpeechTests
    {
        GameObject _root, _guide, _characterSentinel;
        Camera _camera;
        XRInteractionManager _manager;
        FeedbackTestInteractor _hand;
        LabTheme _theme;
        Material _material;
        DrMoleSpeechBubble _speech;
        PreviewGate _gate;
        Tracking _tracking;
        bool _savedReduced;
        float _savedTextScale, _savedCaptionScale, _savedVolume;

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
            var scene = SceneManager.CreateScene("Dr Mole speech " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(scene);
            if (previous.IsValid() && previous.isLoaded
                && (previous.name == "LabMain" || previous.name.StartsWith("Dr Mole speech ", StringComparison.Ordinal)))
                yield return SceneManager.UnloadSceneAsync(previous);

            _savedReduced = LabMotion.Reduced;
            _savedTextScale = Shapes.TextScale;
            _savedCaptionScale = Shapes.CaptionScale;
            _savedVolume = AudioListener.volume;
            LabMotion.Reduced = false;
            Shapes.TextScale = Shapes.CaptionScale = 1f;
            AudioListener.volume = 0f;
            _root = new GameObject("Speech test lab");
            _manager = _root.AddComponent<XRInteractionManager>();
            var cameraObject = new GameObject("Speech test viewer");
            cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.transform.position = new Vector3(0, .3f, -.8f);
            Assert.AreSame(_camera, Camera.main);
            _material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _theme = ScriptableObject.CreateInstance<LabTheme>();
            _theme.enamel = _theme.button = _theme.hover = _theme.trim = _material;
            _gate = new PreviewGate(new GraphEditor());
            _tracking = new Tracking();
            var context = new LabContext(null, null, _gate, null, null, _tracking, _theme, _root.transform);
            _guide = new GameObject("Guide Panel");
            _guide.transform.SetParent(_root.transform, false);
            _characterSentinel = new GameObject("Character remains present");
            _characterSentinel.transform.SetParent(_guide.transform, false);
            _speech = DrMoleSpeechBubble.Create(context, _guide.transform, "Content: source-verified");
            _speech.SetCaption("Take an atom from the periodic table.");
            var handObject = new GameObject("Speech test hand");
            handObject.transform.SetParent(_root.transform, false);
            _hand = handObject.AddComponent<FeedbackTestInteractor>();
            _hand.interactionManager = _manager;
            foreach (var button in new[] { _speech.CloseButton, _speech.TalkButton })
                button.GetComponent<XRSimpleInteractable>().interactionManager = _manager;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hand != null) { _hand.Target = null; _hand.Selecting = false; }
            Object.Destroy(_root);
            Object.Destroy(_theme);
            Object.Destroy(_material);
            LabMotion.Reduced = _savedReduced;
            Shapes.TextScale = _savedTextScale;
            Shapes.CaptionScale = _savedCaptionScale;
            AudioListener.volume = _savedVolume;
            yield return null;
        }

        void PressThroughXri(PokeButton button)
        {
            var target = button.GetComponent<XRSimpleInteractable>();
            Assert.IsNotNull(target);
            Assert.IsNotEmpty(target.colliders);
            _hand.Target = target;
            _hand.Selecting = true;
            _manager.SelectEnter((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
            _hand.Target = null;
            _hand.Selecting = false;
            if (target.isSelected)
                _manager.SelectExit((IXRSelectInteractor)_hand, (IXRSelectInteractable)target);
        }

        Transform[] Puffs => _guide.transform.Find("Speech smoke").GetComponentsInChildren<Transform>(true)
            .Where(transform => transform.name.StartsWith("Smoke puff ", StringComparison.Ordinal)).ToArray();

        [UnityTest]
        public IEnumerator FaceFollowsViewerAroundCarriedToolWithoutRollingOrRotatingCharacterRoot()
        {
            _guide.transform.SetPositionAndRotation(new Vector3(.2f, .1f, .3f), Quaternion.Euler(13f, 71f, 24f));
            var rootRotation = _guide.transform.rotation;
            var positions = new[] { new Vector3(-.8f, .4f, -.4f), new Vector3(.9f, .6f, -.1f), new Vector3(.1f, .7f, 1.1f) };
            foreach (var position in positions)
            {
                _camera.transform.SetPositionAndRotation(position, Quaternion.Euler(12f, 42f, 35f));
                yield return null;
                yield return null;
                var towardsViewer = (_camera.transform.position - _speech.Face.position).normalized;
                Assert.Greater(Vector3.Dot(-_speech.Face.forward, towardsViewer), .9999f);
                Assert.Less(Mathf.Abs(Vector3.Dot(_speech.Face.right, Vector3.up)), .0001f,
                    "World up keeps the caption unrolled despite a rolled head/tool.");
                Assert.Less(Quaternion.Angle(rootRotation, _guide.transform.rotation), .001f);
            }
        }

        [UnityTest]
        public IEnumerator RealXriCloseHidesOnlySpeechAndTalkReopensWithTheSameStatus()
        {
            _speech.SetStatus("Your work is saved. The lab is waiting for tracking.");
            PressThroughXri(_speech.CloseButton);
            yield return null;
            Assert.IsFalse(_speech.IsOpen);
            Assert.IsFalse(_speech.Face.gameObject.activeSelf);
            Assert.IsTrue(_guide.activeInHierarchy);
            Assert.IsTrue(_characterSentinel.activeInHierarchy);
            Assert.IsTrue(_speech.TalkButton.gameObject.activeInHierarchy);
            Assert.IsTrue(_speech.IsDispersing);
            Assert.AreEqual(DrMoleSpeechBubble.PuffCount, Puffs.Count(puff => puff.gameObject.activeSelf));
            PressThroughXri(_speech.TalkButton);
            yield return null;
            Assert.IsTrue(_speech.IsOpen);
            Assert.IsFalse(_speech.IsDispersing);
            Assert.AreEqual("Your work is saved. The lab is waiting for tracking.", _speech.Status.text);
            Assert.IsFalse(_speech.TalkButton.gameObject.activeSelf);
        }

        [Test]
        public void PollingCaptionsStayDismissedButAnExplicitObjectiveOrChangedNoticeReopens()
        {
            _speech.SetStatus("Saved status");
            _speech.Close();
            _speech.SetCaption("An expanded version of the same contextual hint.");
            _speech.SetStatus("Saved status");
            Assert.IsFalse(_speech.IsOpen, "Repeated state and routine hint polling respect dismissal.");
            _speech.SetCaption("A new objective", reopen: true);
            Assert.IsTrue(_speech.IsOpen);
            _speech.Close();
            _speech.SetStatus("A new tracking recovery notice");
            Assert.IsTrue(_speech.IsOpen, "A changed nonempty notice must be readable.");
            _speech.Close();
            _speech.SetStatus("");
            Assert.IsFalse(_speech.IsOpen, "Clearing a notice does not force the bubble open.");
        }

        [Test]
        public void SpokenLineRevealsRenderedGlyphsAndReadAllEndsTheVoice()
        {
            const string line = "<b>Oh!</b> An oxygen atom.";
            float savedVoice = LabAudio.Voice;
            try
            {
                AudioListener.volume = LabAudio.Voice = 1f;
                string spoken = null;
                _speech.SpeechChanged += text => spoken = text;
                _speech.Speak(line);
                Assert.IsTrue(_speech.IsSpeaking);
                Assert.AreEqual(0, _speech.Caption.maxVisibleCharacters);
                _speech.Advance(.035f);
                Assert.AreEqual("Oh! An oxygen atom.", spoken);
                Assert.AreEqual(2, _speech.Caption.maxVisibleCharacters);
                var voice = _guide.GetComponent<AudioSource>();
                Assert.IsNotNull(voice.clip);
                Assert.That(voice.clip.name, Does.StartWith("Dr. Mole vowel"));
                Assert.AreEqual(1f, voice.spatialBlend);
                Assert.AreEqual(line, _speech.Caption.text, "TMP lays out the complete line during reveal.");
                _guide.transform.Find("Face/Read whole caption").GetComponent<PokeButton>().Press();
                Assert.IsFalse(_speech.IsSpeaking);
                Assert.IsNull(spoken);
                Assert.IsFalse(voice.isPlaying);
                Assert.GreaterOrEqual(_speech.Caption.maxVisibleCharacters, _speech.Caption.textInfo.characterCount);
            }
            finally { LabAudio.Voice = savedVoice; }
        }

        [Test]
        public void QuietSandboxHidesEmptyTalkAndPreservesSilentNoticesAndObjectives()
        {
            _speech.Speak("Look, a little atom!");
            _speech.Advance(.01f);
            _speech.SetQuiet(true);
            Assert.IsFalse(_speech.IsSpeaking);
            Assert.IsEmpty(_speech.Caption.text);
            Assert.IsFalse(_speech.IsOpen);
            Assert.IsFalse(_speech.TalkButton.gameObject.activeSelf);
            _speech.Open();
            Assert.IsFalse(_speech.IsOpen);
            _speech.SetStatus("Tracking paused");
            Assert.IsTrue(_speech.IsOpen);
            Assert.AreEqual("<b>Lab status</b>", _speech.Face.Find("Title").GetComponent<TextMeshPro>().text);
            _speech.SetStatus("");
            Assert.IsFalse(_speech.IsOpen);
            _speech.SetCaption("Make a sample.", reopen: true);
            Assert.IsTrue(_speech.IsOpen);
            Assert.AreEqual("<b>Experiment</b>", _speech.Face.Find("Title").GetComponent<TextMeshPro>().text);
            Assert.IsFalse(_speech.IsSpeaking);
            _speech.SetCaption("");
            Assert.IsFalse(_speech.IsOpen);
        }

        [Test]
        public void MutedVoiceStillRevealsAndInterruptionsExposeTheEntireCaption()
        {
            _speech.Speak("This line stays visible, even if tracking is lost.");
            _speech.Advance(.08f);
            Assert.IsTrue(_speech.IsSpeaking);
            Assert.IsNull(_guide.GetComponent<AudioSource>().clip, "Master mute suppresses the syllables.");
            _tracking.Lose();
            Assert.IsFalse(_speech.IsSpeaking);
            Assert.GreaterOrEqual(_speech.Caption.maxVisibleCharacters, _speech.Caption.textInfo.characterCount);
            _speech.Speak("Another little discovery!");
            LabMotion.Reduced = true;
            _speech.Advance(.01f);
            Assert.IsFalse(_speech.IsSpeaking);
            _speech.Speak("Still here.");
            Assert.IsFalse(_speech.IsSpeaking);
            Assert.IsTrue(_speech.IsOpen);
        }

        [Test]
        public void FreshSpeechReplacesTheLineAndAnOpenCaptionStaysSilentAfterCompletion()
        {
            var changes = new List<string>();
            _speech.SpeechChanged += changes.Add;
            _speech.Speak("<b>First</b> line.");
            _speech.Advance(.01f);
            _speech.Speak("Second line.");
            _speech.Advance(.01f);
            _speech.Advance(5f);
            CollectionAssert.AreEqual(new string[] { "First line.", null, "Second line.", null }, changes);
            Assert.IsTrue(_speech.IsOpen);
            Assert.AreEqual("Second line.", _speech.Caption.text);
            _speech.Close();
            _speech.Open();
            _speech.SetStatus("Saved.");
            _speech.Advance(10f);
            Assert.AreEqual(4, changes.Count, "Reading a caption or a lab notice must not restart its performance.");

            _speech.Speak("One more spoken line.");
            _speech.Advance(.01f);
            _speech.Close();
            Assert.IsFalse(_speech.IsSpeaking);
            Assert.AreEqual(6, changes.Count);
            Assert.IsNull(changes[5]);
        }

        [Test]
        public void RepeatedCloseReopenUsesOneFixedPoolAndAllPuffsExpire()
        {
            var originalPuffs = Puffs.Select(puff => puff.GetInstanceID()).OrderBy(id => id).ToArray();
            int transforms = _guide.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 30; i++)
            {
                _speech.Open();
                _speech.Close();
                _speech.Close();
                _speech.Advance(DrMoleSpeechBubble.PuffSeconds + .01f);
                Assert.IsFalse(_speech.IsDispersing);
                Assert.IsTrue(Puffs.All(puff => !puff.gameObject.activeSelf));
            }
            Assert.AreEqual(DrMoleSpeechBubble.PuffCount, Puffs.Length);
            CollectionAssert.AreEqual(originalPuffs, Puffs.Select(puff => puff.GetInstanceID()).OrderBy(id => id).ToArray());
            Assert.AreEqual(transforms, _guide.GetComponentsInChildren<Transform>(true).Length);
            Assert.IsEmpty(_guide.transform.Find("Speech smoke").GetComponentsInChildren<Collider>(true));
        }

        [Test]
        public void ReducedMotionClosesImmediatelyAndCancelsAnAlreadyTravellingPuff()
        {
            _speech.Close();
            Assert.IsTrue(_speech.IsDispersing);
            LabMotion.Reduced = true;
            _speech.Advance(.01f);
            Assert.IsFalse(_speech.IsDispersing);
            Assert.IsTrue(Puffs.All(puff => !puff.gameObject.activeSelf));
            _speech.Open();
            _speech.Close();
            Assert.IsFalse(_speech.IsOpen);
            Assert.IsFalse(_speech.IsDispersing);
            Assert.IsTrue(_speech.TalkButton.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator TrackingRecenterFocusAndDisableCancelTransientSmokeWithoutLosingCaptionState()
        {
            _speech.Close();
            _tracking.Lose();
            Assert.IsFalse(_speech.IsDispersing);
            _speech.Open(); _speech.Close();
            _gate.InvalidateSpace();
            yield return null;
            Assert.IsFalse(_speech.IsDispersing);
            _speech.Open(); _speech.Close();
            _guide.SendMessage("OnApplicationFocus", false, SendMessageOptions.RequireReceiver);
            Assert.IsFalse(_speech.IsDispersing);
            _guide.SendMessage("OnApplicationFocus", true, SendMessageOptions.RequireReceiver);
            _speech.Open(); _speech.Close();
            _guide.SendMessage("OnApplicationPause", true, SendMessageOptions.RequireReceiver);
            Assert.IsFalse(_speech.IsDispersing);
            _guide.SendMessage("OnApplicationPause", false, SendMessageOptions.RequireReceiver);
            _speech.Open(); _speech.Close();
            _guide.SetActive(false);
            Assert.IsFalse(_speech.IsDispersing);
            _guide.SetActive(true);
            yield return null;
            Assert.IsFalse(_speech.IsOpen);
            Assert.IsFalse(_speech.IsDispersing);
            Assert.AreEqual("Take an atom from the periodic table.", _speech.Caption.text);
        }

        [Test]
        public void SpeechUsesTheRoundedSpeechFontWithLatinFallback()
        {
            var font = LabText.SpeechFont;
            Assert.IsNotNull(font, "Fredoka speech font prepared from Resources");
            Assert.AreSame(font, _speech.Caption.font);
            Assert.AreSame(font, _speech.Status.font);
            Assert.Contains(TMPro.TMP_Settings.defaultFontAsset, font.fallbackFontAssetTable,
                "Glyphs Fredoka lacks (subscripts, arrows) fall back to the Latin atlas");
            Assert.IsTrue(font.HasCharacters("Dr. Mole: join H and O!", out _, false, true));
        }

        [UnityTest]
        public IEnumerator LargestCaptionsRemainInsideTheSolidSpeechVolumeWithoutShrinkingFonts()
        {
            _speech.SetCaption("<b>Double and triple bonds</b>\nTake two carbon atoms, join them, then add hydrogen. " +
                "Use the cradle to change the bond order and inspect what happens. " +
                "<size=80%>Hint: grab an atom and gently pull to separate it; bringing it back cancels.</size>");
            _speech.SetStatus("Your lab's saved spot is not in this room, so the lab opened in front of you. It remembers this spot now.");
            yield return null;
            var normalSize = _speech.Size;
            Shapes.TextScale = LabSettings.LargeTextScale;
            Shapes.CaptionScale = LabSettings.CaptionScales[LabSettings.CaptionScales.Length - 1];
            yield return null;
            yield return null;
            Assert.AreEqual(DrMoleSpeechBubble.CaptionSize * Shapes.TextScale * Shapes.CaptionScale, _speech.Caption.fontSize, 1e-5f);
            Assert.AreEqual(DrMoleSpeechBubble.StatusSize * Shapes.TextScale * Shapes.CaptionScale, _speech.Status.fontSize, 1e-5f);
            Assert.Greater(_speech.Size.y, normalSize.y);
            var shell = _speech.Face.Find("Speech volume");
            var shellMesh = shell.GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(shellMesh.bounds.size.z, .001f, "The bubble is solid 3D geometry.");
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (var vertex in shellMesh.vertices)
            {
                var inFace = _speech.Face.InverseTransformPoint(shell.TransformPoint(vertex));
                if (first) { bounds = new Bounds(inFace, Vector3.zero); first = false; }
                else bounds.Encapsulate(inFace);
            }
            foreach (var text in new[] { _speech.Caption, _speech.Status })
            {
                text.ForceMeshUpdate();
                Assert.IsFalse(text.isTextTruncated);
                Assert.Greater(text.textInfo.characterCount, 0);
                var textBounds = text.textBounds;
                foreach (float x in new[] { textBounds.min.x, textBounds.max.x })
                    foreach (float y in new[] { textBounds.min.y, textBounds.max.y })
                    {
                        var corner = _speech.Face.InverseTransformPoint(text.transform.TransformPoint(new Vector3(x, y, 0)));
                        Assert.That(corner.x, Is.InRange(bounds.min.x + .005f, bounds.max.x - .005f), text.name + " width");
                        Assert.That(corner.y, Is.InRange(bounds.min.y + .005f, bounds.max.y - .005f), text.name + " height");
                    }
            }
            Assert.AreSame(_speech.Caption, _guide.transform.Find("Face/Caption").GetComponent<TextMeshPro>());
        }

        [UnityTest]
        public IEnumerator DestroyingGuideReleasesItsGeneratedMeshesAndMaterials()
        {
            var meshes = new[] { _speech.Face.Find("Speech volume"), _speech.Face.Find("Speech tail"), Puffs[0] }
                .Select(transform => transform.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var materials = new[] { _speech.Face.Find("Speech volume"), Puffs[0] }
                .Select(transform => transform.GetComponent<Renderer>().sharedMaterial).ToArray();
            _speech.Close();
            Object.Destroy(_guide);
            yield return null;
            yield return null;
            Assert.IsTrue(meshes.All(mesh => mesh == null), "Generated meshes are not retained across lab lifetimes.");
            Assert.IsTrue(materials.All(material => material == null), "Generated materials are not retained across lab lifetimes.");
            _tracking.Lose(); // A destroyed bubble must also have unsubscribed from tracking.
        }
    }
}
