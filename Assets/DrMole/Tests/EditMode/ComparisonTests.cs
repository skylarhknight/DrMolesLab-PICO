using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // T4 / CHEM04: equal formulas remain distinct compounds; reference samples; edits do not alter samples.
    public class ComparisonTests
    {
        LabContent _content;
        SampleService _samples;

        [SetUp]
        public void SetUp()
        {
            _content = ContentLoader.LoadBundled();
            _samples = new SampleService(_content.Catalog, _content.Profiles, new ContentPolicy(allowDraft: false));
        }

        ModelSnapshot Load(GraphEditor editor, string compoundId, out EditResult result)
        {
            result = editor.Apply(new GraphCommand.AddModel(_content.Catalog.Find(compoundId).Graph), editor.Current.Revision);
            Assert.IsTrue(result.Ok, result.Detail);
            return editor.Current.ComponentOf(result.CreatedIds[0]);
        }

        [Test]
        public void EthanolAndDimethylEther_SameFormula_DistinctRecognition()
        {
            var editor = new GraphEditor();
            var ethanol = Load(editor, "ethanol", out _);
            var ether = Load(editor, "dimethyl-ether", out _);

            Assert.AreEqual("C2H6O", ethanol.Formula());
            Assert.AreEqual("C2H6O", ether.Formula());
            Assert.AreEqual("ethanol", _content.Catalog.Recognize(ethanol).Compound.Id);
            Assert.AreEqual("dimethyl-ether", _content.Catalog.Recognize(ether).Compound.Id);
        }

        [Test]
        public void HandBuiltEthanol_RecognizedByConnectivity()
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.C, Element.C, Element.O,
                Element.H, Element.H, Element.H, Element.H, Element.H, Element.H);
            TestGraphs.Bond(editor, ids[0], ids[1]);
            TestGraphs.Bond(editor, ids[1], ids[2]);
            TestGraphs.Bond(editor, ids[2], ids[3]);
            for (int i = 4; i < 7; i++) TestGraphs.Bond(editor, ids[0], ids[i]);
            for (int i = 7; i < 9; i++) TestGraphs.Bond(editor, ids[1], ids[i]);

            Assert.AreEqual("ethanol", _content.Catalog.Recognize(editor.Current.ComponentOf(ids[0])).Compound.Id);
        }

        [Test]
        public void ReferenceSamples_EthanolLiquid_DimethylEtherGas()
        {
            var editor = new GraphEditor();
            var ethanol = _samples.Create(Load(editor, "ethanol", out _), "room");
            var ether = _samples.Create(Load(editor, "dimethyl-ether", out _), "room");

            Assert.IsTrue(ethanol.Ok, ethanol.Detail);
            Assert.IsTrue(ether.Ok, ether.Detail);
            Assert.AreEqual(Phase.Liquid, ethanol.Sample.BehaviorState.Phase);
            Assert.AreEqual(Phase.Vapor, ether.Sample.BehaviorState.Phase);
            Assert.AreEqual(298.15, ethanol.Sample.Conditions.TemperatureK, 1e-9);
            Assert.AreEqual(101325, ether.Sample.Conditions.PressurePa, 1e-9);
            Assert.AreNotEqual(ethanol.Sample.Id, ether.Sample.Id);
        }

        [Test]
        public void ReferenceSample_RejectsTemperatureChange()
        {
            var sample = _samples.Create(Load(new GraphEditor(), "ethanol", out _), "room").Sample;
            var result = _samples.SetTemperature(sample.Id, 340);
            Assert.AreEqual(ErrorCode.UnsupportedOperation, result.Error);
            Assert.AreEqual(298.15, _samples.Find(sample.Id).Conditions.TemperatureK, 1e-9);
        }

        [Test]
        public void EditingModel_DoesNotConvertExistingSample()
        {
            var editor = new GraphEditor();
            var model = Load(editor, "ethanol", out var loaded);
            var sample = _samples.Create(model, "room").Sample;

            // Cut the C-O bond: the workspace model changes, the sample keeps its ethanol snapshot.
            var co = editor.Current.FindBondBetween(loaded.IdMap["C2"], loaded.IdMap["O3"]);
            Assert.IsTrue(editor.Apply(new GraphCommand.RemoveBond(co.Id), editor.Current.Revision).Ok);

            var kept = _samples.Find(sample.Id);
            Assert.AreEqual("ethanol", kept.CompoundId);
            Assert.AreEqual(9, kept.Model.Atoms.Count);
            Assert.AreEqual(8, kept.Model.Bonds.Count);
            Assert.AreEqual(Phase.Liquid, kept.BehaviorState.Phase);
        }

        [Test]
        public void RemovingOneSample_LeavesOthers()
        {
            var editor = new GraphEditor();
            var water = _samples.Create(TestGraphs.BuildWater(editor), "room").Sample;
            var ethanol = _samples.Create(Load(editor, "ethanol", out _), "room").Sample;

            Assert.IsTrue(_samples.Remove(water.Id));
            Assert.IsNotNull(_samples.Find(ethanol.Id));
        }

        [Test]
        public void ReferenceProfiles_AreVerifiedAndNotAdjustable()
        {
            foreach (var id in new[] { "ethanol-reference", "dimethyl-ether-reference" })
            {
                var profile = _content.Profile(id);
                Assert.IsNotNull(profile, id);
                Assert.IsFalse(profile.Adjustable, id);
                Assert.AreEqual(ReviewState.Verified, profile.ReviewState, id);
                Assert.IsNotNull(profile.FindFact("normal-boiling-point"), id);
            }
            Assert.IsTrue(_content.Profile("water-liquid-vapor").Adjustable);
            foreach (var draft in _content.DraftEntries()) Assert.IsFalse(draft.StartsWith("profile:"), draft);
        }
    }
}
