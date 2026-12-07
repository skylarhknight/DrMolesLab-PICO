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
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // LabMain factories and imported art. These captures are Editor visual evidence;
    // headset legibility, stereo glass, reach, and device performance need device review.
    public class DrMoleGuideVisualTests
    {
        static readonly string[] Prefs = { LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey,
            LabSettings.NameLabelsKey, LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.LargeTextKey,
            LabSettings.ReducedMotionKey, LabSettings.SeatedKey, LabSettings.ShortReachKey, LabSettings.ElectronViewKey,
            LabSettings.CaptionSizeKey, LabSettings.VirtualLabKey };
        LabBootstrap _lab;
        GuidePanel _guide;
        Toolkit _kit;
        GameObject _testObjects;
        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        float _savedVolume, _savedTextScale, _savedCaptionScale;
        bool _savedReduced;
        string _sessionDirectory;

        [UnitySetUp]
        public IEnumerator Boot()
        {
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = Prefs.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
            _savedVolume = AudioListener.volume;
            _savedTextScale = Shapes.TextScale;
            _savedCaptionScale = Shapes.CaptionScale;
            _savedReduced = LabMotion.Reduced;
            foreach (string key in Prefs) PlayerPrefs.SetInt(key, 0);
            SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;
            _sessionDirectory = Path.Combine(Path.GetTempPath(), "drmole-guide-" + Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = _sessionDirectory;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/LabMain.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            {
                _lab = Object.FindFirstObjectByType<LabBootstrap>();
                yield return null;
            }
            Assert.IsNotNull(_lab?.Context);
            Assert.IsTrue(_lab.Title.IsOpen);
            _lab.NewLab();
            _kit = _lab.Context.Toolkit;
            _testObjects = new GameObject("Dr Mole guide visual review");
            _kit.StowAll();
            _kit.TakeOut(ToolId.Guide);
            _guide = _kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
            Assert.IsNotNull(_guide);
            Assert.IsNotNull(_guide.Character);
            Assert.IsNotNull(_guide.Speech);
            Assert.IsNotEmpty(_guide.Character.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            _guide.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _guide.Character.SetAttention(true);
            AudioListener.volume = 0f;
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Object.Destroy(_testObjects);
            yield return null;
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = null;
            if (_savedPrefs != null)
                for (int i = 0; i < Prefs.Length; i++)
                {
                    if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(Prefs[i]);
                    else PlayerPrefs.SetInt(Prefs[i], _savedPrefs[i]);
                }
            AudioListener.volume = _savedVolume;
            Shapes.TextScale = _savedTextScale;
            Shapes.CaptionScale = _savedCaptionScale;
            LabMotion.Reduced = _savedReduced;
            if (_sessionDirectory != null && Directory.Exists(_sessionDirectory)) Directory.Delete(_sessionDirectory, true);
        }

        [UnityTest]
        public IEnumerator ExplicitExperimentHintsReopenDismissedSpeechAndLabPauseHoldsTheCharacter()
        {
            var runner = _lab.Context.Experiments;
            Assert.IsTrue(runner.Start("bond-order-gases"));
            yield return null;
            _guide.Speech.Close();
            Assert.IsFalse(_guide.Speech.IsOpen);
            runner.RequestHint();
            Assert.AreEqual(1, runner.HintLevel);
            Assert.IsTrue(_guide.Speech.IsOpen, "An explicit hint request must reveal its response.");
            StringAssert.Contains("Hint 1 of 3", _guide.Caption);
            _guide.Speech.Close();
            yield return null;
            yield return null;
            Assert.IsFalse(_guide.Speech.IsOpen, "Ordinary updates do not reopen the dismissed hint.");

            Assert.IsTrue(_guide.Character.PlayGesture("Chemistry"));
            _guide.Character.Advance(111f / 24f);
            var flasks = _guide.Character.GetComponentsInChildren<Transform>(true)
                .Where(transform => transform.name == "CHEM_Flask_L" || transform.name == "CHEM_Flask_R").ToArray();
            Assert.AreEqual(2, flasks.Length);
            Assert.IsTrue(flasks.Any(flask => flask.lossyScale.sqrMagnitude > .001f));
            _lab.SendMessage("SetPaused", true, SendMessageOptions.RequireReceiver);
            Assert.IsTrue(_guide.gameObject.activeInHierarchy, "The guide remains present for recovery notices.");
            Assert.AreEqual("Idle", _guide.Character.CurrentClip);
            Assert.IsTrue(flasks.All(flask => flask.lossyScale.sqrMagnitude < 1e-6f));
            _guide.Character.Advance(30f);
            Assert.AreEqual(0f, _guide.Character.ClipTime);
            Assert.IsFalse(_guide.Character.PlayGesture("Chemistry"));
            _lab.SendMessage("SetPaused", false, SendMessageOptions.RequireReceiver);
            _guide.Character.Advance(1.6f);
            Assert.IsTrue(_guide.Character.PlayGesture("Chemistry"));
        }

        [UnityTest]
        public IEnumerator PausedNewTutorialShowsItsFullSilentLineAndKeepsTheGuideOnResume()
        {
            _lab.SendMessage("SetPaused", true, SendMessageOptions.RequireReceiver);
            _lab.NewLab("Paused lab", tutorial: true);
            Assert.IsTrue(_kit.IsOut(ToolId.Guide));
            Assert.IsTrue(_guide.gameObject.activeInHierarchy);
            Assert.IsFalse(_guide.Speech.IsSpeaking);
            Assert.IsNotEmpty(_guide.Caption);
            _guide.SetStatus("Waiting for tracking");
            Assert.IsTrue(_guide.Speech.IsOpen);
            _lab.SendMessage("SetPaused", false, SendMessageOptions.RequireReceiver);
            yield return null;
            Assert.IsTrue(_kit.IsOut(ToolId.Guide));
            Assert.IsTrue(_guide.gameObject.activeInHierarchy);
            Assert.IsFalse(_guide.Speech.IsSpeaking);
        }

        [Test]
        public void TutorialRevealLoopsTheAuthoredTalkUntilReadAllOrClose()
        {
            string language = LabText.Current;
            var speech = _guide.Speech;
            var character = _guide.Character;
            try
            {
                LabText.Use(LabText.English);
                _lab.Context.Guide.BeginTutorial();
                string greeting = _guide.Caption;
                speech.Advance(.03f);
                Assert.Greater(speech.Caption.maxVisibleCharacters, 0);
                Assert.AreEqual("Talk", character.CurrentClip);

                var clip = character.GetComponent<Animation>().GetClip("Talk");
                Assert.IsNotNull(clip);
                float afterFirstLoop = clip.length + .05f;
                speech.Advance(afterFirstLoop);
                character.Advance(afterFirstLoop);
                Assert.IsTrue(speech.IsSpeaking, "The welcome line is still being revealed after one Talk loop.");
                Assert.AreEqual("Talk", character.CurrentClip);
                Assert.Greater(character.ClipTime, clip.length);

                speech.Face.Find("Read whole caption").GetComponent<PokeButton>().Press();
                Assert.AreEqual("Idle", character.CurrentClip);
                Assert.IsFalse(speech.IsSpeaking);
                Assert.IsTrue(speech.IsOpen);
                Assert.AreEqual(greeting, _guide.Caption);
                Assert.GreaterOrEqual(speech.Caption.maxVisibleCharacters, speech.Caption.textInfo.characterCount);

                _lab.Context.Guide.NotifyMenuOpened();
                speech.Advance(.03f);
                string nextLine = _guide.Caption;
                Assert.AreNotEqual(greeting, nextLine);
                Assert.AreEqual("Talk", character.CurrentClip);
                speech.CloseButton.Press();
                Assert.IsFalse(speech.IsOpen);
                Assert.AreEqual("Idle", character.CurrentClip);
                // The X ends the tutorial; the quiet sandbox has nothing to reopen.
                Assert.AreEqual(GuideStep.Sandbox, _lab.Context.Guide.Step);
                Assert.IsFalse(speech.TalkButton.gameObject.activeSelf);
            }
            finally { LabText.Use(language); }
        }

        [UnityTest]
        public IEnumerator LabMainGuide_RendersReadableSpeechCharacterChemistryAndDismissal()
        {
            string folder = Path.GetFullPath("artifacts/dr-mole");
            Directory.CreateDirectory(folder);
            var speech = _guide.Speech;
            // Begin with the real application caption before setting a long accessibility sample.
            _lab.Context.Guide.BeginTutorial();
            speech.FinishSpeech();
            Assert.IsNotEmpty(_guide.Caption);
            Capture(Path.Combine(folder, "guide-normal.png"));
            Assert.IsTrue(_guide.Character.PlayGesture("Chemistry"));
            _guide.Character.Advance(111f / 24f);
            // Unity updates the skinning buffers on a rendered frame, after transform sampling.
            // Let the imported skin catch up before capturing its bone-parented flask props.
            yield return null;
            yield return null;
            Assert.AreEqual("Chemistry", _guide.Character.CurrentClip);
            var flasks = _guide.Character.GetComponentsInChildren<Transform>(true)
                .Where(transform => transform.name.StartsWith("CHEM_Flask", StringComparison.Ordinal)).ToArray();
            Assert.IsNotEmpty(flasks, "The imported chemistry performance retains its flasks.");
            Assert.IsTrue(flasks.Any(flask => flask.lossyScale.sqrMagnitude > .001f));
            Capture(Path.Combine(folder, "guide-chemistry-pour.png"));
            _guide.Character.Advance(2f);
            yield return null;
            yield return null;
            Capture(Path.Combine(folder, "guide-chemistry-reaction.png"));
            _guide.Character.Advance(100f);
            _guide.Character.Advance(.31f);
            Assert.AreEqual("Idle", _guide.Character.CurrentClip);
            yield return null;
            yield return null;

            // Freeze only the GuidePanel's routine polling while laying out the deliberate long sample;
            // the speech component, actual character and tool remain live.
            _guide.enabled = false;
            // Out of the tutorial first: there the X would end it and clear the caption this test reopens.
            _lab.Context.Guide.Skip();
            speech.SetCaption("<b>Double and triple bonds</b>\nTake two carbon atoms, join them, then add hydrogen. " +
                "Use the cradle to change the bond order and inspect what happens. " +
                "<size=80%>Hint: grab an atom and gently pull to separate it; bringing it back cancels.</size>");
            speech.SetStatus("Your lab's saved spot is not in this room, so the lab opened in front of you. It remembers this spot now.");
            Shapes.TextScale = LabSettings.LargeTextScale;
            Shapes.CaptionScale = LabSettings.CaptionScales.Last();
            yield return null;
            yield return null;
            Capture(Path.Combine(folder, "guide-largest-captions.png"));
            Assert.AreEqual(DrMoleSpeechBubble.CaptionSize * Shapes.TextScale * Shapes.CaptionScale, speech.Caption.fontSize, 1e-5f);

            Shapes.TextScale = Shapes.CaptionScale = 1f;
            speech.SetCaption("A little chemistry goes a long way.");
            speech.SetStatus("");
            yield return null;
            yield return null;
            speech.CloseButton.Press();
            Assert.IsFalse(speech.IsOpen);
            speech.Advance(.2f);
            Assert.IsTrue(speech.IsDispersing);
            Assert.IsTrue(_guide.Character.gameObject.activeInHierarchy);
            Capture(Path.Combine(folder, "guide-closed-smoke.png"));
            speech.Advance(DrMoleSpeechBubble.PuffSeconds);
            Assert.IsFalse(speech.IsDispersing);
            Capture(Path.Combine(folder, "guide-closed-talk.png"));
            speech.TalkButton.Press();
            Assert.IsTrue(speech.IsOpen);
            _guide.enabled = true;
            File.WriteAllText(Path.Combine(folder, "guide-visual-review.txt"),
                "LabMain runtime GuidePanel / actual imported Dr Mole character.\n" +
                "Normal caption, Chemistry pour/reaction, largest caption, close smoke and Talk state rendered.\n" +
                "The real Camera.main pose drives the speech billboard for every capture.\n" +
                "Editor images require human visual review. Device stereo/comfort/performance: NOT_RUN.\n");
            if (Environment.GetEnvironmentVariable("DRMOLE_RECORD_PREVIEW") == "1")
                yield return RecordPreview(folder);
        }

        IEnumerator RecordPreview(string folder)
        {
            const int fps = 12, frames = 60 * fps;
            const float tick = 1f / fps;
            string frameFolder = Path.Combine(folder, "preview-frames");
            Directory.CreateDirectory(frameFolder);
            var speech = _guide.Speech;
            var character = _guide.Character;
            var viewer = Camera.main;
            float timeScale = Time.timeScale;
            bool guideEnabled = _guide.enabled, speechEnabled = speech.enabled;
            var viewerPosition = viewer.transform.position;
            var viewerRotation = viewer.transform.rotation;
            var timeline = new List<string> { "frame,seconds,clip,speech_open" };
            try
            {
                // Deterministically step the same live controller and native skin; ordinary frame
                // callbacks still run, but cannot add wall-time drift to the recorded clock.
                Time.timeScale = 0f;
                _guide.enabled = false;
                speech.enabled = false;
                speech.SetCaption("A little chemistry goes a long way.");
                speech.SetStatus("");
                speech.Open();
                speech.SendMessage("Update", SendMessageOptions.RequireReceiver);
                character.SetSuspended(true);
                character.SetSuspended(false);
                character.SetAttention(false);
                yield return null;
                yield return null;
                var framing = ActiveBounds();
                framing.Expand(new Vector3(.07f, .09f, .08f));
                var rotation = Quaternion.Euler(5f, -9f, 0);
                viewer.transform.SetPositionAndRotation(framing.center - rotation * Vector3.forward * 3f, rotation);
                var performances = new HashSet<string>();
                for (int frame = 0; frame < frames; frame++)
                {
                    // Keep the scheduler's real 6–10 second idle waits and every complete clip.
                    // After chemistry, leave a calm ending for close smoke and reopening.
                    character.SetAttention(performances.Contains("Chemistry"));
                    if (frame == 58 * fps) speech.Close();
                    if (frame == 59 * fps) speech.Open();
                    character.Advance(tick);
                    if (character.IsPerforming) performances.Add(character.CurrentClip);
                    speech.Advance(tick);
                    yield return null;
                    yield return null;
                    Capture(Path.Combine(frameFolder, "frame-" + frame.ToString("D4") + ".png"), 720, 720, framing);
                    timeline.Add(frame + "," + (frame / (float)fps).ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
                        + "," + character.CurrentClip + "," + speech.IsOpen);
                }
                CollectionAssert.AreEquivalent(new[] { "Idle_PawDrum", "Idle_LookAround", "Chemistry" }, performances,
                    "Both idle variations and the complete chemistry performance are recorded.");
                Assert.AreEqual("Idle", character.CurrentClip);
                File.WriteAllLines(Path.Combine(folder, "preview-timeline.csv"), timeline);
                File.WriteAllText(Path.Combine(folder, "preview-recording.txt"),
                    "720 PNG frames, 720x720, encode at 12 fps for 60 seconds.\n" +
                    "Actual runtime controller/native skinned mesh; fixed camera and framing.\n" +
                    "Real 6–10 second idle waits, complete paw-drum/look-around/chemistry, close smoke and reopening.\n" +
                    "No authored clip or scheduler wait is skipped, sped up, or truncated.\n");
            }
            finally
            {
                Time.timeScale = timeScale;
                _guide.enabled = guideEnabled;
                speech.enabled = speechEnabled;
                viewer.transform.SetPositionAndRotation(viewerPosition, viewerRotation);
                speech.Open();
            }
        }

        void Capture(string path, int width = 1440, int height = 1440, Bounds? fixedFraming = null)
        {
            const int layer = 29;
            var viewer = Camera.main;
            Assert.IsNotNull(viewer, "The real LabMain player camera must drive billboarding.");
            var savedPosition = viewer.transform.position;
            var savedRotation = viewer.transform.rotation;
            var go = new GameObject("Dr Mole review camera");
            go.transform.SetParent(_testObjects.transform, false);
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.cullingMask = 1 << layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.035f, .055f, .07f);
            camera.orthographic = true;
            camera.aspect = 1f;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 20f;
            var layers = new Dictionary<GameObject, int>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                var rotation = Quaternion.Euler(5f, -9f, 0);
                Bounds bounds = fixedFraming ?? ActiveBounds();
                for (int pass = 0; pass < 2; pass++)
                {
                    var position = bounds.center - rotation * Vector3.forward * 3f;
                    viewer.transform.SetPositionAndRotation(position, rotation);
                    _guide.Speech.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);
                    if (!fixedFraming.HasValue) bounds = ActiveBounds();
                }
                camera.transform.SetPositionAndRotation(viewer.transform.position, rotation);
                Assert.Greater(Vector3.Dot(-_guide.Speech.Face.forward,
                    (viewer.transform.position - _guide.Speech.Face.position).normalized), .9999f);
                var inCamera = new Bounds(Vector3.zero, Vector3.zero);
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                    inCamera.Encapsulate(camera.transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)));
                }
                camera.orthographicSize = Mathf.Max(Mathf.Abs(inCamera.min.y), Mathf.Abs(inCamera.max.y),
                    Mathf.Abs(inCamera.min.x), Mathf.Abs(inCamera.max.x)) * 1.12f + .012f;
                foreach (var renderer in _guide.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled && renderer.gameObject.activeInHierarchy && !layers.ContainsKey(renderer.gameObject))
                    {
                        layers.Add(renderer.gameObject, renderer.gameObject.layer);
                        renderer.gameObject.layer = layer;
                    }
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                var pixels = texture.GetPixels32();
                var background = pixels[0];
                int visible = 0;
                for (int y = height / 4; y < height * 3 / 4; y += 8)
                    for (int x = width / 4; x < width * 3 / 4; x += 8)
                    {
                        var p = pixels[y * width + x];
                        if (Mathf.Abs(p.r - background.r) + Mathf.Abs(p.g - background.g) + Mathf.Abs(p.b - background.b) > 20) visible++;
                    }
                Assert.Greater(visible, 50, Path.GetFileName(path) + " visibly contains the live guide.");
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                foreach (var pair in layers) if (pair.Key != null) pair.Key.layer = pair.Value;
                viewer.transform.SetPositionAndRotation(savedPosition, savedRotation);
                _guide.Speech.SendMessage("LateUpdate", SendMessageOptions.RequireReceiver);
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(texture);
                Object.Destroy(go);
            }
        }

        Bounds ActiveBounds()
        {
            foreach (var text in _guide.GetComponentsInChildren<TextMeshPro>()) text.ForceMeshUpdate();
            var renderers = _guide.GetComponentsInChildren<Renderer>()
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy && renderer.bounds.size.sqrMagnitude > 1e-10f).ToArray();
            Assert.IsNotEmpty(renderers);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
#endif
