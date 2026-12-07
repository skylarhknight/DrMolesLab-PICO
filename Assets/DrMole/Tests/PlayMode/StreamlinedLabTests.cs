#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using DrMole.App;
using DrMole.Application;
using DrMole.Interaction;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DrMole.Tests
{
    // The shipped lab without the construction cradle, Matter Maker and sample chamber: bonds are cut by pulling
    // a held molecule apart with the other hand, and nothing in the tutorial, Toolkit or experiments needs a sample.
    public class StreamlinedLabTests
    {
        static readonly string[] Prefs = { LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey,
            LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.VirtualLabKey };
        LabBootstrap _lab;
        Toolkit _kit;
        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        float _savedVolume;
        string _sessionDirectory;

        [UnitySetUp]
        public IEnumerator Boot()
        {
            Assert.IsFalse(LabBootstrap.CradleOverride || LabBootstrap.SampleToolsOverride, "Default lab");
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = Prefs.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
            _savedVolume = AudioListener.volume;
            foreach (string key in Prefs) PlayerPrefs.SetInt(key, 0);
            SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;
            _sessionDirectory = Path.Combine(Path.GetTempPath(), "drmole-streamlined-" + Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = _sessionDirectory;
            AudioListener.volume = 0f;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/LabMain.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            {
                _lab = Object.FindFirstObjectByType<LabBootstrap>();
                yield return null;
            }
            Assert.IsNotNull(_lab?.Context);
            _kit = _lab.Context.Toolkit;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            yield return null;
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            LabBootstrap.SessionDirectoryOverride = LabBootstrap.DiscoveryDirectoryOverride = null;
            for (int i = 0; i < Prefs.Length; i++)
            {
                if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(Prefs[i]);
                else PlayerPrefs.SetInt(Prefs[i], _savedPrefs[i]);
            }
            AudioListener.volume = _savedVolume;
            if (_sessionDirectory != null && Directory.Exists(_sessionDirectory)) Directory.Delete(_sessionDirectory, true);
        }

        [UnityTest]
        public IEnumerator NoCradleMakerOrChamber()
        {
            _lab.NewLab();
            yield return null;
            foreach (var id in new[] { ToolId.Cradle, ToolId.MatterMaker, ToolId.ThermalChamber })
            {
                Assert.IsNull(_kit.Get(id), id.ToString());
                CollectionAssert.DoesNotContain(_kit.Instruments, id);
            }
            var panel = _lab.Context.LabRoot.GetComponentsInChildren<ToolkitPanel>(true).Single();
            Assert.IsNull(panel.transform.Find("Card " + ToolId.Cradle));
            Assert.IsNull(panel.transform.Find("Card " + ToolId.ThermalChamber));
            Assert.IsNotNull(_kit.Get(ToolId.WhyLens), "The lens still inspects models");
        }

        [UnityTest]
        public IEnumerator ExperimentsThatNeedSamplesAreHidden()
        {
            _lab.NewLab();
            yield return null;
            var runner = _lab.Context.Experiments;
            Assert.IsFalse(runner.SamplesAvailable);
            Assert.IsFalse(runner.Start("water-up-close"));
            Assert.IsFalse(runner.Start("boil-or-react"));
            Assert.IsTrue(runner.Start("bond-order-gases"));
            runner.Quit();
        }

        [UnityTest]
        public IEnumerator TutorialGoesFromLensToExploreAndTheXEndsIt()
        {
            _lab.NewLab();
            yield return null;
            var guide = _lab.Context.Guide;
            guide.ResumeTutorial(nameof(GuideStep.TryLens));
            Assert.AreEqual(GuideStep.TryLens, guide.Step);
            guide.NotifyModelInspected();
            Assert.AreEqual(GuideStep.Explore, guide.Step, "No sample steps");
            guide.ResumeTutorial(nameof(GuideStep.TryMaker));
            Assert.AreEqual(GuideStep.Explore, guide.Step, "An old checkpoint on a sample step resumes at Explore");

            guide.BeginTutorial();
            yield return null;
            Assert.IsTrue(guide.IsTutorial);
            var panel = _kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
            panel.Speech.CloseButton.Press();
            Assert.AreEqual(GuideStep.Sandbox, guide.Step, "The X ends a replayed tutorial");
        }

        [UnityTest]
        public IEnumerator StartScreenComesBackInFrontOfTheUser()
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            Assert.IsTrue(_lab.Title.IsOpen);
            for (int i = 0; i < 3; i++) yield return null;
            cam.transform.rotation = Quaternion.Euler(0, cam.transform.eulerAngles.y + 120f, 0);
            for (int i = 0; i < 3; i++) yield return null;
            var toTitle = Vector3.ProjectOnPlane(_lab.Title.transform.position - cam.transform.position, Vector3.up);
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            Assert.Less(Vector3.Angle(toTitle, forward), 5f);
        }

        [UnityTest]
        public IEnumerator BubbleIgnoresASelectBeforeItIsArmed()
        {
            var root = new GameObject("Bubble arm test");
            var bubble = BubbleButton.Create("Arm test", root.transform, Vector3.zero, "Test", "Home", 0.05f);
            int pressed = 0;
            bubble.Pressed += () => pressed++;
            yield return null;
            var interactable = bubble.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            interactable.selectEntered.Invoke(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs());
            Assert.IsFalse(bubble.IsPressing, "Too soon after appearing");
            Object.Destroy(root);
        }
    }
}
#endif
