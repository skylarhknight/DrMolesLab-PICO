using DrMole.Application;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // T1 recognition (CHEM02) and T3 sample rules (CHEM03).
    public class RecognitionTests
    {
        CompoundCatalog _catalog;

        [SetUp] public void SetUp() => _catalog = new CompoundCatalog(new[] { TestGraphs.WaterCompound() });

        [Test]
        public void Water_RecognizedRegardlessOfInsertionOrder()
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.H, Element.H, Element.O);
            TestGraphs.Bond(editor, ids[2], ids[1]);
            TestGraphs.Bond(editor, ids[0], ids[2]);

            var recognition = _catalog.Recognize(editor.Current.ComponentOf(ids[0]));
            Assert.AreEqual(RecognitionStatus.Recognized, recognition.Status);
            Assert.AreEqual("water", recognition.Compound.Id);
            Assert.AreEqual("O1", recognition.AtomMapping[ids[2]]);
        }

        [Test]
        public void SameFormulaWrongConnectivity_NotRecognized()
        {
            // H-H-O style chain is impossible under CHEM01, so test H-O-... with an extra free site instead:
            // O-H plus an unbonded H has formula H2O across components but is not one connected water.
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.O, Element.H, Element.H);
            TestGraphs.Bond(editor, ids[0], ids[1]);
            var recognition = _catalog.Recognize(editor.Current.ComponentOf(ids[0]));
            Assert.AreEqual(RecognitionStatus.Incomplete, recognition.Status);
        }

        [Test]
        public void SaturatedUnknownGraph_Unsupported()
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.H, Element.H);
            TestGraphs.Bond(editor, ids[0], ids[1]);
            Assert.AreEqual(RecognitionStatus.Unsupported, _catalog.Recognize(editor.Current.ComponentOf(ids[0])).Status);
        }

        [Test]
        public void Isomorphism_RejectsDifferentLabels()
        {
            var peroxideLike = new MolecularGraph(
                new[] { new Atom("a", Element.H), new Atom("b", Element.O), new Atom("c", Element.O) },
                new[] { new Bond("1", "a", "b"), new Bond("2", "b", "c") });
            Assert.IsNull(GraphMatcher.FindIsomorphism(peroxideLike, TestGraphs.Water()));
        }
    }

    public class SampleServiceTests
    {
        [Test]
        public void Create_FromRecognizedWater_UsesPreset()
        {
            var samples = TestGraphs.Samples();
            var result = samples.Create(TestGraphs.BuildWater(new GraphEditor()), "room");
            Assert.IsTrue(result.Ok, result.Detail);
            Assert.AreEqual(298.15, result.Sample.Conditions.TemperatureK, 1e-9);
            Assert.AreEqual(Phase.Liquid, result.Sample.BehaviorState.Phase);
            Assert.IsTrue(result.Sample.BehaviorState.Evaporating);
        }

        [Test]
        public void Create_IncompleteModel_Rejected()
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.O, Element.H);
            TestGraphs.Bond(editor, ids[0], ids[1]);
            var result = TestGraphs.Samples().Create(editor.Current.ComponentOf(ids[0]), "room");
            Assert.AreEqual(ErrorCode.UnsupportedStructure, result.Error);
        }

        [Test]
        public void Create_DraftContent_BlockedInRelease_AllowedInDev()
        {
            var model = TestGraphs.BuildWater(new GraphEditor());
            Assert.AreEqual(ErrorCode.UnverifiedContent,
                TestGraphs.Samples(new ContentPolicy(false), ReviewState.Draft).Create(model, "room").Error);
            Assert.IsTrue(TestGraphs.Samples(new ContentPolicy(true), ReviewState.Draft).Create(model, "room").Ok);
        }

        [Test]
        public void Sample_IsIndependentOfLaterEdits()
        {
            var editor = new GraphEditor();
            var model = TestGraphs.BuildWater(editor);
            var samples = TestGraphs.Samples();
            var sample = samples.Create(model, "room").Sample;

            editor.Apply(new GraphCommand.Reset(), editor.Current.Revision);
            Assert.AreEqual(3, samples.Find(sample.Id).Model.Atoms.Count);
            Assert.AreEqual(2, samples.Find(sample.Id).Model.Bonds.Count);
        }

        [TestCase(298.15, Phase.Liquid)]
        [TestCase(373.17, Phase.Boiling)]
        [TestCase(380.0, Phase.Vapor)]
        public void SetTemperature_ChangesPhaseNotIdentity(double k, Phase expected)
        {
            var samples = TestGraphs.Samples();
            var sample = samples.Create(TestGraphs.BuildWater(new GraphEditor()), "room").Sample;
            var result = samples.SetTemperature(sample.Id, k);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(expected, result.Sample.BehaviorState.Phase);
            Assert.IsTrue(result.Sample.BehaviorState.MoleculesIntact);
            Assert.AreEqual("water", result.Sample.CompoundId);
            Assert.AreEqual(101325, result.Sample.Conditions.PressurePa, 1e-9);
        }

        [Test]
        public void SetTemperature_IsReversible()
        {
            var samples = TestGraphs.Samples();
            var sample = samples.Create(TestGraphs.BuildWater(new GraphEditor()), "room").Sample;
            samples.SetTemperature(sample.Id, 380);
            Assert.AreEqual(Phase.Liquid, samples.SetTemperature(sample.Id, 300).Sample.BehaviorState.Phase);
        }

        [TestCase(200.0)]
        [TestCase(500.0)]
        [TestCase(double.NaN)]
        public void SetTemperature_OutOfRange_Rejected(double k)
        {
            var samples = TestGraphs.Samples();
            var sample = samples.Create(TestGraphs.BuildWater(new GraphEditor()), "room").Sample;
            Assert.AreEqual(ErrorCode.OutOfRange, samples.SetTemperature(sample.Id, k).Error);
            Assert.AreEqual(298.15, samples.Find(sample.Id).Conditions.TemperatureK, 1e-9);
        }

        [Test]
        public void UnknownPreset_NotFound()
        {
            Assert.AreEqual(ErrorCode.NotFound,
                TestGraphs.Samples().Create(TestGraphs.BuildWater(new GraphEditor()), "arctic").Error);
        }
    }
}
