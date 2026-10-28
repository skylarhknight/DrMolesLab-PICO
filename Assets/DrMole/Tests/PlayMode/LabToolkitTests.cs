#if UNITY_EDITOR
using System.Collections;
using System.IO;
using DrMole.App;
using DrMole.Application;
using DrMole.Domain;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Tests
{
    // Boots the real lab scene without a headset: free-floating start, guide-spawned tools, the Toolkit,
    // and tools resting on the optional workbench (digital and simulated table). Not a device comfort check.
    public class LabToolkitTests
    {
        const string ScenePath = "Assets/Scenes/LabMain.unity";
        static readonly string[] Prefs = { LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey, LabSettings.NameLabelsKey };

        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        float _savedVolume;
        string _sessionDir;
        LabBootstrap _lab;
        Toolkit _kit;

        // Boots to the start screen with a throwaway session folder and the intro on, so runs never touch
        // the developer's saved lab or depend on whether this machine finished the intro.
        IEnumerator BootToTitle(SimulatedSurface surface)
        {
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = new int[Prefs.Length];
            for (int i = 0; i < Prefs.Length; i++) _savedPrefs[i] = PlayerPrefs.GetInt(Prefs[i], -1);
            _savedVolume = PlayerPrefs.GetFloat(LabSettings.VolumeKey, 1f);
            SimulatedSurfaceSource.EditorMode = surface;
            PlayerPrefs.SetInt(LabSettings.WorkbenchKey, 0);
            PlayerPrefs.SetInt(LabSettings.LeftHandedKey, 0);
            PlayerPrefs.SetInt(LabSettings.IntroKey, 1);
            PlayerPrefs.SetInt(LabSettings.NameLabelsKey, 0);
            _sessionDir = Path.Combine(Path.GetTempPath(), "drmole-labsession-" + System.Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = _sessionDir;
            LabBootstrap.DiscoveryDirectoryOverride = _sessionDir;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 120 && (_lab == null || _lab.Title == null || !_lab.Title.IsOpen); i++)
            {
                _lab = Object.FindFirstObjectByType<LabBootstrap>();
                yield return null;
            }
            Assert.IsNotNull(_lab?.Context, "Lab booted");
            Assert.IsTrue(_lab.Title.IsOpen, "Start screen shown");
            _kit = _lab.Context.Toolkit;
        }

        IEnumerator Boot(SimulatedSurface surface)
        {
            yield return BootToTitle(surface);
            _lab.NewLab();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            SimulatedSurfaceSource.EditorMode = _savedSurface;
            LabBootstrap.SessionDirectoryOverride = null;
            LabBootstrap.DiscoveryDirectoryOverride = null;
            for (int i = 0; i < Prefs.Length; i++)
            {
                if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(Prefs[i]);
                else PlayerPrefs.SetInt(Prefs[i], _savedPrefs[i]);
            }
            PlayerPrefs.SetFloat(LabSettings.VolumeKey, _savedVolume);
            AudioListener.volume = _savedVolume;
            if (Directory.Exists(_sessionDir)) Directory.Delete(_sessionDir, true);
        }

        static PokeButton Button(string name)
        {
            foreach (var b in Object.FindObjectsByType<PokeButton>(FindObjectsSortMode.None))
                if (b.name == name) return b;
            return null;
        }

        IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator Start_FreeFloating_GuideSpawnsFirstTools()
        {
            yield return Boot(SimulatedSurface.Denied);
            Assert.IsFalse(_kit.Bench.IsOn, "No workbench by default");
            Assert.IsTrue(_kit.IsOut(ToolId.Guide));
            Assert.AreEqual(GuideStep.TakeAtom, _lab.Context.Guide.Step);
            Assert.IsTrue(_kit.IsOut(ToolId.PeriodicTable));
            Assert.IsTrue(_kit.IsOut(ToolId.Cradle));
            foreach (var id in new[] { ToolId.MatterMaker, ToolId.ThermalChamber, ToolId.WhyLens, ToolId.ComparisonStand, ToolId.DiscoveryCabinet, ToolId.RecoveryTray })
                Assert.IsFalse(_kit.IsOut(id), id + " stays in the toolkit");
            Assert.AreEqual(_lab.Context.LabRoot, _kit.Get(ToolId.PeriodicTable).transform.parent, "Floating, not on a bench");

            // Each tool is carried only by its grip, so its own controls keep working.
            foreach (var tool in _kit.All)
            {
                var grab = tool.GetComponent<XRGrabInteractable>();
                Assert.AreEqual(1, grab.colliders.Count, tool.Id.ToString());
                Assert.AreEqual("Grip", grab.colliders[0].name, tool.Id.ToString());
            }
        }

        [UnityTest]
        public IEnumerator StartScreen_WaitsThenNewLab()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Assert.IsFalse(_lab.InLab);
            Assert.AreEqual(GuideStep.PlaceBench, _lab.Context.Guide.Step, "The lab waits for a choice");
            foreach (var tool in _kit.All) Assert.IsFalse(tool.IsOut, tool.Id + " stays stored");
            Assert.IsNull(Button("Title Load Lab"), "No saved lab: Load Lab hidden");
            var cam = Camera.main.transform;
            Assert.Greater(Vector3.Dot(_lab.Title.transform.position - cam.position, cam.forward), 0.3f, "In front of the user");

            Button("Title New Lab").Press();
            yield return null;
            Assert.IsTrue(_lab.InLab);
            Assert.IsFalse(_lab.Title.IsOpen);
            Assert.AreEqual(GuideStep.TakeAtom, _lab.Context.Guide.Step, "Intro setting on");
            Assert.IsTrue(_kit.IsOut(ToolId.PeriodicTable));
        }

        [UnityTest]
        public IEnumerator DockedBondPinch_MakesOxygenDoubleBond()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.TakeOut(ToolId.Cradle);
            var a = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            var b = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(a, b), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            var bond = ctx.Editor.Current.FindBondBetween(a, b).Id;
            Assert.AreEqual(1, ctx.Workspace.DrawnOrder(bond));

            ctx.Workspace.DockModelOf(a);
            yield return Frames(2);
            Assert.IsTrue(ctx.Workspace.HasDocked);
            ctx.Workspace.PinchBond(bond);
            yield return Frames(3);
            Assert.AreEqual(2, ctx.Editor.Current.FindBond(bond).Order);
            Assert.AreEqual(2, ctx.Workspace.DrawnOrder(bond), "Two sticks drawn");
            var recognition = ctx.Content.Catalog.Recognize(ctx.Editor.Current.ComponentOf(a));
            Assert.AreEqual("oxygen", recognition.Compound?.Id);

            // Oxygen is full at a double bond: the next pinch goes back to single.
            ctx.Workspace.PinchBond(bond);
            yield return Frames(3);
            Assert.AreEqual(1, ctx.Editor.Current.FindBond(bond).Order);
        }

        // F10: palm menu Experiments opens the library; a card starts an experiment, its objective drives the
        // guide panel, completion marks the card, and ending it returns to the open sandbox.
        [UnityTest]
        public IEnumerator ExperimentLibrary_StartCompleteAndEnd()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            var runner = ctx.Experiments;
            yield return Menu("Experiments");
            yield return Frames(2);
            Assert.IsTrue(_lab.Library.IsOpen);
            Assert.IsNotNull(Button("Start challenge-acetone"), "One card per experiment");

            Button("Start bond-order-gases").Press();
            yield return Frames(2);
            Assert.IsFalse(_lab.Library.IsOpen, "Starting closes the library");
            Assert.AreEqual(GuideStep.Sandbox, ctx.Guide.Step, "Starting from the intro skips it");
            Assert.IsTrue(runner.IsRunning);
            Assert.IsTrue(_kit.IsOut(ToolId.Cradle), "Build objectives bring out the cradle");
            var caption = GuideCaption();
            StringAssert.Contains("Double and triple bonds", caption.text);
            StringAssert.Contains("step 1 of 2", caption.text);

            yield return Menu("Hint");
            yield return Frames(1);
            StringAssert.Contains("Hint 1 of 3", caption.text);

            var a = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            var b = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(a, b), ctx.Editor.Current.Revision).Ok);
            var bond = ctx.Editor.Current.FindBondBetween(a, b).Id;
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.SetBondOrder(bond, 2), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            StringAssert.Contains("step 2 of 2", caption.text);
            Assert.AreEqual(0, runner.HintLevel, "Hints reset for the next objective");

            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("nitrogen").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            Assert.IsTrue(runner.IsComplete);
            StringAssert.Contains("done!", caption.text);
            Assert.IsTrue(ctx.Discoveries.IsExperimentCompleted("bond-order-gases"), "Saved to progress");

            yield return Menu("Experiments");
            yield return Frames(2);
            Assert.AreEqual("Replay", Button("Start bond-order-gases").Text);
            Assert.IsTrue(GameObject.Find("Card bond-order-gases").transform.Find("Done Mark").gameObject.activeSelf);
            Button("Library Close").Press();

            yield return Menu("End experiment");
            yield return Frames(2);
            Assert.IsNull(runner.Current);
            StringAssert.Contains("Free play", caption.text);
            Assert.AreEqual(2, ctx.Editor.Current.Components().Count, "Ending keeps the lab as it is");
        }

        [UnityTest]
        public IEnumerator ReactionStation_LoadReactAndUndo()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            var runner = ctx.Experiments;
            yield return Menu("Experiments");
            yield return Frames(2);
            Button("Start make-water").Press();
            yield return Frames(2);
            Assert.IsTrue(runner.IsRunning);

            // Hand-built hydrogen, left outside the tray.
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("hydrogen").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            var caption = GuideCaption();
            StringAssert.Contains("step 2 of 2", caption.text);
            Assert.IsTrue(_kit.IsOut(ToolId.ReactionStation), "React objectives bring out the reaction station");

            Button("Reaction Run").Press();
            yield return Frames(2);
            Assert.AreEqual(1, ctx.Editor.Current.Components().Count, "React with an empty tray changes nothing");

            yield return new WaitForSecondsRealtime(0.6f);
            Button("Reaction Load").Press();
            yield return Frames(3);
            Assert.AreEqual(4, ctx.Editor.Current.Components().Count, "Loads 2 H2 + O2 into the tray");

            yield return new WaitForSecondsRealtime(0.6f);
            Button("Reaction Run").Press();
            yield return Frames(3);
            var names = new System.Collections.Generic.List<string>();
            foreach (var model in ctx.Editor.Current.Components())
                names.Add(ctx.Content.Catalog.Recognize(model).Compound?.Id);
            names.Sort();
            CollectionAssert.AreEqual(new[] { "hydrogen", "water", "water" }, names, "Tray reactants became water; the outside H2 stayed");
            Assert.IsTrue(runner.IsComplete);
            Assert.IsTrue(ctx.Discoveries.IsExperimentCompleted("make-water"));

            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.Undo(), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            Assert.AreEqual(4, ctx.Editor.Current.Components().Count, "One Undo restores the reactants");
        }

        // Opens the palm menu with its Menu button (as on runtimes without hand joints) and presses an entry.
        IEnumerator Menu(string label)
        {
            // Each button ignores presses within its cooldown, as a quick double tap would be.
            yield return new WaitForSecondsRealtime(0.6f);
            Button("Menu Toggle").Press();
            yield return Frames(2);
            var entry = Button("Menu " + label);
            Assert.IsNotNull(entry, label + " shown on the palm menu");
            entry.Press();
            yield return Frames(1);
        }

        static TMPro.TextMeshPro GuideCaption() =>
            GameObject.Find("Guide Panel").transform.Find("Face/Caption").GetComponent<TMPro.TextMeshPro>();

        [UnityTest]
        public IEnumerator SodiumChloride_IonicLinkAndCharges()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var na = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Na), ctx.Editor.Current.Revision).CreatedIds[0];
            var cl = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Cl), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(na, cl), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            var bond = ctx.Editor.Current.FindBondBetween(na, cl).Id;
            Assert.AreEqual(0, ctx.Workspace.DrawnOrder(bond), "Ionic link: dots, not a stick");
            // Whole-molecule labels: the ion charges stay in the atom data, but a connected unit shows no
            // per-atom text (EXPERIENCE "Change bond").
            bool naPlus = false, clMinus = false;
            foreach (var model in ctx.Workspace.Models)
                foreach (var atom in model.Atoms)
                {
                    var symbol = atom.transform.Find("Symbol").GetComponent<TMPro.TextMeshPro>();
                    Assert.IsFalse(symbol.gameObject.activeSelf, "No per-atom text on a connected unit");
                    if (symbol.text == "Na<sup>+</sup>") naPlus = true;
                    if (symbol.text == "Cl<sup>\u2212</sup>") clMinus = true;
                }
            Assert.IsTrue(naPlus && clMinus, "Ion charges kept on the atoms");
            Assert.AreEqual("sodium-chloride", ctx.Content.Catalog.Recognize(ctx.Editor.Current.ComponentOf(na)).Compound?.Id);
        }

        [UnityTest]
        public IEnumerator NameLabels_ShowCompoundAndLoneElement()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Button("Title Settings").Press();
            Button("Settings Name labels").Press();
            Assert.IsTrue(_lab.Settings.NameLabels);
            Assert.AreEqual("On", Button("Settings Name labels").Text);
            Button("Settings Back").Press();
            _lab.NewLab();
            yield return null;
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var na = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Na), ctx.Editor.Current.Revision).CreatedIds[0];
            var cl = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Cl), ctx.Editor.Current.Revision).CreatedIds[0];
            ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(na, cl), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);

            string salt = ctx.Content.Catalog.Recognize(ctx.Editor.Current.ComponentOf(na)).Compound.DisplayName;
            var tags = new System.Collections.Generic.List<string>();
            foreach (var model in ctx.Workspace.Models)
            {
                if (model.NameTag == null) continue;
                Assert.IsTrue(model.NameTag.gameObject.activeSelf, "Tag shown while the setting is on");
                Assert.Greater(model.NameTag.transform.position.y, model.Centroid().y, "Tag sits above the model");
                tags.Add(model.NameTag.text);
            }
            CollectionAssert.AreEquivalent(new[] { salt + " · ClNa", "O · Oxygen" }, tags);

            _lab.Settings.NameLabels = false;
            foreach (var model in ctx.Workspace.Models)
                Assert.IsFalse(model.NameTag.gameObject.activeSelf, "Tags hidden when the setting is off");
        }

        [UnityTest]
        public IEnumerator MainMenu_SavesAndLoadLabRestoresToolsAndModel()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            _lab.Context.Guide.Skip();
            _kit.TakeOut(ToolId.MatterMaker);
            var maker = _kit.Get(ToolId.MatterMaker);
            maker.transform.position += Vector3.right * 0.2f;
            var makerLocal = _kit.Frame.InverseTransformPoint(maker.transform.position);
            var added = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.N), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok);
            yield return null;

            _lab.ReturnToTitle();
            yield return null;
            Assert.IsTrue(_lab.Title.IsOpen);
            Assert.IsFalse(_lab.InLab);
            Assert.IsTrue(ctx.Editor.Current.IsEmpty, "Start screen clears the lab");
            Assert.IsFalse(ctx.Editor.CanUndo);
            foreach (var tool in _kit.All) Assert.IsFalse(tool.IsOut, tool.Id + " stored");
            Assert.IsTrue(File.Exists(Path.Combine(_sessionDir, "lab-session.json")));
            Assert.IsNotNull(Button("Title Load Lab"), "Saved lab: Load Lab shown");

            // Load Lab lays the saved lab out in front of the user wherever they are now.
            Camera.main.transform.position += new Vector3(0.4f, 0, 0.2f);
            Button("Title Load Lab").Press();
            yield return null;
            Assert.IsTrue(_lab.InLab);
            Assert.AreEqual(GuideStep.Sandbox, ctx.Guide.Step);
            Assert.AreEqual(1, ctx.Editor.Current.Atoms.Count);
            Assert.AreEqual(Element.N, ctx.Editor.Current.Atoms[0].Element);
            Assert.IsTrue(maker.IsOut);
            Assert.AreEqual(0f, Vector3.Distance(makerLocal, _kit.Frame.InverseTransformPoint(maker.transform.position)), 1e-3f);
            Assert.IsTrue(_kit.IsOut(ToolId.Guide));

            // New Lab over a saved lab asks first, then starts empty.
            _lab.ReturnToTitle();
            yield return null;
            Button("Title New Lab").Press();
            yield return null;
            Assert.IsTrue(_lab.Title.IsOpen, "Confirmation shown");
            Button("Confirm Start New").Press();
            yield return null;
            Assert.IsTrue(_lab.InLab);
            Assert.IsTrue(ctx.Editor.Current.IsEmpty);
            Assert.IsFalse(maker.IsOut);
        }

        [UnityTest]
        public IEnumerator Settings_AreRememberedAndApplied()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Button("Title Settings").Press();
            yield return null;
            Button("Settings Menu hand").Press();
            Assert.IsTrue(_lab.Settings.LeftHanded);
            Assert.AreEqual(1, PlayerPrefs.GetInt(LabSettings.LeftHandedKey));
            Assert.IsTrue(_kit.Mirrored, "Default slots mirror");
            Assert.AreEqual("Right palm", Button("Settings Menu hand").Text);

            Button("Settings Guided intro").Press();
            Assert.IsFalse(_lab.Settings.Intro(false));

            float volume = _lab.Settings.Volume;
            _lab.Settings.Volume = 0.5f;
            Button("Settings Volume Down").Press();
            Assert.AreEqual(0.4f, AudioListener.volume, 1e-4f);

            Button("Settings Workbench").Press();
            Assert.IsTrue(_lab.Settings.Workbench);
            Button("Settings Back").Press();
            yield return null;

            Button("Title New Lab").Press();
            yield return Frames(3);
            Assert.AreEqual(GuideStep.Sandbox, _lab.Context.Guide.Step, "Intro off: free play");
            Assert.IsTrue(_kit.Bench.IsOn, "Workbench setting on");
        }

        [UnityTest]
        public IEnumerator Toolkit_TakeOutBringHerePutAway()
        {
            yield return Boot(SimulatedSurface.Denied);
            var maker = _kit.Get(ToolId.MatterMaker);
            _kit.TakeOut(ToolId.MatterMaker);
            Assert.IsTrue(maker.IsOut);
            var cam = Camera.main.transform;
            Assert.Less(Vector3.Distance(maker.transform.position, cam.position), 0.8f, "Appears within reach");
            Assert.Greater(Vector3.Dot(maker.transform.position - cam.position, cam.forward), 0f, "In front of the user");

            maker.transform.position += Vector3.right * 2f;
            _kit.TakeOut(ToolId.MatterMaker);
            Assert.Less(Vector3.Distance(maker.transform.position, cam.position), 0.8f, "Bring here");
            Assert.AreEqual(1, Object.FindObjectsByType<MatterMaker>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "One of each");

            _kit.PutAway(ToolId.MatterMaker);
            Assert.IsFalse(maker.IsOut);

            // Taking out a second tool slides it clear of the first.
            _kit.TakeOut(ToolId.MatterMaker);
            _kit.TakeOut(ToolId.ComparisonStand);
            var stand = _kit.Get(ToolId.ComparisonStand);
            var gap = maker.transform.position - stand.transform.position;
            gap.y = 0;
            Assert.Greater(gap.magnitude, 0.1f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DigitalBench_ToolsRestFloatAndLiftOff()
        {
            yield return Boot(SimulatedSurface.Denied);
            _lab.SetWorkbench(true);
            yield return Frames(3);
            var bench = _kit.Bench;
            Assert.IsTrue(bench.IsOn);
            Assert.AreEqual(BenchMode.Digital, bench.Mode, "Denied detection falls back to the digital bench");
            Assert.IsTrue(bench.CanConfirm);
            var maker = _kit.Get(ToolId.MatterMaker);
            _kit.TakeOut(ToolId.MatterMaker);

            // Nothing rests while the bench is still being placed.
            maker.transform.position = bench.transform.position + Vector3.up * 0.1f;
            _kit.Rest(maker);
            Assert.AreEqual(_lab.Context.LabRoot, maker.transform.parent);

            bench.ConfirmPlacement();
            maker.transform.position = bench.transform.position + bench.transform.right * 0.1f + Vector3.up * 0.12f;
            _kit.Rest(maker);
            Assert.AreEqual(bench.transform, maker.transform.parent, "Released over the bench: rests on it");
            yield return Frames(30);
            Assert.AreEqual(bench.transform.position.y, maker.transform.position.y, 1e-3f, "Sits on the top");

            // Resting tools ride along with the bench.
            var before = maker.transform.position;
            bench.transform.position += Vector3.forward * 0.2f;
            Assert.AreEqual(0.2f, Vector3.Distance(before, maker.transform.position), 1e-3f);

            // Lifted well above the bench it floats.
            maker.transform.position = bench.transform.position + Vector3.up * 0.5f;
            _kit.Rest(maker);
            Assert.AreEqual(_lab.Context.LabRoot, maker.transform.parent);

            // Workbench off: resting tools stay where they are, floating.
            maker.transform.position = bench.transform.position + Vector3.up * 0.05f;
            _kit.Rest(maker);
            yield return Frames(30);
            var resting = maker.transform.position;
            _lab.SetWorkbench(false);
            Assert.IsFalse(bench.IsOn);
            Assert.AreEqual(_lab.Context.LabRoot, maker.transform.parent);
            Assert.AreEqual(0f, Vector3.Distance(resting, maker.transform.position), 1e-4f);
            Assert.IsTrue(maker.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator DetectedTable_ToolRestsAnywhereOnTable()
        {
            yield return Boot(SimulatedSurface.Table);
            _lab.SetWorkbench(true);
            PokeButton useTable = null;
            for (int i = 0; i < 300 && (useTable == null || !useTable.gameObject.activeInHierarchy); i++)
            {
                foreach (var b in Object.FindObjectsByType<PokeButton>(FindObjectsSortMode.None))
                    if (b.name == "Use Table") useTable = b;
                yield return null;
            }
            Assert.IsNotNull(useTable, "Simulated table found");
            useTable.Press();
            yield return null;
            var bench = _kit.Bench;
            Assert.AreEqual(BenchMode.OnTable, bench.Mode);

            // The simulated desk is 1.2 m wide: a spot beyond the 0.9 m bench top is still on the table.
            var stand = _kit.Get(ToolId.ComparisonStand);
            _kit.TakeOut(ToolId.ComparisonStand);
            var plane = bench.transform.position;
            stand.transform.position = plane + bench.transform.right * 0.5f + Vector3.up * 0.1f;
            _kit.Rest(stand);
            Assert.AreEqual(bench.transform, stand.transform.parent);
            yield return Frames(30);
            Assert.AreEqual(bench.transform.position.y, stand.transform.position.y, 2e-3f);
        }

        [UnityTest]
        public IEnumerator Recenter_MovesFrameAndFloatingTools()
        {
            yield return Boot(SimulatedSurface.Denied);
            var table = _kit.Get(ToolId.PeriodicTable);
            var offset = table.transform.position - _kit.Frame.position;
            var cam = Camera.main.transform;
            cam.position += new Vector3(0.5f, 0, 0.3f);
            SimulatedSurfaceSource.Active.Recenter();
            yield return Frames(2);
            Assert.AreEqual(0f, Vector3.Distance(table.transform.position - _kit.Frame.position, offset), 1e-3f);
            var expected = cam.position + Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized * 0.5f + Vector3.down * 0.38f;
            Assert.AreEqual(0f, Vector3.Distance(expected, _kit.Frame.position), 1e-3f);
        }
    }
}
#endif
