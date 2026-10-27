using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Interaction;
using NUnit.Framework;

namespace DrMole.Tests
{
    // T2 logic: previews never mutate; stale or tracking-interrupted previews never commit.
    public class PreviewGateTests
    {
        GraphEditor _editor;
        PreviewGate _gate;

        [SetUp]
        public void SetUp()
        {
            _editor = new GraphEditor();
            _gate = new PreviewGate(_editor);
        }

        [Test]
        public void Join_PreviewDoesNotMutate_CommitDoes()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var rev = _editor.Current.Revision;
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            Assert.IsNotNull(preview);
            Assert.AreEqual(rev, _editor.Current.Revision);
            Assert.IsTrue(_gate.Commit(preview).Ok);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [Test]
        public void InvalidJoin_NoPreview()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.H, Element.H, Element.H);
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            Assert.IsNull(_gate.ProposeJoin(ids[0], ids[2]));
        }

        [Test]
        public void StalePreview_DoesNotCommit()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H, Element.H);
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            TestGraphs.Bond(_editor, ids[0], ids[2]); // another commit moves the revision
            Assert.IsTrue(_gate.IsStale(preview));
            Assert.AreEqual(ErrorCode.StaleRevision, _gate.Commit(preview).Error);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [Test]
        public void TrackingLoss_CancelsPreview()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            _gate.InvalidateSpace();
            Assert.IsNull(_gate.Active);
            Assert.IsFalse(_gate.Commit(preview).Ok);
            Assert.AreEqual(0, _editor.Current.Bonds.Count);
        }

        [Test]
        public void Detach_CommitsRemoveBond()
        {
            var model = TestGraphs.BuildWater(_editor);
            var preview = _gate.ProposeDetach(model.Bonds[0].Id);
            Assert.IsTrue(_gate.Commit(preview).Ok);
            Assert.AreEqual(3, _editor.Current.Atoms.Count);
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
        }

        [Test]
        public void OnlyOneCommitPerPreview()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var preview = _gate.ProposeJoin(ids[0], ids[1]);
            Assert.IsTrue(_gate.Commit(preview).Ok);
            Assert.IsFalse(_gate.Commit(preview).Ok);
        }
    }

    public class ContentTests
    {
        [Test]
        public void BundledContent_LoadsAndIsVerified()
        {
            var content = ContentLoader.LoadBundled();
            Assert.IsNotNull(content.Catalog.Find("water"));
            Assert.IsNotNull(content.Profile("water-liquid-vapor"));
            Assert.AreEqual(System.Enum.GetValues(typeof(Element)).Length, content.Elements.Count);
            CollectionAssert.IsEmpty(content.DraftEntries(), "Release builds require Verified content.");
        }

        [Test]
        public void BundledWater_MatchesSourcedGeometryAndBoilingPoint()
        {
            var content = ContentLoader.LoadBundled();
            var water = content.Catalog.Find("water");
            Assert.AreEqual("angstrom", water.Conformer.Unit);
            var o = water.Conformer.Positions["O1"];
            var h = water.Conformer.Positions["H1"];
            double r = System.Math.Sqrt((h.X - o.X) * (h.X - o.X) + (h.Y - o.Y) * (h.Y - o.Y) + (h.Z - o.Z) * (h.Z - o.Z));
            Assert.AreEqual(0.958, r, 0.0005, "S15 r(O-H)");
            Assert.AreEqual(373.17, content.Profile("water-liquid-vapor").TransitionTemperatureK, 0.04, "S14 Tboil");
        }

        [Test]
        public void BundledContent_HasCaptionForEveryStep()
        {
            var content = ContentLoader.LoadBundled();
            foreach (GuideStep step in System.Enum.GetValues(typeof(GuideStep)))
                Assert.IsNotEmpty(content.Captions.For(step), step.ToString());
        }

        [Test]
        public void VerifiedWithoutRecord_Rejected()
        {
            const string json = "{\"schemaVersion\":1,\"elements\":[],\"profiles\":[],\"captions\":[],\"compounds\":[{\"id\":\"x\",\"displayName\":\"X\",\"atoms\":[{\"id\":\"H1\",\"element\":\"H\"}],\"bonds\":[],\"conformerUnit\":\"angstrom\",\"sourceRefs\":[\"S1\"],\"reviewState\":\"Verified\"}]}";
            Assert.Throws<ContentException>(() => ContentLoader.Parse(json));
        }

        [Test]
        public void UnsupportedSchema_Rejected()
        {
            Assert.Throws<ContentException>(() => ContentLoader.Parse("{\"schemaVersion\":2}"));
        }

        [Test]
        public void PeriodicTable_HasAllElementsInDistinctCells()
        {
            var table = ContentLoader.LoadBundled().PeriodicTable;
            Assert.AreEqual(118, table.Count);
            var numbers = new System.Collections.Generic.HashSet<int>();
            var cells = new System.Collections.Generic.HashSet<int>();
            foreach (var e in table)
            {
                Assert.IsTrue(numbers.Add(e.AtomicNumber), e.Symbol);
                Assert.IsTrue(cells.Add(e.Row * 100 + e.Column), e.Symbol);
                Assert.That(e.Column, Is.InRange(1, 18), e.Symbol);
                Assert.IsNotEmpty(e.SourceRef, e.Symbol);
            }
            for (int z = 1; z <= 118; z++) Assert.IsTrue(numbers.Contains(z), z.ToString());
        }

        [Test]
        public void PeriodicTable_BuildableElementsMatchElementCards()
        {
            var content = ContentLoader.LoadBundled();
            int buildable = 0;
            foreach (var e in content.PeriodicTable)
            {
                if (!e.TryGetBuildable(out var element)) continue;
                buildable++;
                var card = content.Card(element);
                Assert.IsNotNull(card, e.Symbol);
                Assert.AreEqual(card.AtomicNumber, e.AtomicNumber, e.Symbol);
                Assert.AreEqual(card.AtomicMass, e.AtomicMass, 1e-6, e.Symbol);
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(Element)).Length, buildable);
        }

        // CHEM06 catalog: [id, Tboil K (source), bond length angstrom (CCCBDB), liquid at 25 °C].
        static readonly object[][] Chem06 =
        {
            new object[] { "ammonia", 239.80, 1.012, false },
            new object[] { "phosphine", 185.40, 1.421, false },
            new object[] { "hydrogen-sulfide", 212.87, 1.336, false },
            new object[] { "hydrogen-selenide", 231.85, 1.460, false },
            new object[] { "hydrogen-fluoride", 292.7, 0.917, false },
            new object[] { "hydrogen-chloride", 188.10, 1.275, false },
            new object[] { "hydrogen-bromide", 206.77, 1.414, false },
            new object[] { "hydrogen-iodide", 238.05, 1.609, false },
            new object[] { "silane", 161.15, 1.480, false },
            new object[] { "boron-trifluoride", 173.25, 1.307, false },
            new object[] { "bromine", 331.95, 2.281, true },
            new object[] { "carbon-tetrachloride", 349.8, 1.767, true },
        };

        [Test]
        public void BundledChem06Compounds_MatchSourcesAndPhaseAtReference()
        {
            var content = ContentLoader.LoadBundled();
            foreach (var row in Chem06)
            {
                var id = (string)row[0];
                var compound = content.Catalog.Find(id);
                Assert.IsNotNull(compound, id);
                Assert.AreEqual(ReviewState.Verified, compound.ReviewState, id);
                foreach (var bond in compound.Graph.Bonds)
                {
                    var a = compound.Conformer.Positions[bond.AtomA];
                    var b = compound.Conformer.Positions[bond.AtomB];
                    double r = System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
                    Assert.AreEqual((double)row[2], r, 0.0015, id + " bond length");
                }
                var profile = content.Profile(compound.BehaviorProfileId);
                Assert.AreEqual((double)row[1], profile.TransitionTemperatureK, 1e-6, id + " Tboil");
                Assert.Less(profile.FindFact("melting-point").Value.Value, 298.15, id + " not solid at 25 °C");
                var phase = profile.Evaluate(profile.Presets["room"]).Phase;
                Assert.AreEqual((bool)row[3] ? Phase.Liquid : Phase.Vapor, phase, id);
            }
        }

        [Test]
        public void BundledCatalog_RecognizesEachCompoundFromItsOwnGraph()
        {
            var content = ContentLoader.LoadBundled();
            foreach (var compound in content.Catalog.Compounds)
            {
                var model = new ModelSnapshot(compound.Graph.Atoms, compound.Graph.Bonds);
                var recognition = content.Catalog.Recognize(model);
                Assert.AreEqual(RecognitionStatus.Recognized, recognition.Status, compound.Id);
                Assert.AreEqual(compound.Id, recognition.Compound.Id, compound.Id + " matches no other entry first");
            }
        }

        [Test]
        public void ReferenceProfile_SolidBelowMeltingPoint()
        {
            // CHEM09: a reference substance whose sourced melting point is above 25 °C is shown as a solid.
            var content = ContentLoader.Parse(ReferenceProfileJson(meltingK: 386.85, transitionK: 457.6));
            var profile = content.Profile("p");
            Assert.AreEqual(Phase.Solid, profile.Evaluate(new Conditions(298.15, 101325)).Phase);
            Assert.AreEqual(Phase.Vapor, profile.Evaluate(new Conditions(500, 101325)).Phase);
        }

        [Test]
        public void ReferenceProfile_MeltingAboveBoiling_Rejected()
        {
            Assert.Throws<ContentException>(() => ContentLoader.Parse(ReferenceProfileJson(meltingK: 400, transitionK: 350)));
        }

        static string ReferenceProfileJson(double meltingK, double transitionK) =>
            "{\"schemaVersion\":1,\"elements\":[],\"compounds\":[],\"captions\":[],\"profiles\":[{\"id\":\"p\",\"version\":1," +
            "\"kind\":\"reference-phase\",\"minTemperatureK\":298.15,\"maxTemperatureK\":298.15,\"pressurePa\":101325," +
            $"\"transitionTemperatureK\":{transitionK},\"presets\":[{{\"id\":\"room\",\"temperatureK\":298.15,\"pressurePa\":101325}}]," +
            $"\"facts\":[{{\"key\":\"melting-point\",\"kind\":\"Measured\",\"value\":{meltingK},\"unit\":\"K\",\"sourceRef\":\"S1\"}}]," +
            "\"reviewState\":\"Draft\"}]}";

        [Test]
        public void PeriodicTable_DuplicateCellRejected()
        {
            const string json = "{\"schemaVersion\":1,\"sourceRef\":\"S18\",\"elements\":[" +
                "{\"atomicNumber\":1,\"symbol\":\"H\",\"row\":1,\"column\":1}," +
                "{\"atomicNumber\":2,\"symbol\":\"He\",\"row\":1,\"column\":1}]}";
            Assert.Throws<ContentException>(() => ContentLoader.ParsePeriodicTable(json));
        }
    }

    public class GuideFlowTests
    {
        [Test]
        public void Advances_FromCommittedEventsOnly()
        {
            var editor = new GraphEditor();
            var samples = TestGraphs.Samples();
            var catalog = new CompoundCatalog(new[] { TestGraphs.WaterCompound() });
            var flow = new GuideFlow(editor, samples, catalog, "water");

            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
            flow.NotifyBenchPlaced();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step);

            var model = TestGraphs.BuildWater(editor);
            Assert.AreEqual(GuideStep.MakeSample, flow.Step);

            var sample = samples.Create(model, "room").Sample;
            Assert.AreEqual(GuideStep.ChangeTemperature, flow.Step);

            samples.SetTemperature(sample.Id, 330);
            Assert.AreEqual(GuideStep.ChangeTemperature, flow.Step, "Still liquid");
            samples.SetTemperature(sample.Id, 380);
            Assert.AreEqual(GuideStep.InspectLens, flow.Step);

            flow.NotifyLensInspected();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Dispose();
        }

        [Test]
        public void Begin_StartsIntroOrFreePlay_AndSuspendWaits()
        {
            var editor = new GraphEditor();
            var flow = new GuideFlow(editor, TestGraphs.Samples(), new CompoundCatalog(new[] { TestGraphs.WaterCompound() }), "water");
            var steps = new List<GuideStep>();
            flow.GuidanceStepChanged += steps.Add;

            flow.Begin(intro: true);
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step);
            flow.Suspend();
            Assert.AreEqual(GuideStep.PlaceBench, flow.Step, "Start screen: the lab waits");
            flow.Begin(intro: false);
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step, "Replay after Begin skips placement");
            CollectionAssert.AreEqual(new[] { GuideStep.TakeAtom, GuideStep.PlaceBench, GuideStep.Sandbox, GuideStep.TakeAtom }, steps);
            flow.Dispose();
        }

        [Test]
        public void Skip_AndReplay()
        {
            var editor = new GraphEditor();
            var flow = new GuideFlow(editor, TestGraphs.Samples(), new CompoundCatalog(new[] { TestGraphs.WaterCompound() }), "water");
            flow.Skip();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
            flow.NotifyBenchPlaced();
            flow.Replay();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step, "A placed bench is not placed again");
        }

        static GuideFlow FullFlow(GraphEditor editor, SampleService samples, LabContent content, DiscoveryService discoveries) =>
            new GuideFlow(editor, samples, content.Catalog, "water", discoveries, "ethanol", "dimethyl-ether");

        [Test]
        public void FullIntro_CompareThenSaveThenSandbox()
        {
            var content = ContentLoader.LoadBundled();
            var editor = new GraphEditor();
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            var store = new MemoryStore();
            var discoveries = new DiscoveryService(store, content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            discoveries.Open();
            var flow = FullFlow(editor, samples, content, discoveries);

            flow.NotifyBenchPlaced();
            var water = samples.Create(TestGraphs.BuildWater(editor), "room").Sample;
            samples.SetTemperature(water.Id, 380);
            flow.NotifyLensInspected();
            Assert.AreEqual(GuideStep.Compare, flow.Step);

            var ethanol = editor.Apply(new GraphCommand.AddModel(content.Catalog.Find("ethanol").Graph), editor.Current.Revision);
            samples.Create(editor.Current.ComponentOf(ethanol.CreatedIds[0]), "room");
            Assert.AreEqual(GuideStep.Compare, flow.Step, "Needs both structures");
            var ether = editor.Apply(new GraphCommand.AddModel(content.Catalog.Find("dimethyl-ether").Graph), editor.Current.Revision);
            samples.Create(editor.Current.ComponentOf(ether.CreatedIds[0]), "room");
            Assert.AreEqual(GuideStep.SaveDiscovery, flow.Step);

            var record = new DiscoveryRecord { Workspace = new ModelRecord(), Title = "t", Observation = "o", CreatedUtc = "2026-10-22T00:00:00Z" };
            Assert.IsTrue(discoveries.Save(record).Ok);
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            Assert.IsTrue(store.Written.IntroCompleted);
            flow.Dispose();
        }

        [Test]
        public void ReturningUser_SkipsIntroAfterPlacement()
        {
            var content = ContentLoader.LoadBundled();
            var store = new MemoryStore { NextRead = new StoreRead(StoreStatus.Ok, new DiscoveryFile { IntroCompleted = true }) };
            var discoveries = new DiscoveryService(store, content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            discoveries.Open();
            var editor = new GraphEditor();
            var flow = FullFlow(editor, new SampleService(content.Catalog, content.Profiles, new ContentPolicy(false)), content, discoveries);

            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
            flow.NotifyBenchPlaced();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.TakeAtom, flow.Step);
        }

        [Test]
        public void ComparisonSample_DoesNotAdvanceWaterSteps()
        {
            var content = ContentLoader.LoadBundled();
            var editor = new GraphEditor();
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            var flow = FullFlow(editor, samples, content, null);
            flow.NotifyBenchPlaced();
            TestGraphs.BuildWater(editor);
            Assert.AreEqual(GuideStep.MakeSample, flow.Step);

            var ethanol = editor.Apply(new GraphCommand.AddModel(content.Catalog.Find("ethanol").Graph), editor.Current.Revision);
            samples.Create(editor.Current.ComponentOf(ethanol.CreatedIds[0]), "room");
            Assert.AreEqual(GuideStep.MakeSample, flow.Step);
        }
    }
}
