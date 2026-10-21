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
            Assert.AreEqual(3, content.Elements.Count);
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
        public void Skip_AndReplay()
        {
            var editor = new GraphEditor();
            var flow = new GuideFlow(editor, TestGraphs.Samples(), new CompoundCatalog(new[] { TestGraphs.WaterCompound() }), "water");
            flow.Skip();
            Assert.AreEqual(GuideStep.Sandbox, flow.Step);
            flow.Replay();
            Assert.AreEqual(GuideStep.PlaceBench, flow.Step);
        }
    }
}
