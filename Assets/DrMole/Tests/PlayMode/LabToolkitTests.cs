#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using DrMole.App;
using DrMole.Application;
using DrMole.Domain;
using DrMole.Interaction;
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
        static readonly string[] Prefs = { LabSettings.WorkbenchKey, LabSettings.LeftHandedKey, LabSettings.IntroKey, LabSettings.NameLabelsKey,
            LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.LargeTextKey, LabSettings.ReducedMotionKey,
            LabSettings.SeatedKey, LabSettings.ShortReachKey, LabSettings.ElectronViewKey, LabSettings.MutedKey, LabSettings.HapticsKey, LabSettings.CelebrationsKey, LabSettings.VirtualLabKey,
            LabSettings.CaptionSizeKey, LabSettings.OcclusionKey, LabSettings.RememberSpotKey };
        static readonly string[] Levels = { LabSettings.EffectsVolumeKey, LabSettings.AmbienceVolumeKey, LabSettings.WorkHeightKey };
        float[] _savedLevels;

        SimulatedSurface _savedSurface;
        int[] _savedPrefs;
        float _savedVolume;
        string _sessionDir;
        LabBootstrap _lab;
        Toolkit _kit;

        // Boots to the start screen with a throwaway session folder and the intro on, so runs never touch
        // the developer's saved lab or depend on whether this machine finished the intro.
        IEnumerator BootToTitle(SimulatedSurface surface, string sessionDirectory = null)
        {
            _savedSurface = SimulatedSurfaceSource.EditorMode;
            _savedPrefs = new int[Prefs.Length];
            for (int i = 0; i < Prefs.Length; i++) _savedPrefs[i] = PlayerPrefs.GetInt(Prefs[i], -1);
            _savedVolume = PlayerPrefs.GetFloat(LabSettings.VolumeKey, 1f);
            _savedLevels = Levels.Select(k => PlayerPrefs.GetFloat(k, -999f)).ToArray();
            foreach (var key in Levels) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.DeleteKey(LabSettings.MutedKey);
            PlayerPrefs.DeleteKey(LabSettings.HapticsKey);
            PlayerPrefs.DeleteKey(LabSettings.CelebrationsKey);
            PlayerPrefs.DeleteKey(LabSettings.VirtualLabKey);
            foreach (var key in new[] { LabSettings.CaptionSizeKey, LabSettings.OcclusionKey, LabSettings.RememberSpotKey }) PlayerPrefs.DeleteKey(key);
            SimulatedSurfaceSource.EditorMode = surface;
            PlayerPrefs.SetInt(LabSettings.WorkbenchKey, 0);
            PlayerPrefs.SetInt(LabSettings.LeftHandedKey, 0);
            PlayerPrefs.SetInt(LabSettings.IntroKey, 1);
            PlayerPrefs.SetInt(LabSettings.NameLabelsKey, 0);
            foreach (var key in new[] { LabSettings.HintsKey, LabSettings.HintsDoneKey, LabSettings.LargeTextKey,
                         LabSettings.ReducedMotionKey, LabSettings.SeatedKey, LabSettings.ShortReachKey })
                PlayerPrefs.DeleteKey(key);
            _sessionDir = Path.Combine(Path.GetTempPath(), "drmole-labsession-" + System.Guid.NewGuid().ToString("N"));
            LabBootstrap.SessionDirectoryOverride = sessionDirectory ?? _sessionDir;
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
            LabBootstrap.AnchorsOverride = null;
            LabBootstrap.DepthOverride = null;
            Shapes.CaptionScale = 1f;
            // Plain tests never booted the lab and saved nothing.
            if (_savedPrefs == null) return;
            for (int i = 0; i < Prefs.Length; i++)
            {
                if (_savedPrefs[i] < 0) PlayerPrefs.DeleteKey(Prefs[i]);
                else PlayerPrefs.SetInt(Prefs[i], _savedPrefs[i]);
            }
            PlayerPrefs.SetFloat(LabSettings.VolumeKey, _savedVolume);
            AudioListener.volume = _savedVolume;
            for (int i = 0; i < Levels.Length; i++)
            {
                if (_savedLevels[i] < -900f) PlayerPrefs.DeleteKey(Levels[i]);
                else PlayerPrefs.SetFloat(Levels[i], _savedLevels[i]);
            }
            LabAudio.Effects = 1f;
            LabAudio.Ambience = 1f;
            LabHaptics.Enabled = true;
            if (Directory.Exists(_sessionDir)) Directory.Delete(_sessionDir, true);
            _savedPrefs = null;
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

        // F06: the lens inspects live workspace models (named or not); overlays never take a collider.
        [UnityTest]
        public IEnumerator WhyLens_InspectsWorkspaceModels_WithOverlaysAndHints()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var first = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("methanol").Graph), ctx.Editor.Current.Revision);
            var second = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("methanol").Graph), ctx.Editor.Current.Revision);
            Assert.IsTrue(first.Ok && second.Ok);
            yield return Frames(2);
            for (int i = 0; i < 240 && ctx.Workspace.Relaxing; i++) yield return null;
            Assert.IsFalse(ctx.Workspace.Relaxing);

            _kit.TakeOut(ToolId.WhyLens);
            yield return Frames(2);
            var lens = Object.FindFirstObjectByType<WhyLens>();
            Assert.IsNotNull(lens, "lens out");
            lens.enabled = false; // drive the inspector directly instead of a tracked hand
            var a = ctx.Workspace.Models.First(m => m.Contains(first.CreatedIds[0]));
            var b = ctx.Workspace.Models.First(m => m.Contains(second.CreatedIds[0]));
            // Place the second methanol's O on the first's O-H line, 1.9 A past the H (display scale): a hydrogen-bond
            // geometry (H...O below the 2.72 A van der Waals sum, O-H...O 180 degrees).
            var graph = ctx.Editor.Current;
            AtomView Find(ModelView m, Element e) => m.Atoms.First(v => graph.FindAtom(v.AtomId).Element == e);
            var oA = Find(a, Element.O);
            var hA = a.Atoms.First(v => graph.FindAtom(v.AtomId).Element == Element.H && graph.FindBondBetween(v.AtomId, oA.AtomId) != null);
            var oB = Find(b, Element.O);
            var frame = a.transform.parent;
            Vector3 oLocal = frame.InverseTransformPoint(oA.transform.position), hLocal = frame.InverseTransformPoint(hA.transform.position);
            var target = frame.TransformPoint(hLocal + (hLocal - oLocal).normalized * 1.9f * LabMetrics.MetersPerAngstrom);
            b.transform.position += target - oB.transform.position;
            int colliders = a.GetComponentsInChildren<Collider>().Length;

            lens.Inspector.Show(a);
            yield return null;
            Assert.AreEqual(2, lens.Inspector.LonePairLobes, "oxygen lone pairs");
            Assert.Greater(lens.Inspector.PolarityArrows, 0);
            Assert.Greater(lens.Inspector.HydrogenBondHints, 0, "O-H donor to the neighbor's O");
            StringAssert.Contains("est. H···O 1.9 Å, 180°", lens.Inspector.CardText);
            var card = lens.Inspector.CardText;
            StringAssert.Contains("Methanol", card);
            StringAssert.Contains("Polarity: polar", card);
            StringAssert.Contains("est.", card);
            StringAssert.Contains("ref.", card);
            StringAssert.Contains("hydrogen bonds", card);
            Assert.AreEqual(colliders, a.GetComponentsInChildren<Collider>().Length, "overlay adds no colliders");
            Assert.IsTrue(a.Grab.enabled || a.Docked, "model stays grabbable");

            // Pulled out of contact: no hint, whatever the screen distance used to allow.
            b.transform.position += (b.Centroid() - a.Centroid()).normalized * 0.2f;
            lens.Inspector.Show(a);
            Assert.AreEqual(0, lens.Inspector.HydrogenBondHints, "beyond the van der Waals contact");

            // Unnamed structures are inspected too; open sites leave polarity unestimated.
            var o = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            var h = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.H), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            lens.Inspector.Show(ctx.Workspace.Models.First(m => m.Contains(o)));
            StringAssert.Contains("Unnamed", lens.Inspector.CardText);
            StringAssert.Contains("not estimated", lens.Inspector.CardText);

            lens.Inspector.Show(null);
            Assert.AreEqual("", lens.Inspector.CardText);
            Assert.AreEqual(0, lens.Inspector.LonePairLobes);
        }

        // The chamber draws whichever heatable liquid its sample is, and names it in the readout.
        [UnityTest]
        public IEnumerator ThermalChamber_DrawsTheSampleCompound()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.TakeOut(ToolId.ThermalChamber);
            yield return Frames(2);
            var chamber = Object.FindFirstObjectByType<ThermalChamber>();
            Assert.IsNotNull(chamber);
            Assert.AreEqual("water", chamber.Field.CompoundId);

            var added = ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("acetone").Graph), ctx.Editor.Current.Revision);
            yield return Frames(2);
            var made = ctx.Samples.Create(ctx.Editor.Current.ComponentOf(added.CreatedIds[0]), "room");
            Assert.IsTrue(made.Ok, made.Detail);
            chamber.Show(made.Sample.Id);
            yield return Frames(2);
            Assert.AreEqual("acetone", chamber.Field.CompoundId);
            int atoms = 0;
            foreach (Transform child in chamber.Field.Representative) if (child.name != "Bond") atoms++;
            Assert.AreEqual(10, atoms, "C3H6O drawn");
            StringAssert.Contains("Acetone sample", chamber.ReadoutText);
            StringAssert.Contains("Liquid", chamber.ReadoutText);

            Assert.IsTrue(ctx.Samples.SetTemperature(made.Sample.Id, 340).Ok);
            yield return Frames(2);
            StringAssert.Contains("Acetone vapor", chamber.ReadoutText);
        }

        // CHEMISTRY G2: the live model bends from the chemistry rules, not the catalog. Atoms start in a line
        // (default slots); the solver gives the ideal AX2E2 angle, distinct from the catalog's measured 104.5.
        [UnityTest]
        public IEnumerator Water_RelaxesFromRules_NotCatalogConformer()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var o = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            var h1 = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.H), ctx.Editor.Current.Revision).CreatedIds[0];
            var h2 = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.H), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h1), ctx.Editor.Current.Revision).Ok);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h2), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            for (int i = 0; i < 120 && ctx.Workspace.Relaxing; i++) yield return null;
            Assert.IsFalse(ctx.Workspace.Relaxing, "geometry finished within its frame budget");
            yield return new WaitForSecondsRealtime(1.5f);

            var model = ctx.Workspace.Models.First(m => m.Contains(o));
            Vector3 P(string id) => model.Atoms.First(a => a.AtomId == id).transform.localPosition;
            float angle = Vector3.Angle(P(h1) - P(o), P(h2) - P(o));
            Assert.AreEqual(109.47f, angle, 1f);
            Assert.AreEqual(0.95f * LabMetrics.MetersPerAngstrom, (P(h1) - P(o)).magnitude, 0.002f);
        }

        // CHEMISTRY "Application": on the cradle, two taps on free sites close a ring through the join validator;
        // holding a pinch on a ring bond previews and removes exactly that bond; a short pinch still changes order.
        [UnityTest]
        public IEnumerator Cradle_TapsCloseRing_AndHeldPinchRemovesRingBond()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.TakeOut(ToolId.Cradle);
            string Add(Element e) => ctx.Editor.Apply(new GraphCommand.AddAtom(e), ctx.Editor.Current.Revision).CreatedIds[0];
            void Bond(string a, string b) => Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(a, b), ctx.Editor.Current.Revision).Ok);
            // H2C-CH2-CH2 chain: each end carbon has one free site.
            var c = new[] { Add(Element.C), Add(Element.C), Add(Element.C) };
            Bond(c[0], c[1]);
            Bond(c[1], c[2]);
            foreach (var carbon in c)
                for (int k = 0; k < 2; k++) Bond(carbon, Add(Element.H));
            yield return Frames(2);
            ctx.Workspace.DockModelOf(c[0]);
            yield return Frames(2);
            Assert.IsTrue(ctx.Workspace.HasDocked);

            ctx.Workspace.TapAtom(c[0]);
            Assert.AreEqual(c[0], ctx.Workspace.RingStart);
            ctx.Workspace.TapAtom(c[2]);
            yield return Frames(2);
            var ring = ctx.Editor.Current.FindBondBetween(c[0], c[2]);
            Assert.IsNotNull(ring, "second tap closes the ring");
            Assert.IsNull(ctx.Workspace.RingStart);
            Assert.AreEqual(1, ctx.Editor.Current.Components().Count);

            // A short pinch is an order change (refused here: the ring carbons are full), not a removal.
            ctx.Workspace.BeginBondPress(ring.Id);
            yield return Frames(2);
            ctx.Workspace.EndBondPress(ring.Id);
            yield return Frames(3);
            Assert.IsNotNull(ctx.Editor.Current.FindBond(ring.Id));

            int atoms = ctx.Editor.Current.Atoms.Count;
            ctx.Workspace.BeginBondPress(ring.Id);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(PreviewKind.Detach, ctx.Gate.Active?.Kind, "held pinch previews the removal");
            Assert.AreEqual(ring.Id, ctx.Gate.Active.BondId);
            ctx.Workspace.EndBondPress(ring.Id);
            yield return Frames(2);
            Assert.IsNull(ctx.Editor.Current.FindBond(ring.Id), "release removes exactly that bond");
            Assert.AreEqual(atoms, ctx.Editor.Current.Atoms.Count, "atoms are kept");
            Assert.IsNotNull(ctx.Editor.Current.FindBondBetween(c[0], c[1]));
        }

        // CHEMISTRY "Stereochemistry": a tap on a settled stereocenter fixes the shown configuration, the next
        // mirrors it (and the model follows), the next releases it.
        [UnityTest]
        public IEnumerator Cradle_TapCyclesStereoCenter()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.TakeOut(ToolId.Cradle);
            string Add(Element e) => ctx.Editor.Apply(new GraphCommand.AddAtom(e), ctx.Editor.Current.Revision).CreatedIds[0];
            var center = Add(Element.C);
            foreach (var e in new[] { Element.H, Element.F, Element.Cl, Element.Br })
                Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(center, Add(e)), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            ctx.Workspace.DockModelOf(center);
            for (int i = 0; i < 120 && ctx.Workspace.Relaxing; i++) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);

            int Shown()
            {
                var model = ctx.Workspace.Models.First(m => m.Contains(center));
                var p = model.Atoms.ToDictionary(a => a.AtomId, a => new Vec3(a.transform.localPosition.x, a.transform.localPosition.y, a.transform.localPosition.z));
                return StereoRules.Measure(StereoRules.UnitAt(ctx.Editor.Current, center), p);
            }
            int before = Shown();
            Assert.AreNotEqual(0, before);
            ctx.Workspace.TapAtom(center);
            yield return Frames(2);
            Assert.AreEqual(before, ctx.Editor.Current.FindStereo(center).Sign, "fixed as shown");
            Assert.IsTrue(ctx.Workspace.Models.First(m => m.Contains(center)).Atoms.First(a => a.AtomId == center).StereoMarked);

            ctx.Workspace.TapAtom(center);
            yield return Frames(2);
            Assert.AreEqual(-before, ctx.Editor.Current.FindStereo(center).Sign, "mirrored");
            for (int i = 0; i < 120 && ctx.Workspace.Relaxing; i++) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(-before, Shown(), "the model follows the mirrored configuration");

            ctx.Workspace.TapAtom(center);
            yield return Frames(2);
            Assert.IsNull(ctx.Editor.Current.FindStereo(center), "third tap releases it");
        }

        // CHEMISTRY G2: an edit re-solves only the model it changed; a settled model elsewhere keeps its pose.
        [UnityTest]
        public IEnumerator Edit_ResolvesOnlyTheEditedModel()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            string Add(Element e) => ctx.Editor.Apply(new GraphCommand.AddAtom(e), ctx.Editor.Current.Revision).CreatedIds[0];
            var o = Add(Element.O);
            var h1 = Add(Element.H);
            var h2 = Add(Element.H);
            var c = Add(Element.C);
            var h3 = Add(Element.H);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h1), ctx.Editor.Current.Revision).Ok);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h2), ctx.Editor.Current.Revision).Ok);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(c, h3), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            for (int i = 0; i < 120 && ctx.Workspace.Relaxing; i++) yield return null;
            Assert.IsFalse(ctx.Workspace.Relaxing);
            yield return new WaitForSecondsRealtime(1.5f);

            var water = ctx.Workspace.Models.First(m => m.Contains(o));
            var before = water.Atoms.Select(a => a.transform.position).ToArray();
            int starts = ctx.Workspace.GeometryStarts;
            var h4 = Add(Element.H);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(c, h4), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            Assert.AreEqual(starts + 1, ctx.Workspace.GeometryStarts, "only the edited CH2 model is solved again");
            for (int i = 0; i < 120 && ctx.Workspace.Relaxing; i++) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            water = ctx.Workspace.Models.First(m => m.Contains(o));
            var after = water.Atoms.Select(a => a.transform.position).ToArray();
            for (int i = 0; i < before.Length; i++) Assert.Less((after[i] - before[i]).magnitude, 1e-4f);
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
            // Back in the sandbox: the next F09 hint, or free play once hints are done or hidden.
            Assert.That(caption.text.Contains("Free play") || caption.text.Contains("Tip "), caption.text);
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

            // F11: the edit is immediate; a cosmetic replay breaks the H-H and O=O bonds, moves all six atoms and
            // grows the O-H bonds, with the real water models hidden until it lands.
            var animation = _kit.Get(ToolId.ReactionStation).GetComponent<ReactionStation>().Animation;
            Assert.IsTrue(animation.Playing, "Reaction replay plays");
            Assert.AreEqual(6, animation.GhostCount, "Every reactant atom travels");
            bool ProductsHidden() => ctx.Workspace.Models.Where(m => m.Atoms.Any(atom => atom.Element == Element.O))
                .SelectMany(m => m.GetComponentsInChildren<Renderer>()).All(r => !r.enabled);
            Assert.IsTrue(ProductsHidden(), "Water models hidden while the replay plays");
            yield return new WaitForSeconds(ReactionAnimation.Duration + 0.2f);
            Assert.IsFalse(animation.Playing);
            Assert.IsFalse(ProductsHidden(), "Water models shown after the replay");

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
            var menu = Object.FindFirstObjectByType<HandMenu>();
            BubbleButton entry = null;
            for (int page = 0; page < menu.PageCount; page++)
            {
                entry = menu.GetComponentsInChildren<BubbleButton>().FirstOrDefault(b => b.name == "Menu " + label);
                if (entry != null) break;
                menu.NextPage();
                yield return Frames(1);
            }
            Assert.IsNotNull(entry, label + " shown on the palm menu");
            entry.Press();
            yield return new WaitForSecondsRealtime(.4f);
        }

        [UnityTest]
        public IEnumerator BubbleMenu_UsesShippedArtAndPages_AndInvokesRealUndoRedoReset()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            yield return Frames(2);
            Assert.IsNotNull(ctx.Trash, "Contextual trash is composed into the running app.");
            Assert.IsTrue(ctx.Trash.gameObject.activeInHierarchy);
            Button("Menu Toggle").Press();
            yield return Frames(2);
            var menu = Object.FindFirstObjectByType<HandMenu>();
            Assert.Greater(menu.PageCount, 1, "All contextual actions remain reachable at readable target sizes.");
            var visibleNames = new System.Collections.Generic.HashSet<string>();
            CaptureBubbleMenu(menu);
            for (int page = 0; page < menu.PageCount; page++)
            {
                var buttons = menu.GetComponentsInChildren<BubbleButton>();
                Assert.LessOrEqual(buttons.Length, 10, "At most eight actions plus two paging controls.");
                foreach (var button in buttons)
                {
                    Assert.IsNotNull(button.Visual);
                    visibleNames.Add(button.name);
                }
                menu.NextPage();
                yield return Frames(1);
            }
            foreach (var label in new[] { "Toolkit", "Undo", "Reset", "Save discovery", "Main menu", "Swap hands" })
                Assert.Contains("Menu " + label, visibleNames.ToArray());
            menu.Close();
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            yield return Menu("Undo");
            Assert.IsTrue(ctx.Editor.Current.IsEmpty);
            yield return Menu("Redo");
            Assert.AreEqual(1, ctx.Editor.Current.Atoms.Count);
            yield return Menu("Reset");
            Assert.IsTrue(ctx.Editor.Current.IsEmpty);
            _lab.ReturnToTitle();
            Assert.IsFalse(ctx.Trash.gameObject.activeInHierarchy, "No deletion target on the title screen.");
        }

        static void CaptureBubbleMenu(HandMenu menu)
        {
            var buttons = menu.GetComponentsInChildren<BubbleButton>();
            var bounds = new Bounds(buttons[0].transform.position, Vector3.one * .08f);
            foreach (var button in buttons) bounds.Encapsulate(new Bounds(button.transform.position, Vector3.one * .08f));
            var go = new GameObject("Live bubble menu evidence camera");
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.025f, .04f, .05f);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.extents.y + .06f, .22f);
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 2f;
            camera.transform.position = bounds.center - buttons[0].transform.forward * .65f;
            camera.transform.LookAt(bounds.center);
            var target = new RenderTexture(1280, 900, 24);
            var texture = new Texture2D(1280, 900, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1280, 900), 0, 0);
                texture.Apply();
                Directory.CreateDirectory("artifacts/bubble-menu/integration");
                File.WriteAllBytes("artifacts/bubble-menu/integration/live-menu.png", texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(go);
            }
        }

        static TMPro.TextMeshPro GuideCaption() =>
            GameObject.Find("Guide Panel").transform.Find("Face/Caption").GetComponent<TMPro.TextMeshPro>();

        [UnityTest]
        public IEnumerator SodiumChloride_IonicLinkAndCharges()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            var na = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Na, 1), ctx.Editor.Current.Revision).CreatedIds[0];
            var cl = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Cl, -1), ctx.Editor.Current.Revision).CreatedIds[0];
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
                    if (symbol.text == "Cl<sup>-</sup>") clMinus = true;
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
            var na = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Na, 1), ctx.Editor.Current.Revision).CreatedIds[0];
            var cl = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.Cl, -1), ctx.Editor.Current.Revision).CreatedIds[0];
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

        // F19 performance harness: the 128-atom load is built and measured with electrons off then on.
        [UnityTest]
        public IEnumerator StressRun_Builds128AtomsAndReportsElectronsOffAndOn()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            var run = _lab.gameObject.AddComponent<StressRun>();
            run.Lab = _lab;
            run.PhaseWarmup = 0.2f;
            run.PhaseSeconds = 0.5f;
            run.Cycles = 1;
            run.ReportFolder = _sessionDir;
            for (float t = 0f; t < 60f && !run.Done; t += Time.unscaledDeltaTime) yield return null;
            Assert.IsTrue(run.Done, "Stress run finished");
            Assert.IsTrue(File.Exists(run.ReportPath), "Report written");
            Assert.AreEqual(2, run.PhaseCount);
            var off = run.Phase(0);
            var on = run.Phase(1);
            Assert.AreEqual("electrons-off", off.phase);
            Assert.AreEqual("electrons-on", on.phase);
            Assert.AreEqual(128, on.atoms, "CHEMISTRY engineering load");
            Assert.AreEqual(4, on.models);
            Assert.AreEqual(0, off.dots, "No overlay while off");
            // Two C10H22 (62 valence electrons) and two C10H20O2 (72); core shells on every C and O.
            Assert.AreEqual(2 * 62 + 2 * 72, on.dots);
            Assert.AreEqual(44, on.coreShells);
            Assert.Greater(on.frames, 0);
            Assert.IsFalse(_lab.Context.Workspace.ShowElectrons, "Run ends with the view off");
        }

        // F19: Settings > Electrons shows clouds and dots on every model; joining moves one electron from each atom
        // into the new shared pair; turning it off removes the overlay and restores atom size.
        [UnityTest]
        public IEnumerator ElectronView_TogglesAndAnimatesBondFormation()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Button("Title Settings").Press();
            Assert.AreEqual("Off", Button("Settings Electrons").Text);
            Button("Settings Electrons").Press();
            Assert.IsTrue(_lab.Settings.ElectronView);
            Button("Settings Back").Press();
            _lab.NewLab();
            yield return null;
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            Assert.IsTrue(ctx.Workspace.ShowElectrons);
            var o = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            var h1 = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.H), ctx.Editor.Current.Revision).CreatedIds[0];
            var h2 = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.H), ctx.Editor.Current.Revision).CreatedIds[0];
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h1), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddBond(o, h2), ctx.Editor.Current.Revision).Ok);
            yield return Frames(2);

            ElectronOverlay water = null;
            foreach (var model in ctx.Workspace.Models)
                if (model.Contains(o)) water = model.Electrons;
            Assert.IsNotNull(water, "Overlay on the model");
            Assert.AreEqual(8, water.DotCount, "Water: 8 valence electrons");
            Assert.AreEqual(1, water.CoreShells, "Only O has core electrons");
            Assert.AreEqual(2, water.Moving, "One electron from O and one from H fly into the new O-H pair");
            yield return new WaitForSeconds(ElectronOverlay.MoveDuration + 0.2f);
            Assert.AreEqual(0, water.Moving, "Transition completes");
            foreach (var model in ctx.Workspace.Models)
                foreach (var atom in model.Atoms) Assert.AreEqual(ElectronOverlay.NucleusScale, atom.NucleusScale);

            _lab.Settings.ElectronView = false;
            yield return null;
            Assert.IsFalse(ctx.Workspace.ShowElectrons);
            foreach (var model in ctx.Workspace.Models)
            {
                Assert.IsNull(model.Electrons, "Overlay removed");
                foreach (var atom in model.Atoms) Assert.AreEqual(1f, atom.NucleusScale);
            }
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

            Button("Settings Water tour").Press();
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

        // F14: the Sound page sets effects and ambience levels, mute and vibration; lab actions play their cues and
        // the room tone runs only while a lab is open.
        [UnityTest]
        public IEnumerator SoundSettings_LevelsMuteCuesAndAmbience()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Assert.IsFalse(_lab.Ambience.Playing, "No room tone on the start screen");
            Button("Title Settings").Press();
            yield return null;
            Button("Settings Sound").Press();
            yield return null;
            Assert.AreEqual("Off", Button("Settings Mute").Text);
            Assert.AreEqual("On", Button("Settings Vibration").Text);
            Button("Sound Effects Down").Press();
            Assert.AreEqual(0.9f, _lab.Settings.EffectsVolume, 1e-4f);
            Assert.AreEqual(0.9f, LabAudio.Effects, 1e-4f);
            yield return new WaitForSecondsRealtime(0.4f);
            Button("Sound Ambience Down").Press();
            Assert.AreEqual(0.9f, LabAudio.Ambience, 1e-4f);

            float master = _lab.Settings.Volume;
            Button("Settings Mute").Press();
            Assert.AreEqual(0f, AudioListener.volume, "Muted");
            Assert.AreEqual(master, _lab.Settings.Volume, 1e-4f, "Mute keeps the level");
            Assert.AreEqual("Muted", Button("Settings Mute").Text);
            yield return new WaitForSecondsRealtime(0.4f);
            Button("Settings Mute").Press();
            Assert.AreEqual(master, AudioListener.volume, 1e-4f, "Unmuted");
            Button("Settings Vibration").Press();
            Assert.IsFalse(LabHaptics.Enabled);
            Assert.AreEqual(0, PlayerPrefs.GetInt(LabSettings.HapticsKey));
            Button("Sound Back").Press();
            yield return new WaitForSecondsRealtime(0.4f);
            Button("Settings Back").Press();
            yield return null;

            Button("Title New Lab").Press();
            yield return Frames(3);
            Assert.IsTrue(_lab.Ambience.Playing, "Room tone while the lab is open");
            int played = LabAudio.Played;
            LabAudio.Play(SoundCue.Sample, Vector3.zero);
            Assert.AreEqual(SoundCue.Sample, LabAudio.LastCue);
            Assert.Greater(LabAudio.Played, played);
            foreach (SoundCue cue in System.Enum.GetValues(typeof(SoundCue)))
                Assert.Greater(LabAudio.Clip(cue).length, 0f, cue + " has a sound");
            Assert.AreEqual(8f, LabAudio.AmbienceLoop().length, 0.01f, "Seamless eight-second room tone");
            _lab.ReturnToTitle();
            yield return null;
            Assert.IsFalse(_lab.Ambience.Playing, "Room tone stops at the start screen");
        }

        // F02: Search on the table opens the poke keyboard; the typed query rings the matching tiles and opens the best
        // match on the element panel; Clear removes the rings.
        [UnityTest]
        public IEnumerator PeriodicTable_SearchByKeyboard()
        {
            yield return Boot(SimulatedSurface.Denied);
            var table = _kit.Get(ToolId.PeriodicTable).GetComponent<PeriodicTable>();
            Button("Table Search").Press();
            yield return null;
            Assert.IsTrue(table.Keyboard.IsOpen, "Keyboard opens");
            foreach (var c in "sod") table.Keyboard.Type(c);
            table.Keyboard.Submit();
            yield return null;
            Assert.AreEqual("Sod", table.Query);
            Assert.AreEqual(1, table.Matches.Count);
            Assert.AreEqual("Na", table.Matches[0].Symbol);
            Assert.IsTrue(table.Panel.IsOpen, "Best match opens on the panel");
            Assert.AreEqual("Clear", Button("Table Search").Text);
            Assert.AreEqual(1, table.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Match ")), "One ring shown");

            table.Search("n");
            Assert.Greater(table.Matches.Count, 3);
            Assert.AreEqual("N", table.Matches[0].Symbol);
            yield return new WaitForSecondsRealtime(0.4f);
            Button("Table Search").Press();
            yield return null;
            Assert.IsNull(table.Query, "Cleared");
            Assert.AreEqual(0, table.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Match ")));
            Assert.AreEqual("Search", Button("Table Search").Text);
        }

        // F07: the stand compares any two catalog compounds (arrows), steps through same-formula pairs (Isomers) and
        // sets a fixed stereocenter beside its mirror image with opposite R/S.
        [UnityTest]
        public IEnumerator ComparisonStand_AnyPairIsomersAndMirror()
        {
            yield return Boot(SimulatedSurface.Denied);
            _lab.Context.Guide.Skip();
            _kit.Ensure(ToolId.ComparisonStand);
            var stand = _kit.Get(ToolId.ComparisonStand).GetComponent<ComparisonStand>();
            var ctx = _lab.Context;
            Assert.AreEqual(new[] { "ethanol", "dimethyl-ether" }, stand.Chosen.ToArray(), "CHEM04 pair by default");
            Assert.IsTrue(stand.IsomerPairs.Any(p => p.a == "cis-but-2-ene" && p.b == "trans-but-2-ene"));

            Button("Stand Load").Press();
            yield return Frames(3);
            Assert.AreEqual(StructureRelation.StructuralIsomers, stand.Relation);
            Assert.AreEqual(2, ctx.Editor.Current.Components().Count);

            // Any catalog pair: the arrows choose, Load replaces the stand's earlier models.
            stand.Choose("water", "methane");
            stand.Load();
            yield return Frames(3);
            Assert.AreEqual(StructureRelation.Different, stand.Relation);
            Assert.AreEqual(2, ctx.Editor.Current.Components().Count, "Earlier stand models replaced");
            foreach (var id in stand.SampleIds) Assert.IsNotNull(ctx.Samples.Find(id), "A sample per slot");
            var before = stand.Chosen[1];
            Button("Stand B Next").Press();
            Assert.AreNotEqual(before, stand.Chosen[1]);

            stand.Choose("cis-but-2-ene", "trans-but-2-ene");
            stand.Load();
            yield return Frames(3);
            Assert.AreEqual(StructureRelation.Stereoisomers, stand.Relation);
            StringAssert.Contains("(Z)", stand.Status);
            StringAssert.Contains("(E)", stand.Status);

            // Mirror: a fixed stereocenter and its mirror image.
            ctx.Editor.Apply(new GraphCommand.Reset(), ctx.Editor.Current.Revision);
            var chiral = new MolecularGraph(
                new[] { new Atom("C", Element.C), new Atom("H", Element.H), new Atom("F", Element.F), new Atom("Cl", Element.Cl), new Atom("Br", Element.Br) },
                new[] { new Bond("1", "C", "H"), new Bond("2", "C", "F"), new Bond("3", "C", "Cl"), new Bond("4", "C", "Br") },
                new[] { new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, 1) });
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(chiral), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            Button("Stand Mirror").Press();
            yield return Frames(3);
            Assert.AreEqual(StructureRelation.MirrorImages, stand.Relation, stand.Status);
            var descriptors = ctx.Editor.Current.Components().Select(m => WorkspacePresenter.StereoDescriptors(m)).ToArray();
            CollectionAssert.AreEquivalent(new[] { "(R)", "(S)" }, descriptors);
            StringAssert.Contains("Mirror images", stand.Status);
        }

        // F04: every catalog compound makes a sample (reference-phase ones stay at 25 °C in the chamber, dial off), and a
        // complete model outside the catalog is described with its formula and any catalog compound with the same atoms.
        [UnityTest]
        public IEnumerator MatterMaker_ReferenceSamplesAndNotInCatalog()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.MatterMaker);
            _kit.Ensure(ToolId.ThermalChamber);
            var maker = _kit.Get(ToolId.MatterMaker).GetComponent<MatterMaker>();
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            yield return Frames(2);

            IEnumerator RestOnPad(MolecularGraph graph)
            {
                ctx.Editor.Apply(new GraphCommand.Reset(), ctx.Editor.Current.Revision);
                var added = ctx.Editor.Apply(new GraphCommand.AddModel(graph), ctx.Editor.Current.Revision);
                Assert.IsTrue(added.Ok, added.Detail);
                var pad = maker.transform.position + maker.transform.up * 0.06f;
                int i = 0;
                foreach (var id in added.IdMap.Values) ctx.Workspace.SetPose(id, pad + new Vector3(0.01f * (i++ % 3), 0.01f * (i / 3), 0));
                yield return new WaitForSecondsRealtime(1.5f);
            }

            var methane = ctx.Content.Catalog.Find("methane").Graph;
            yield return RestOnPad(methane);
            Assert.IsNotNull(maker.SampleId, maker.Status);
            Assert.AreEqual("methane", ctx.Samples.Find(maker.SampleId).CompoundId);
            StringAssert.Contains("Reference sample", chamber.ReadoutText);
            StringAssert.Contains("gas", maker.Status);

            var sulfur = ctx.Content.Catalog.Find("sulfur").Graph;
            yield return RestOnPad(sulfur);
            Assert.AreEqual("sulfur", ctx.Samples.Find(maker.SampleId).CompoundId);
            StringAssert.Contains("Solid", chamber.ReadoutText);
            Assert.IsTrue(chamber.Field.Solid, "Packed solid in the chamber");

            // Propanal, CH3-CH2-CHO: complete, not in the catalog, same atoms as acetone.
            var propanal = new MolecularGraph(
                new[] { new Atom("C1", Element.C), new Atom("C2", Element.C), new Atom("C3", Element.C), new Atom("O", Element.O),
                        new Atom("a", Element.H), new Atom("b", Element.H), new Atom("c", Element.H), new Atom("d", Element.H),
                        new Atom("e", Element.H), new Atom("f", Element.H) },
                new[] { new Bond("1", "C1", "C2"), new Bond("2", "C2", "C3"), new Bond("3", "C3", "O", 2), new Bond("4", "C1", "a"),
                        new Bond("5", "C1", "b"), new Bond("6", "C1", "c"), new Bond("7", "C2", "d"), new Bond("8", "C2", "e"), new Bond("9", "C3", "f") });
            var before = maker.SampleId;
            yield return RestOnPad(propanal);
            StringAssert.Contains("Not in the catalog", maker.Status);
            StringAssert.Contains("C3H6O", maker.Status);
            StringAssert.Contains("Acetone", maker.Status);
            Assert.AreEqual(before, maker.SampleId, "No sample from an uncatalogued model");
        }

        // F12: a compound made in the lab (here by a reaction) joins the compound log once, with a note and chime; the
        // start screen shows the count and the log lists names for found compounds and formulas for the rest.
        [UnityTest]
        public IEnumerator CompoundLog_CelebratesOnceAndShowsOnStartScreen()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ReactionStation);
            yield return Frames(2);
            Assert.IsFalse(ctx.Discoveries.IsFound("water"));
            Button("Reaction Load").Press();
            yield return Frames(3);
            Assert.IsFalse(ctx.Discoveries.IsFound("hydrogen"), "Prepared reactants are not counted");
            yield return new WaitForSecondsRealtime(0.6f);
            Button("Reaction Run").Press();
            yield return Frames(4);
            Assert.IsTrue(ctx.Discoveries.IsFound("water"), "Reaction product joins the log");
            Assert.AreEqual(1, _lab.Celebrations, "One celebration");
            Assert.AreEqual(SoundCue.Celebrate, LabAudio.LastCue);

            ctx.Editor.Apply(new GraphCommand.Undo(), ctx.Editor.Current.Revision);
            yield return new WaitForSecondsRealtime(0.6f);
            Button("Reaction Run").Press();
            yield return Frames(4);
            Assert.AreEqual(1, _lab.Celebrations, "Already found: no second celebration");

            _lab.ReturnToTitle();
            yield return Frames(2);
            int total = ctx.Content.Catalog.Compounds.Count;
            StringAssert.Contains($"1 of {total}", Button("Title Compound Log").Text);
            Button("Title Compound Log").Press();
            yield return Frames(2);
            StringAssert.Contains($"1 of {total} compounds built", _lab.Title.LogSummary);
            var entries = Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Entry ")).Select(t => t.text).ToList();
            Assert.IsTrue(entries.Any(t => t.Contains("<b>Water</b>")), "Water named");
            Assert.IsTrue(entries.Any(t => t.Contains("Not yet built")), "Others show only a formula");
        }

        // F16: an autosave that cannot be written (here the session folder is a file, as with full or broken storage)
        // keeps the lab open and says so on the guide panel until a save works again.
        [UnityTest]
        public IEnumerator Autosave_FailureIsShownAndWorkStaysOpen()
        {
            var blocked = Path.Combine(Path.GetTempPath(), "drmole-blocked-" + System.Guid.NewGuid().ToString("N"));
            File.WriteAllText(blocked, "not a folder");
            try
            {
                yield return BootToTitle(SimulatedSurface.Denied, blocked);
                _lab.NewLab();
                yield return null;
                var ctx = _lab.Context;
                Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision).Ok);
                _lab.SaveSession();
                Assert.IsNotNull(_lab.SaveProblem, "Failure recorded");
                StringAssert.Contains("Free up storage", _lab.SaveProblem);
                yield return new WaitForSecondsRealtime(1.2f);
                var guide = _kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
                StringAssert.Contains("could not be saved", guide.Status, "Shown on the guide panel");
                Assert.IsFalse(ctx.Editor.Current.IsEmpty, "Work stays open");
            }
            finally
            {
                File.Delete(blocked);
            }
        }

        // F18: Help and about on the start screen: help, privacy, software credits and paged chemistry sources.
        [UnityTest]
        public IEnumerator StartScreen_HelpPrivacyCreditsAndSources()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Button("Title About").Press();
            yield return null;
            StringAssert.Contains("Take an atom", _lab.Title.AboutText);
            Button("About Privacy").Press();
            yield return null;
            StringAssert.Contains("sends nothing over the internet", _lab.Title.AboutText);
            Button("About Credits").Press();
            yield return null;
            StringAssert.Contains("Liberation Sans", _lab.Title.AboutText);
            Button("About Sources").Press();
            yield return null;
            var first = _lab.Title.AboutText;
            StringAssert.Contains("C01", first);
            Button("About Next").Press();
            yield return null;
            Assert.AreNotEqual(first, _lab.Title.AboutText, "Sources page");
            Button("About Back").Press();
            yield return null;
            Assert.IsNotNull(Button("Title New Lab"), "Back on the main page");
        }

        // F05: a water sample gets the pressure gauge; lowering the pressure boils 70 °C water, 1 atm restores it;
        // other liquids keep fixed pressure and no gauge.
        [UnityTest]
        public IEnumerator Chamber_PressureGaugeForWater()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ThermalChamber);
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            var water = ctx.Content.Catalog.Find("water").Graph;
            var made = ctx.Samples.Create(new ModelSnapshot(water.Atoms, water.Bonds), "room");
            chamber.Show(made.Sample.Id);
            yield return Frames(2);
            var gauge = chamber.transform.Find("Pressure Controls");
            Assert.IsTrue(gauge.gameObject.activeSelf, "Gauge for water");
            Assert.IsTrue(ctx.Samples.SetTemperature(made.Sample.Id, 343.15).Ok);
            Assert.IsTrue(chamber.SetPressure(30000).Ok);
            yield return null;
            Assert.AreEqual(Phase.Vapor, chamber.Sample.BehaviorState.Phase);
            StringAssert.Contains("Pressure 30.0 kPa", chamber.ReadoutText);
            StringAssert.Contains("boils at about 69", chamber.ReadoutText);
            Button("Chamber Pressure Reset").Press();
            yield return null;
            Assert.AreEqual(101325, chamber.Sample.Conditions.PressurePa, 0.5);
            Assert.AreEqual(Phase.Liquid, chamber.Sample.BehaviorState.Phase);

            var methanol = ctx.Content.Catalog.Find("methanol").Graph;
            chamber.Show(ctx.Samples.Create(new ModelSnapshot(methanol.Atoms, methanol.Bonds), "room").Sample.Id);
            yield return null;
            Assert.IsFalse(gauge.gameObject.activeSelf, "Fixed pressure for methanol");
            StringAssert.Contains("Pressure fixed", chamber.ReadoutText);
        }

        // F01 (Settings > Access > Surroundings): the virtual lab swaps the surroundings and makes the bench digital; the workspace and tools stay; back
        // in my room the table search resumes. Remembered as a setting.
        [UnityTest]
        public IEnumerator VirtualLab_SwitchKeepsTheWorkspace()
        {
            yield return Boot(SimulatedSurface.Table);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            Assert.IsFalse(_lab.VirtualLab);
            Assert.IsFalse(_lab.Environment.gameObject.activeSelf, "Passthrough room by default");
            _lab.SetWorkbench(true);
            yield return Frames(2);
            Assert.AreEqual(BenchMode.Scanning, _kit.Bench.Mode, "Looking for a real table");
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision).Ok);
            var tablePosition = _kit.Get(ToolId.PeriodicTable).transform.position;

            _lab.Settings.VirtualLab = true;
            yield return Frames(2);
            Assert.IsTrue(_lab.VirtualLab);
            Assert.AreEqual(1, PlayerPrefs.GetInt(LabSettings.VirtualLabKey));
            Assert.IsTrue(_lab.Environment.gameObject.activeSelf, "Virtual room shown");
            Assert.AreEqual(BenchMode.Digital, _kit.Bench.Mode, "Digital bench in VR");
            Assert.AreEqual(1, ctx.Editor.Current.Components().Count, "Workspace kept");
            Assert.AreEqual(tablePosition, _kit.Get(ToolId.PeriodicTable).transform.position, "Tools stay put");

            _lab.Settings.VirtualLab = false;
            yield return Frames(2);
            Assert.IsFalse(_lab.VirtualLab);
            Assert.IsFalse(_lab.Environment.gameObject.activeSelf);
            Assert.AreEqual(BenchMode.Scanning, _kit.Bench.Mode, "Table search resumes");
            Assert.AreEqual(1, ctx.Editor.Current.Components().Count);
        }

        // F17: Load Lab puts a digital bench back where it was saved and the tools on it; Tidy up returns moved tools
        // to their default slots.
        [UnityTest]
        public IEnumerator LoadLab_RestoresDigitalBench_AndTidyUpResetsTools()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _lab.SetWorkbench(true);
            yield return Frames(3);
            Assert.AreEqual(BenchMode.Digital, _kit.Bench.Mode, "Denied surface: digital bench");
            _kit.Bench.ConfirmPlacement();
            var frame = _kit.Frame;
            _kit.Bench.transform.position += frame.right * 0.2f;
            var benchLocal = frame.InverseTransformPoint(_kit.Bench.transform.position);
            _kit.Ensure(ToolId.MatterMaker);
            var maker = _kit.Get(ToolId.MatterMaker);
            maker.transform.position += frame.forward * 0.15f;
            var makerLocal = frame.InverseTransformPoint(maker.transform.position);
            _lab.SaveSession();
            _lab.ReturnToTitle();
            yield return Frames(2);
            Assert.IsFalse(_kit.Bench.IsOn);

            PlayerPrefs.SetInt(LabSettings.WorkbenchKey, 0);
            Assert.IsTrue(_lab.LoadLab());
            yield return Frames(3);
            Assert.IsTrue(_kit.Bench.IsOn, "Bench comes back as saved");
            Assert.AreEqual(BenchMode.Digital, _kit.Bench.Mode);
            Assert.Less(Vector3.Distance(benchLocal, frame.InverseTransformPoint(_kit.Bench.transform.position)), 0.002f, "Same pose");
            Assert.IsTrue(_kit.Bench.CanMove, "Already confirmed");
            Assert.Less(Vector3.Distance(makerLocal, frame.InverseTransformPoint(maker.transform.position)), 0.05f, "Tool where it was");

            _toolkitPanel().Open();
            yield return Frames(2);
            Button("Toolkit Tidy").Press();
            yield return Frames(2);
            var slot = maker.DefaultSlot;
            Assert.Less(Mathf.Abs(frame.InverseTransformPoint(maker.transform.position).x - slot.x), 0.01f, "Back at its default slot");
            Assert.Less(Mathf.Abs(frame.InverseTransformPoint(maker.transform.position).z - slot.z), 0.01f);
        }

        ToolkitPanel _toolkitPanel() => Object.FindFirstObjectByType<ToolkitPanel>(FindObjectsInactive.Include);

        // F09 progressive help: a tip left undone gains step-by-step detail, then the controller way.
        [UnityTest]
        public IEnumerator SandboxHints_GrowMoreDetailedOverTime()
        {
            float saved = SandboxHelp.LevelSeconds;
            SandboxHelp.LevelSeconds = 0.4f;
            try
            {
                yield return BootToTitle(SimulatedSurface.Denied);
                _lab.Settings.SetIntro(false);
                _lab.NewLab();
                yield return Frames(3);
                var guide = _kit.Get(ToolId.Guide).GetComponent<GuidePanel>();
                StringAssert.Contains("Take an atom", guide.Caption);
                StringAssert.DoesNotContain("thumb and finger", guide.Caption, "Level 1: short tip");
                yield return new WaitForSecondsRealtime(0.6f);
                Assert.AreEqual(2, guide.HintLevel);
                StringAssert.Contains("thumb and finger", guide.Caption, "Level 2: step by step");
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.AreEqual(3, guide.HintLevel);
                StringAssert.Contains("controller", guide.Caption, "Level 3: controller way");
            }
            finally
            {
                SandboxHelp.LevelSeconds = saved;
            }
        }

        // Editor review renders of the 2026-11-07 screens (artifacts/release-features/*.png); not headset evidence.
        [UnityTest]
        public IEnumerator Review_RendersNewScreensForVisualCheck()
        {
            var folder = Path.GetFullPath("artifacts/release-features");
            Directory.CreateDirectory(folder);
            yield return BootToTitle(SimulatedSurface.Denied);
            var title = _lab.Title.transform;
            void Shot(string name, Transform target, float distance, Vector3 offset = default, float pitch = 0f)
            {
                var go = new GameObject("Review Camera");
                var cam = go.AddComponent<Camera>();
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
                cam.fieldOfView = 50f;
                cam.nearClipPlane = 0.01f;
                var look = target.position + target.TransformVector(offset);
                var dir = Quaternion.AngleAxis(pitch, target.right) * target.forward;
                go.transform.position = look - dir * distance;
                go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                var rt = new RenderTexture(1200, 900, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                Object.Destroy(go);
                Object.Destroy(rt);
                Object.Destroy(tex);
            }
            yield return Frames(2);
            Shot("title-main", title, 0.55f);
            Button("Title Settings").Press(); yield return Frames(2);
            Shot("title-settings", title, 0.55f);
            Button("Settings Sound").Press(); yield return Frames(2);
            Shot("title-sound", title, 0.55f);
            Button("Sound Back").Press(); yield return new WaitForSecondsRealtime(0.4f);
            Button("Settings Access").Press(); yield return Frames(2);
            Shot("title-access", title, 0.55f);
            _lab.Title.Open(); yield return new WaitForSecondsRealtime(0.4f);
            Button("Title Compound Log").Press(); yield return Frames(2);
            Shot("title-log", title, 0.55f);
            foreach (var tab in new[] { "Help", "Privacy", "Credits", "Sources" })
            {
                _lab.Title.OpenAbout(tab);
                yield return Frames(2);
                Shot("title-about-" + tab.ToLowerInvariant(), title, 0.55f);
            }

            _lab.NewLab();
            yield return Frames(2);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ComparisonStand);
            var stand = _kit.Get(ToolId.ComparisonStand).GetComponent<ComparisonStand>();
            stand.Choose("cis-but-2-ene", "trans-but-2-ene");
            stand.Load();
            yield return new WaitForSecondsRealtime(1.5f);
            Shot("comparison-stand", stand.transform, 0.55f, new Vector3(0, 0.08f, -0.05f), 25f);
            _kit.Ensure(ToolId.ThermalChamber);
            var chamber = _kit.Get(ToolId.ThermalChamber).GetComponent<ThermalChamber>();
            var water = ctx.Content.Catalog.Find("water").Graph;
            chamber.Show(ctx.Samples.Create(new ModelSnapshot(water.Atoms, water.Bonds), "room").Sample.Id);
            chamber.SetPressure(40000);
            yield return Frames(3);
            Shot("chamber-pressure", chamber.transform, 0.5f, new Vector3(0.05f, 0.1f, -0.05f), 15f);
            var table = _kit.Get(ToolId.PeriodicTable).GetComponent<PeriodicTable>();
            table.Search("ch");
            yield return Frames(2);
            Shot("table-search", table.transform, 0.6f, new Vector3(0, 0.12f, 0.05f), 30f);
            _lab.Settings.VirtualLab = true;
            yield return Frames(2);
            var cam = Camera.main.transform;
            var view = new GameObject("View").transform;
            // The Editor camera sits at the tracking floor; a headset in floor mode puts the eyes about 1.5 m above it.
            view.SetPositionAndRotation(cam.parent.position + Vector3.up * 1.5f, Quaternion.LookRotation(Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, Vector3.up));
            Shot("virtual-lab", view, 0.01f, new Vector3(0, 0, 0.01f), 8f);
            view.rotation *= Quaternion.Euler(0, 150f, 0);
            Shot("virtual-lab-behind", view, 0.01f, new Vector3(0, 0, 0.01f), 8f);
            Object.Destroy(view.gameObject);
            _lab.Settings.VirtualLab = false;
        }

        // F15 work height: Settings > Access raises or lowers the lab in 5 cm steps; a running lab moves at once.
        [UnityTest]
        public IEnumerator WorkHeight_MovesTheLabAndIsRemembered()
        {
            yield return Boot(SimulatedSurface.Denied);
            var frame = _kit.Frame;
            var table = _kit.Get(ToolId.PeriodicTable).transform;
            float frameY = frame.position.y, tableY = table.position.y;
            _lab.Settings.WorkHeight = 0.1f;
            yield return null;
            Assert.AreEqual(frameY + 0.1f, frame.position.y, 1e-4f, "Frame raised");
            Assert.AreEqual(tableY + 0.1f, table.position.y, 1e-4f, "Floating tool raised");
            Assert.AreEqual(0.1f, PlayerPrefs.GetFloat(LabSettings.WorkHeightKey), 1e-4f);
            _lab.Settings.WorkHeight = 0.5f;
            Assert.AreEqual(LabSettings.WorkHeightLimit, _lab.Settings.WorkHeight, 1e-4f, "Clamped");
            _lab.Settings.WorkHeight = 0f;
            yield return null;
            Assert.AreEqual(frameY, frame.position.y, 1e-4f, "Back down");
        }

        // F15: a controller thumbstick turns a held model about the grab point; small stick noise is ignored.
        [Test]
        public void ControllerTwist_TurnsAboutTheGrabPoint()
        {
            var twist = ControllerTwistTransformer.Step(Quaternion.identity, new Vector2(1f, 0f), Vector3.up, Vector3.right, 0.5f);
            Assert.AreEqual(ControllerTwistTransformer.DegreesPerSecond * 0.5f, Quaternion.Angle(Quaternion.identity, twist), 0.01f);
            Assert.AreEqual(twist, ControllerTwistTransformer.Step(twist, new Vector2(0.1f, -0.15f), Vector3.up, Vector3.right, 1f), "Dead zone");
            var pivot = new Vector3(0, 1, 0);
            var pose = ControllerTwistTransformer.Apply(new Pose(pivot + Vector3.forward * 0.1f, Quaternion.identity), pivot, twist);
            Assert.AreEqual(0.1f, Vector3.Distance(pose.position, pivot), 1e-5f, "Stays the same distance from the hand");
            Assert.AreEqual(0.05f, Vector3.Dot(pose.position - pivot, Vector3.forward), 1e-4f, "Turned 60 degrees about the vertical");
            Assert.AreEqual(0.0866f, Mathf.Abs(Vector3.Dot(pose.position - pivot, Vector3.right)), 1e-3f);
        }

        [UnityTest]
        public IEnumerator HeldModels_HaveTheControllerTwist()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var model = ctx.Workspace.Models.First();
            Assert.AreEqual(2, model.Grab.singleGrabTransformersCount, "General follow plus twist");
            Assert.IsNotNull(model.GetComponent<ControllerTwistTransformer>());
        }

        // F14: pulses go only to controller interactors (a HapticImpulsePlayer above them), never to hands, and
        // only while Vibration is on.
        [Test]
        public void Haptics_OnlyControllersAndOnlyWhenEnabled()
        {
            var controller = new GameObject("Test Controller");
            controller.AddComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics.HapticImpulsePlayer>();
            var interactor = new GameObject("Interactor").transform;
            interactor.SetParent(controller.transform);
            var hand = new GameObject("Test Hand");
            try
            {
                LabHaptics.Enabled = true;
                int sent = LabHaptics.Sent;
                LabHaptics.Pulse(interactor, LabHaptics.Medium);
                Assert.AreEqual(sent + 1, LabHaptics.Sent, "Controller pulsed");
                Assert.IsFalse(LabHaptics.Pulse(hand.transform, LabHaptics.Medium), "Hands have no haptics");
                Assert.AreEqual(sent + 1, LabHaptics.Sent);
                LabHaptics.Enabled = false;
                Assert.IsFalse(LabHaptics.Pulse(interactor, LabHaptics.Medium), "Vibration off");
                Assert.AreEqual(sent + 1, LabHaptics.Sent);
            }
            finally
            {
                LabHaptics.Enabled = true;
                Object.DestroyImmediate(controller);
                Object.DestroyImmediate(hand);
            }
        }

        // F09: New Lab opens the sandbox directly; hints teach take, join, move, detach and undo in order.
        [UnityTest]
        public IEnumerator NewLab_OpensSandboxWithHints()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            _lab.Settings.SetIntro(false);
            _lab.NewLab();
            yield return Frames(3);
            var ctx = _lab.Context;
            Assert.AreEqual(GuideStep.Sandbox, ctx.Guide.Step, "no required tour");
            Assert.IsTrue(_kit.IsOut(ToolId.PeriodicTable), "ready to take the first atom");
            var panel = Object.FindFirstObjectByType<GuidePanel>();
            yield return new WaitForSecondsRealtime(0.3f);
            StringAssert.Contains("Take an atom", panel.Caption);

            var o = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision).CreatedIds[0];
            yield return new WaitForSecondsRealtime(0.3f);
            StringAssert.Contains("Join", panel.Caption);
            Assert.AreEqual(1 << (int)HintSkill.Take, PlayerPrefs.GetInt(LabSettings.HintsDoneKey), "progress remembered");

            _lab.Settings.Hints = false;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(panel.Caption.Contains("Join"), "hidden hints stay hidden");
            Assert.IsNull(ctx.Hints.Next);
            Assert.IsNotNull(o);
        }

        // F08: more than six discoveries page; find filters; edit mode renames and deletes with confirmation.
        [UnityTest]
        public IEnumerator Cabinet_PagesFindsRenamesAndDeletes()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.TakeOut(ToolId.DiscoveryCabinet);
            yield return Frames(2);
            var cabinet = Object.FindFirstObjectByType<DiscoveryCabinet>();
            foreach (var e in new System.Collections.Generic.List<DiscoveryRecord>(ctx.Discoveries.Entries)) ctx.Discoveries.Delete(e.Id);
            ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision);
            yield return Frames(2);
            for (int i = 0; i < 8; i++) cabinet.RequestSave();
            yield return Frames(2);
            Assert.AreEqual(8, ctx.Discoveries.Entries.Count);
            Assert.AreEqual(2, cabinet.PageCount);
            Assert.AreEqual(6, cabinet.VisibleEntryIds().Count);
            Assert.AreEqual(ctx.Discoveries.Entries[7].Id, cabinet.VisibleEntryIds()[0], "newest first");
            Button("Cabinet Next").Press();
            yield return Frames(2);
            Assert.AreEqual(2, cabinet.VisibleEntryIds().Count);

            cabinet.Find("zzz");
            yield return Frames(2);
            Assert.AreEqual(0, cabinet.VisibleEntryIds().Count);
            Assert.AreEqual("Clear", Button("Cabinet Find").Text);
            Button("Cabinet Find").Press();
            yield return Frames(2);
            Assert.AreEqual(6, cabinet.VisibleEntryIds().Count, "cleared");

            // Rename with the poke keyboard.
            var target = cabinet.VisibleEntryIds()[0];
            Button("Cabinet Edit").Press();
            Assert.IsTrue(cabinet.EditMode);
            cabinet.EditCard(target);
            Assert.IsTrue(cabinet.ChoosePrompt("Rename"));
            Assert.IsTrue(cabinet.Keyboard.IsOpen);
            // Repeated pokes on one key are debounced like any button, so clearing uses the key's action directly.
            while (cabinet.Keyboard.Text.Length > 0) cabinet.Keyboard.Backspace();
            foreach (var c in "my lab") Button(c == ' ' ? "Key Space" : "Key " + c).Press();
            Assert.AreEqual("My lab", cabinet.Keyboard.Text);
            Button("Key Done").Press();
            yield return Frames(2);
            Assert.AreEqual("My lab", ctx.Discoveries.Load(target).Entry.Title);

            // Delete needs a second confirmation.
            cabinet.EditCard(target);
            Assert.IsTrue(cabinet.ChoosePrompt("Delete"));
            StringAssert.Contains("cannot be undone", cabinet.PromptText);
            Assert.AreEqual(8, ctx.Discoveries.Entries.Count, "nothing deleted before confirming");
            Assert.IsTrue(cabinet.ChoosePrompt("Delete"));
            yield return Frames(2);
            Assert.AreEqual(7, ctx.Discoveries.Entries.Count);
            Assert.AreEqual(ErrorCode.NotFound, ctx.Discoveries.Load(target).Error);
            foreach (var e in new System.Collections.Generic.List<DiscoveryRecord>(ctx.Discoveries.Entries)) ctx.Discoveries.Delete(e.Id);
        }

        // F15: access settings apply to text, motion and tool placement and are remembered.
        [UnityTest]
        public IEnumerator AccessSettings_ApplyAndPersist()
        {
            yield return BootToTitle(SimulatedSurface.Denied);
            Button("Title Settings").Press();
            yield return null;
            Button("Settings Access").Press();
            yield return null;
            var probe = Shapes.Label("Probe", _lab.Context.LabRoot, Vector3.zero, "x", 0.1f);
            Button("Settings Text size").Press();
            Assert.AreEqual(LabSettings.LargeTextScale, Shapes.TextScale, 1e-5f);
            Assert.AreEqual(0.1f * LabSettings.LargeTextScale, probe.fontSize, 1e-5f, "existing labels rescale");
            Assert.AreEqual("Large", Button("Settings Text size").Text);
            Button("Settings Reduced motion").Press();
            Assert.IsTrue(LabMotion.Reduced);
            Button("Settings Posture").Press();
            Button("Settings Reach").Press();
            Assert.IsTrue(_kit.Seated);
            Assert.IsTrue(_kit.ShortReach);
            Button("Settings Hints").Press();
            Assert.IsFalse(_lab.Settings.Hints);
            Assert.AreEqual(1, PlayerPrefs.GetInt(LabSettings.ReducedMotionKey));

            Button("Access Back").Press();
            Button("Settings Back").Press();
            yield return null;
            _lab.NewLab();
            yield return Frames(3);
            _kit.TakeOut(ToolId.MatterMaker);
            var cam = Camera.main.transform;
            var flat = Vector3.ProjectOnPlane(_kit.Get(ToolId.MatterMaker).transform.position - cam.position, Vector3.up);
            Assert.Less(flat.magnitude, 0.45f, "short reach brings tools closer");

            Object.Destroy(probe.gameObject);
            _lab.Settings.LargeText = false;
            _lab.Settings.ReducedMotion = false;
            Assert.AreEqual(1f, Shapes.TextScale, 1e-5f);
            Assert.IsFalse(LabMotion.Reduced);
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

        [UnityTest]
        public IEnumerator PeriodicTable_ShowsNumbersAndCategoryColorsWithoutTitle()
        {
            yield return Boot(SimulatedSurface.Denied);
            var table = _kit.Get(ToolId.PeriodicTable).GetComponent<PeriodicTable>();
            var board = table.transform.Find("Board");
            Assert.IsNull(board.Find("Title"), "No heading above the table");

            var numbers = board.Find("Numbers 1").GetComponent<TMPro.TextMeshPro>().text;
            StringAssert.Contains(">1<", numbers, "Hydrogen's atomic number");
            StringAssert.Contains(">2<", numbers, "Helium's atomic number");
            StringAssert.Contains(">118<", board.Find("Numbers 7").GetComponent<TMPro.TextMeshPro>().text);

            var categories = new System.Collections.Generic.HashSet<string>();
            foreach (var e in _lab.Context.Content.PeriodicTable) categories.Add(e.Category);
            var gray = new Color(0.5f, 0.5f, 0.5f);
            foreach (var category in categories)
                Assert.AreNotEqual(gray, PeriodicTable.CategoryColor(category), category + " has a family color");
            var halogens = board.Find("Buildable Halogen Tiles").GetComponent<Renderer>().sharedMaterial;
            var expected = PeriodicTable.CategoryColor("Halogen");
            var actual = halogens.GetColor("_BaseColor");
            Assert.AreEqual(expected.g, actual.g, 1e-3f, "Halogen family color");
            Assert.AreEqual(expected.r, actual.r, 1e-3f, "Halogen family color");
            foreach (Transform child in board) Assert.IsFalse(child.name.StartsWith("Reference "), child.name);
            Assert.AreEqual(118, table.GetComponentsInChildren<AtomTile>(true).Length, "Every element can be taken");

            StringAssert.Contains(">18", board.Find("Groups").GetComponent<TMPro.TextMeshPro>().text, "Group numbers");
            Assert.IsNotNull(board.Find("Period 7"), "Period numbers");
            var key = board.GetComponentsInChildren<PokeButton>(true).Where(b => b.name.StartsWith("Key ")).ToList();
            Assert.AreEqual(PeriodicTable.Families.Length, key.Count, "One key entry per family");
            key.First(b => b.name == "Key Halogen").Press();
            Assert.AreEqual("Halogen", table.Filter);
            var nonmetals = board.Find("Buildable Nonmetal Tiles").GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor");
            Assert.Less(nonmetals.b, PeriodicTable.CategoryColor("Nonmetal").b * 0.5f, "Other families dim");
            Assert.AreEqual(expected.g, halogens.GetColor("_BaseColor").g, 1e-3f, "The chosen family keeps its color");
            table.SetFilter(null);
            Assert.AreEqual(PeriodicTable.CategoryColor("Nonmetal").b,
                board.Find("Buildable Nonmetal Tiles").GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").b, 1e-3f, "All shown again");
            Assert.AreEqual(3f, PeriodicTable.HoverSeconds);
        }

        [UnityTest]
        public IEnumerator PeriodicTable_TapOpensElementPanelWithBohrModel()
        {
            yield return Boot(SimulatedSurface.Denied);
            var table = _kit.Get(ToolId.PeriodicTable).GetComponent<PeriodicTable>();
            var panel = table.Panel;
            Assert.IsFalse(panel.IsOpen, "Closed until a tile is tapped");

            Assert.IsTrue(table.Inspect(71));
            yield return null;
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual("Lutetium", panel.Title);
            Assert.AreEqual(6, panel.Model.ShellCount);
            Assert.AreEqual(71, panel.Model.ElectronCount);
            Assert.AreEqual(BohrModel.MaxNucleons, panel.Model.GetComponentsInChildren<Renderer>()
                .Count(r => r.name == "Proton" || r.name == "Neutron"), "Large nuclei are capped");
            var cam = Camera.main.transform;
            Assert.Greater(Vector3.Dot(panel.transform.position - table.transform.position, cam.right), 0.2f, "Right of the table");

            var electron = panel.Model.Shell(0).GetChild(0);
            var before = electron.position;
            yield return Frames(10);
            Assert.Greater(Vector3.Distance(before, electron.position), 1e-4f, "Electrons orbit");

            table.Inspect(Element.H);
            yield return null;
            Assert.AreEqual("Hydrogen", panel.Title, "Tapping another tile switches the panel");
            Assert.AreEqual(1, panel.Model.ShellCount);
            Assert.AreEqual(1, panel.Model.ElectronCount);

            // CHEM11: the panel chooses the state a tile's atoms are taken in; metals start as cations.
            Assert.AreEqual(2, panel.StateButtons.Count(b => b.gameObject.activeSelf), "H and H-");
            Assert.AreEqual(1, table.DispenseCharge(Element.Na));
            table.Inspect(Element.Cl);
            yield return null;
            Assert.AreEqual(0, table.DispenseCharge(Element.Cl));
            var chloride = panel.StateButtons.First(b => b.gameObject.activeSelf && b.Text.EndsWith("Cl<sup>-</sup>"));
            chloride.Press();
            Assert.AreEqual(-1, table.DispenseCharge(Element.Cl));
            StringAssert.StartsWith("\u2022", chloride.Text, "Chosen state is marked");
            table.Inspect(71);
            yield return null;
            Assert.AreEqual(2, panel.StateButtons.Count(b => b.gameObject.activeSelf), "Lu and Lu3+ (whole-table metals join as cations)");

            _kit.PutAway(ToolId.PeriodicTable);
            yield return null;
            Assert.IsFalse(panel.gameObject.activeInHierarchy, "Stows with the table");
            _kit.TakeOut(ToolId.PeriodicTable);
            yield return null;
            panel.CloseButton.Press();
            Assert.IsFalse(panel.IsOpen);
        }

        // ---------- F15 captions, F03 inspection scale, F17 depth occlusion and room anchors ----------

        // Records requests; the headset's depth is never available in the Editor.
        sealed class FakeDepth : IDepthOcclusion
        {
            public readonly System.Collections.Generic.List<bool> Requests = new System.Collections.Generic.List<bool>();
            public CapabilityState State => new CapabilityState(Availability.NotReady, "fake");
            public CapabilityState Request(bool enabled)
            {
                Requests.Add(enabled);
                return State;
            }
            public bool Last => Requests[Requests.Count - 1];
        }

        // An anchor store in memory: Save keeps the pose under a new id, Find returns it (or nothing when the room
        // "changed"), Forget drops it. Results arrive on a later frame, like the headset's.
        sealed class FakeAnchors : MonoBehaviour, IRoomAnchors
        {
            public readonly System.Collections.Generic.Dictionary<string, RoomPose> Kept = new System.Collections.Generic.Dictionary<string, RoomPose>();
            public readonly System.Collections.Generic.List<string> Forgotten = new System.Collections.Generic.List<string>();
            public bool RoomChanged;
            int _next;
            public CapabilityState State => new CapabilityState(Availability.Available);
            public void Save(RoomPose pose, System.Action<string, string> done)
            {
                var id = "anchor-" + ++_next;
                Kept[id] = pose;
                StartCoroutine(Later(() => done(id, null)));
            }
            public void Find(string id, System.Action<RoomPose?, string> done) =>
                StartCoroutine(Later(() =>
                {
                    if (!RoomChanged && Kept.TryGetValue(id, out var pose)) done(pose, null);
                    else done(null, "not in this room");
                }));
            public void Forget(string id, System.Action<bool> done)
            {
                Forgotten.Add(id);
                Kept.Remove(id);
                StartCoroutine(Later(() => done(true)));
            }
            static IEnumerator Later(System.Action action)
            {
                yield return null;
                action();
            }
        }

        static FakeAnchors NewFakeAnchors()
        {
            var go = new GameObject("Fake Anchors");
            Object.DontDestroyOnLoad(go);
            return go.AddComponent<FakeAnchors>();
        }

        // F15: Captions makes Dr. Mole's caption and status larger without touching other labels, on top of Large text.
        [UnityTest]
        public IEnumerator CaptionSize_ScalesGuideCaptionsOnly()
        {
            yield return Boot(SimulatedSurface.Denied);
            var guide = _kit.Get(ToolId.Guide).GetComponentInChildren<GuidePanel>();
            var caption = guide.transform.Find("Face/Caption").GetComponent<TMPro.TextMeshPro>();
            var title = guide.transform.Find("Face/Title").GetComponent<TMPro.TextMeshPro>();
            Assert.AreEqual(0.1f, caption.fontSize, 1e-5f);
            _lab.Settings.CaptionSize = 2;
            yield return null;
            Assert.AreEqual(2, PlayerPrefs.GetInt(LabSettings.CaptionSizeKey), "Remembered");
            Assert.AreEqual(0.1f * 1.5f, caption.fontSize, 1e-5f, "Largest captions");
            Assert.AreEqual(0.11f, title.fontSize, 1e-5f, "Other labels keep their size");
            _lab.Settings.LargeText = true;
            Assert.AreEqual(0.1f * 1.5f * LabSettings.LargeTextScale, caption.fontSize, 1e-5f, "Combines with Large text");
            Assert.AreEqual(0.11f * LabSettings.LargeTextScale, title.fontSize, 1e-5f);
            _lab.Settings.CaptionSize = 7;
            Assert.AreEqual(LabSettings.CaptionScales.Length - 1, _lab.Settings.CaptionSize, "Clamped");
            _lab.Settings.CaptionSize = 0;
            _lab.Settings.LargeText = false;
            Assert.AreEqual(0.1f, caption.fontSize, 1e-5f);
        }

        // F03/F15 inspection scale: the magnified copy turns with the model and changes size, while the model itself
        // (and so every join, detach and geometry rule) keeps its real size.
        [UnityTest]
        public IEnumerator Magnifier_ShowsAnEnlargedViewOnlyCopy()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var model = ctx.Workspace.Models.First();
            for (int i = 0; i < 600 && !ctx.Workspace.IsSettled(model); i++) yield return null;
            yield return Frames(2);
            var atomScale = model.Atoms[0].transform.lossyScale;
            Assert.IsTrue(ModelMagnifier.Worthwhile(model), "Water is small enough to enlarge");
            var magnifier = _lab.Magnifier;
            magnifier.Open(model);
            yield return null;
            Assert.IsTrue(magnifier.IsOpen);
            Assert.GreaterOrEqual(magnifier.PartCount, 5, "Three atoms and two bonds copied");
            Assert.AreEqual(ModelMagnifier.AllowedScale(3f, ModelMagnifier.Radius(model)), magnifier.Applied, 0.05f);
            float applied = magnifier.Applied;
            yield return Frames(5);
            Assert.AreEqual(applied, magnifier.Applied, 1e-6f, "Steady: idle atom motion does not make the copy pulse");
            Assert.GreaterOrEqual(magnifier.Applied, ModelMagnifier.MinScale);
            Assert.AreEqual(atomScale, model.Atoms[0].transform.lossyScale, "The real model keeps its size");
            Assert.AreEqual(0, magnifier.View.GetComponentsInChildren<Collider>().Length, "View only: nothing to grab or join");

            model.transform.rotation = Quaternion.Euler(0, 90f, 0) * model.transform.rotation;
            yield return null;
            Assert.Less(Quaternion.Angle(model.transform.rotation, magnifier.View.rotation), 0.01f, "Turns with the model");

            Button("Magnifier Larger").Press();
            yield return null;
            Assert.AreEqual(4f, magnifier.Scale, 1e-4f);
            Button("Magnifier Larger").Press();
            Assert.AreEqual(ModelMagnifier.MaxScale, magnifier.Scale, 1e-4f, "Clamped");
            magnifier.SetScale(0f);
            Assert.AreEqual(ModelMagnifier.MinScale, magnifier.Scale, 1e-4f);
            Assert.AreEqual(ModelMagnifier.MaxRadius / 1f, ModelMagnifier.AllowedScale(ModelMagnifier.MaxScale, 1f), 1e-5f, "Big models are enlarged less");

            // An edit rebuilds the views; the copy follows the model with the same atoms.
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("hydrogen").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            Assert.IsTrue(magnifier.IsOpen, "Still open after the views are rebuilt");
            Button("Magnifier Close").Press();
            yield return null;
            Assert.IsFalse(magnifier.IsOpen);
            Assert.AreEqual(0, magnifier.View.childCount);
        }

        // F17 depth occlusion: requested only over passthrough and only while the setting is on.
        [UnityTest]
        public IEnumerator DepthOcclusion_OnlyInRoomViewAndWhenWanted()
        {
            var depth = new FakeDepth();
            LabBootstrap.DepthOverride = depth;
            yield return Boot(SimulatedSurface.Denied);
            Assert.AreSame(depth, _lab.Depth);
            Assert.IsTrue(depth.Last, "On by default in room view");
            _lab.Settings.VirtualLab = true;
            yield return null;
            Assert.IsFalse(depth.Last, "Off in the virtual lab");
            _lab.Settings.VirtualLab = false;
            yield return null;
            Assert.IsTrue(depth.Last);
            _lab.Settings.Occlusion = false;
            yield return null;
            Assert.IsFalse(depth.Last, "Off when the setting is off");
            Assert.AreEqual(0, PlayerPrefs.GetInt(LabSettings.OcclusionKey));
        }

        // F17 room anchors: New Lab keeps the lab's spot; Load Lab moves the lab back to it (tools rigidly, the work
        // height re-applied); in another room it stays in front, says so, and keeps the new spot instead.
        [UnityTest]
        public IEnumerator RoomAnchor_LoadLabReturnsToTheSavedSpot()
        {
            var anchors = NewFakeAnchors();
            LabBootstrap.AnchorsOverride = anchors;
            yield return Boot(SimulatedSurface.Denied);
            _lab.Context.Guide.Skip();
            yield return Frames(2);
            Assert.AreEqual("anchor-1", _lab.SpotId, "New Lab keeps its spot");
            var frame = _kit.Frame;
            var savedFrame = new Pose(frame.position, frame.rotation);
            var table = _kit.Get(ToolId.PeriodicTable).transform;
            var tableLocal = frame.InverseTransformPoint(table.position);
            _lab.SaveSession();
            _lab.ReturnToTitle();

            // The user walked away and turned: Load Lab opens in front of them, then moves to the saved spot.
            var head = Camera.main.transform;
            head.parent.SetPositionAndRotation(head.parent.position + new Vector3(1.5f, 0, -0.8f), Quaternion.Euler(0, 70f, 0) * head.parent.rotation);
            Assert.IsTrue(_lab.LoadLab());
            Assert.Greater(Vector3.Distance(frame.position, savedFrame.position), 0.5f, "Opens in front of the user first");
            yield return Frames(3);
            Assert.AreEqual(0f, Vector3.Distance(savedFrame.position, frame.position), 1e-3f, "Back in its saved spot");
            Assert.Less(Quaternion.Angle(savedFrame.rotation, frame.rotation), 0.1f);
            Assert.AreEqual(0f, Vector3.Distance(tableLocal, frame.InverseTransformPoint(_kit.Get(ToolId.PeriodicTable).transform.position)), 1e-3f,
                "Tools move with the lab");
            Assert.AreEqual("anchor-1", _lab.SpotId);
            StringAssert.Contains("back in its saved spot", _lab.SpotState);

            // Another room: the anchor is not found, so the lab stays in front and keeps this new spot.
            _lab.ReturnToTitle();
            anchors.RoomChanged = true;
            Assert.IsTrue(_lab.LoadLab());
            var opened = frame.position;
            yield return Frames(4);
            Assert.AreEqual(0f, Vector3.Distance(opened, frame.position), 1e-4f, "Stays in front of the user");
            StringAssert.Contains("not in this room", _lab.Context.Toolkit.Get(ToolId.Guide).GetComponentInChildren<GuidePanel>().Status);
            Assert.AreEqual("anchor-2", _lab.SpotId, "Keeps this spot instead");
            CollectionAssert.Contains(anchors.Forgotten, "anchor-1", "The stale anchor is erased");
            Object.Destroy(anchors.gameObject);
        }

        // F17: Settings > Room and view > Forget spot erases the anchor and the saved lab stops referring to it;
        // Remember spot off keeps no anchor at all.
        [UnityTest]
        public IEnumerator RoomAnchor_ForgetAndRememberOff()
        {
            var anchors = NewFakeAnchors();
            LabBootstrap.AnchorsOverride = anchors;
            yield return Boot(SimulatedSurface.Denied);
            yield return Frames(2);
            Assert.AreEqual("anchor-1", _lab.SpotId);
            _lab.ReturnToTitle();
            _lab.Title.OpenRoom();
            yield return null;
            Button("Settings Forget spot").Press();
            yield return Frames(2);
            CollectionAssert.Contains(anchors.Forgotten, "anchor-1");
            StringAssert.Contains("forgotten", _lab.Title.SpotText);
            var store = new DrMole.Platform.Common.FileLabSessionStore(_sessionDir);
            Assert.AreEqual(StoreStatus.Ok, store.Read(out var saved, out _));
            Assert.IsNull(saved.RoomAnchor, "The saved lab no longer refers to it");

            _lab.Settings.RememberSpot = false;
            Assert.IsTrue(_lab.LoadLab());
            yield return Frames(2);
            Assert.IsNull(_lab.SpotId, "Remember spot off keeps no anchor");
            Assert.AreEqual(0, anchors.Kept.Count);
            Object.Destroy(anchors.gameObject);
        }

        [UnityTest]
        public IEnumerator Review_RendersRoomPageAndMagnifier()
        {
            var folder = Path.GetFullPath("artifacts/release-features");
            Directory.CreateDirectory(folder);
            yield return BootToTitle(SimulatedSurface.Denied);
            void Shot(string name, Vector3 look, Vector3 forward, float distance)
            {
                var go = new GameObject("Review Camera");
                var cam = go.AddComponent<Camera>();
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
                cam.fieldOfView = 50f;
                cam.nearClipPlane = 0.01f;
                go.transform.SetPositionAndRotation(look - forward * distance, Quaternion.LookRotation(forward, Vector3.up));
                var rt = new RenderTexture(1200, 900, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                Object.Destroy(go);
                Object.Destroy(rt);
                Object.Destroy(tex);
            }
            var title = _lab.Title.transform;
            Button("Title Settings").Press(); yield return Frames(2);
            Button("Settings Access").Press(); yield return Frames(2);
            Shot("title-access-room-button", title.position, title.forward, 0.55f);
            Button("Access Room").Press(); yield return Frames(2);
            Shot("title-room", title.position, title.forward, 0.55f);

            _lab.Settings.CaptionSize = 2;
            _lab.NewLab();
            yield return Frames(2);
            var ctx = _lab.Context;
            var guide = _kit.Get(ToolId.Guide).GetComponentInChildren<GuidePanel>();
            guide.SetStatus("Your lab's saved spot is not in this room, so the lab opened in front of you. It remembers this spot now.");
            yield return Frames(2);
            var face = guide.transform.Find("Face");
            Shot("guide-captions-largest", face.position, face.forward, 0.45f);
            _lab.Settings.CaptionSize = 0;

            ctx.Guide.Skip();
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("methanol").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var model = ctx.Workspace.Models.First();
            _lab.Magnifier.Open(model);
            yield return new WaitForSecondsRealtime(1f);
            var head = Camera.main.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            // From the user's eyes: the lab and the copy are both laid out relative to the head.
            var aim = Quaternion.AngleAxis(20f, Vector3.up) * forward;
            Shot("magnifier", head.position + aim * 0.6f + Vector3.down * 0.12f, aim, 0.6f);
        }
    }
}
#endif
