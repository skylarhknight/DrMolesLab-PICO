using System.Linq;
using System.Collections.Generic;
using System.IO;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Platform.Common;
using NUnit.Framework;

namespace DrMole.Tests
{
    // CHEM07 multiple bonds, CHEM08 ionic formula units, CHEM09 solid reference phase.
    public class BondOrderTests
    {
        GraphEditor _editor;

        [SetUp] public void SetUp() => _editor = new GraphEditor();

        string BondBetween(string a, string b) => _editor.Current.FindBondBetween(a, b).Id;

        EditResult SetOrder(string bondId, int order) =>
            _editor.Apply(new GraphCommand.SetBondOrder(bondId, order), _editor.Current.Revision);

        [Test]
        public void OxygenDouble_NitrogenTriple_Allowed()
        {
            var o = TestGraphs.AddAtoms(_editor, Element.O, Element.O);
            TestGraphs.Bond(_editor, o[0], o[1]);
            Assert.IsTrue(SetOrder(BondBetween(o[0], o[1]), 2).Ok);
            Assert.AreEqual(0, _editor.Current.FreeConnections(o[0]));

            var n = TestGraphs.AddAtoms(_editor, Element.N, Element.N);
            TestGraphs.Bond(_editor, n[0], n[1]);
            Assert.IsTrue(SetOrder(BondBetween(n[0], n[1]), 3).Ok);
            Assert.AreEqual(3, _editor.Current.FindBondBetween(n[0], n[1]).Order);
        }

        [Test]
        public void OrderBeyondConnections_Rejected()
        {
            var h = TestGraphs.AddAtoms(_editor, Element.H, Element.H);
            TestGraphs.Bond(_editor, h[0], h[1]);
            Assert.AreEqual(ErrorCode.InvalidGraph, SetOrder(BondBetween(h[0], h[1]), 2).Error);

            var c = TestGraphs.AddAtoms(_editor, Element.C, Element.Cl);
            TestGraphs.Bond(_editor, c[0], c[1]);
            Assert.AreEqual(ErrorCode.InvalidGraph, SetOrder(BondBetween(c[0], c[1]), 3).Error);

            Assert.AreEqual(ErrorCode.InvalidGraph, SetOrder(BondBetween(c[0], c[1]), 4).Error);
        }

        [Test]
        public void SaturatedCarbon_CannotTakeDoubleBond()
        {
            // C bonded to three H and one C has no free connection for a C=C.
            var ids = TestGraphs.AddAtoms(_editor, Element.C, Element.C, Element.H, Element.H, Element.H);
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            for (int i = 2; i < 5; i++) TestGraphs.Bond(_editor, ids[0], ids[i]);
            Assert.AreEqual(ErrorCode.InvalidGraph, SetOrder(BondBetween(ids[0], ids[1]), 2).Error);
        }

        [Test]
        public void NextBondOrder_CyclesUpThenBackToSingle()
        {
            var c = TestGraphs.AddAtoms(_editor, Element.C, Element.C);
            TestGraphs.Bond(_editor, c[0], c[1]);
            var bond = BondBetween(c[0], c[1]);
            Assert.AreEqual(2, GraphEditor.NextBondOrder(_editor.Current, bond));
            SetOrder(bond, 2);
            Assert.AreEqual(3, GraphEditor.NextBondOrder(_editor.Current, bond));
            SetOrder(bond, 3);
            Assert.AreEqual(1, GraphEditor.NextBondOrder(_editor.Current, bond));

            // C=O: oxygen is full at 2, so the cycle skips triple.
            var co = TestGraphs.AddAtoms(_editor, Element.C, Element.O);
            TestGraphs.Bond(_editor, co[0], co[1]);
            var cob = BondBetween(co[0], co[1]);
            SetOrder(cob, 2);
            Assert.AreEqual(1, GraphEditor.NextBondOrder(_editor.Current, cob));

            // H-H cannot change at all.
            var h = TestGraphs.AddAtoms(_editor, Element.H, Element.H);
            TestGraphs.Bond(_editor, h[0], h[1]);
            Assert.AreEqual(0, GraphEditor.NextBondOrder(_editor.Current, BondBetween(h[0], h[1])));
        }

        [Test]
        public void Undo_RestoresPreviousOrder()
        {
            var o = TestGraphs.AddAtoms(_editor, Element.O, Element.O);
            TestGraphs.Bond(_editor, o[0], o[1]);
            SetOrder(BondBetween(o[0], o[1]), 2);
            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            Assert.AreEqual(1, _editor.Current.FindBondBetween(o[0], o[1]).Order);
        }
    }

    // CHEM08 formula units under CHEM11: ions are charged explicitly; a join only associates them.
    public class IonicRuleTests
    {
        GraphEditor _editor;

        [SetUp] public void SetUp() => _editor = new GraphEditor();

        [Test]
        public void MagnesiumOxide_AssociatesExplicitIons()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Mg, 2), (Element.O, -2));
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok);
            var ws = _editor.Current;
            var bond = ws.FindBondBetween(ids[0], ids[1]);
            Assert.AreEqual(BondKind.Ionic, bond.Kind);
            Assert.AreEqual(0, bond.Order, "An association has no covalent order");
            Assert.IsTrue(ws.IsIonic(bond));
            Assert.AreEqual(2, ws.Charge(ids[0]));
            Assert.AreEqual(-2, ws.Charge(ids[1]));
            Assert.AreEqual(0, ws.NetCharge);
        }

        [Test]
        public void MagnesiumChloride_TakesTwoChlorides()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Mg, 2), (Element.Cl, -1), (Element.Cl, -1), (Element.Cl, -1));
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok);
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[2]).Ok);
            int revision = _editor.Current.Revision;
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, ids[0], ids[3]).Error);
            Assert.AreEqual(revision, _editor.Current.Revision, "A rejected join changes nothing");
        }

        [Test]
        public void NeutralAtoms_DoNotBecomeIonsByJoining()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.Na, Element.Cl);
            var result = TestGraphs.Bond(_editor, ids[0], ids[1]);
            Assert.AreEqual(ErrorCode.InvalidGraph, result.Error);
            StringAssert.Contains("ions", result.Detail);
            Assert.AreEqual(0, _editor.Current.Charge(ids[0]));
            Assert.AreEqual(0, _editor.Current.Charge(ids[1]));
        }

        [TestCase(Element.Na, 1, Element.C, 0)]
        [TestCase(Element.Na, 1, Element.Na, 1)]
        [TestCase(Element.Mg, 2, Element.Al, 3)]
        [TestCase(Element.K, 1, Element.Si, 0)]
        [TestCase(Element.Cl, -1, Element.C, 0)]
        public void UnsupportedLinks_Rejected(Element a, int qa, Element b, int qb)
        {
            var ids = TestGraphs.AddIons(_editor, (a, qa), (b, qb));
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, ids[0], ids[1]).Error);
        }

        // F02 whole table: every element can be taken; noble gases never join; other metals link as their S18 cations.
        [Test]
        public void WholeTable_RulesFollowFamily()
        {
            Assert.AreEqual(118, System.Enum.GetValues(typeof(Element)).Length);
            Assert.AreEqual(0, ConnectionRules.MaxConnections(Element.He));
            Assert.AreEqual(new[] { 0 }, LocalStates.Charges(Element.Xe).ToArray());
            Assert.IsTrue(ConnectionRules.IsMetal(Element.Fe));
            Assert.AreEqual(new[] { 0, 3, 2 }, LocalStates.Charges(Element.Fe).ToArray());
            Assert.AreEqual(3, LocalStates.DefaultCharge(Element.Fe));
            Assert.AreEqual(3, ConnectionRules.MaxConnections(Element.Sb));
            Assert.AreEqual(2, LocalStates.Find(Element.Sb, 0).NonbondingElectrons, "One lone pair on Sb");
            Assert.IsNotNull(LocalStates.Find(Element.At, -1), "Astatide like iodide");
            Assert.IsNull(LocalStates.Find(Element.Mn, 7), "Above +6 is outside the ionic model");
            Assert.AreEqual(6, LocalStates.Period(Element.Au));
        }

        [Test]
        public void NobleGas_JoinExplainsNoBonds()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Ne, 0), (Element.H, 0));
            var result = TestGraphs.Bond(_editor, ids[0], ids[1]);
            Assert.AreEqual(ErrorCode.InvalidGraph, result.Error);
            StringAssert.Contains("noble gas", result.Detail);
        }

        [Test]
        public void IonicLink_OrderCannotBePinched()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.Cl, -1));
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            var bond = _editor.Current.FindBondBetween(ids[0], ids[1]).Id;
            Assert.AreEqual(0, GraphEditor.NextBondOrder(_editor.Current, bond));
            Assert.AreEqual(ErrorCode.UnsupportedOperation,
                _editor.Apply(new GraphCommand.SetBondOrder(bond, 2), _editor.Current.Revision).Error);
        }

        [Test]
        public void SodiumHydroxide_MixesIonicAndCovalent()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.O, -1), (Element.H, 0));
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok);
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[1], ids[2]).Ok);
            var ws = _editor.Current;
            Assert.IsTrue(ws.IsIonic(ws.FindBondBetween(ids[0], ids[1])));
            Assert.IsFalse(ws.IsIonic(ws.FindBondBetween(ids[1], ids[2])));
            Assert.AreEqual(-1, ws.Charge(ids[1]));
            Assert.AreEqual(0, ws.FreeConnections(ids[1]));
        }

        [Test]
        public void Separation_KeepsCharges_AndRejoins()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.Cl, -1));
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            var bond = _editor.Current.FindBondBetween(ids[0], ids[1]).Id;
            Assert.IsTrue(_editor.Apply(new GraphCommand.RemoveBond(bond), _editor.Current.Revision).Ok);
            var ws = _editor.Current;
            Assert.AreEqual(2, ws.Components().Count);
            Assert.AreEqual(1, ws.Charge(ids[0]), "Na+ stays an ion after separation");
            Assert.AreEqual(-1, ws.Charge(ids[1]));
            Assert.AreEqual(0, ws.NetCharge, "Workspace charge does not depend on splits");
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok, "The ions associate again");
        }
    }

    // Bundled CHEM07-09 content: recognition by bond order, ionic units, reference phases, geometry.
    public class ExpandedContentTests
    {
        static LabContent _content;

        [OneTimeSetUp] public void Load() => _content = ContentLoader.LoadBundled();

        static ModelSnapshot Build(GraphEditor editor, Element[] elements, params (int a, int b, int order)[] bonds)
        {
            var ids = TestGraphs.AddAtoms(editor, elements);
            foreach (var (a, b, order) in bonds)
            {
                Assert.IsTrue(TestGraphs.Bond(editor, ids[a], ids[b]).Ok, $"{elements[a]}-{elements[b]}");
                if (order > 1 && !editor.Current.IsIonic(editor.Current.FindBondBetween(ids[a], ids[b])))
                    Assert.IsTrue(editor.Apply(new GraphCommand.SetBondOrder(editor.Current.FindBondBetween(ids[a], ids[b]).Id, order),
                        editor.Current.Revision).Ok);
            }
            return editor.Current.ComponentOf(ids[0]);
        }

        [Test]
        public void Ethene_RecognizedOnlyWithDoubleBond()
        {
            var e = new[] { Element.C, Element.C, Element.H, Element.H, Element.H, Element.H };
            var single = Build(new GraphEditor(), e, (0, 1, 1), (0, 2, 1), (0, 3, 1), (1, 4, 1), (1, 5, 1));
            Assert.AreEqual(RecognitionStatus.Incomplete, _content.Catalog.Recognize(single).Status);
            var dbl = Build(new GraphEditor(), e, (0, 1, 2), (0, 2, 1), (0, 3, 1), (1, 4, 1), (1, 5, 1));
            var r = _content.Catalog.Recognize(dbl);
            Assert.AreEqual(RecognitionStatus.Recognized, r.Status);
            Assert.AreEqual("ethene", r.Compound.Id);
        }

        [Test]
        public void MultipleBondMolecules_Recognized()
        {
            Assert.AreEqual("oxygen", _content.Catalog.Recognize(Build(new GraphEditor(), new[] { Element.O, Element.O }, (0, 1, 2))).Compound?.Id);
            Assert.AreEqual("nitrogen", _content.Catalog.Recognize(Build(new GraphEditor(), new[] { Element.N, Element.N }, (0, 1, 3))).Compound?.Id);
            Assert.AreEqual("carbon-dioxide", _content.Catalog.Recognize(
                Build(new GraphEditor(), new[] { Element.C, Element.O, Element.O }, (0, 1, 2), (0, 2, 2))).Compound?.Id);
            Assert.AreEqual("hydrogen-cyanide", _content.Catalog.Recognize(
                Build(new GraphEditor(), new[] { Element.H, Element.C, Element.N }, (0, 1, 1), (1, 2, 3))).Compound?.Id);
        }

        [Test]
        public void IonicUnits_Recognized()
        {
            Assert.AreEqual("sodium-chloride", _content.Catalog.Recognize(BuildIons(new[] { (Element.Na, 1), (Element.Cl, -1) }, (0, 1))).Compound?.Id);
            Assert.AreEqual("magnesium-oxide", _content.Catalog.Recognize(BuildIons(new[] { (Element.Mg, 2), (Element.O, -2) }, (0, 1))).Compound?.Id);
            Assert.AreEqual("magnesium-chloride", _content.Catalog.Recognize(
                BuildIons(new[] { (Element.Cl, -1), (Element.Mg, 2), (Element.Cl, -1) }, (1, 0), (1, 2))).Compound?.Id);
            Assert.AreEqual("sodium-hydroxide", _content.Catalog.Recognize(
                BuildIons(new[] { (Element.Na, 1), (Element.O, -1), (Element.H, 0) }, (0, 1), (1, 2))).Compound?.Id);
        }

        static ModelSnapshot BuildIons((Element, int)[] atoms, params (int a, int b)[] links)
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddIons(editor, atoms);
            foreach (var (a, b) in links) Assert.IsTrue(TestGraphs.Bond(editor, ids[a], ids[b]).Ok);
            return editor.Current.ComponentOf(ids[0]);
        }

        [TestCase("iodine", Phase.Solid)]
        [TestCase("white-phosphorus", Phase.Solid)]
        [TestCase("sulfur", Phase.Solid)]
        [TestCase("sodium-chloride", Phase.Solid)]
        [TestCase("magnesium-oxide", Phase.Solid)]
        [TestCase("methanol", Phase.Liquid)]
        [TestCase("hydrogen-cyanide", Phase.Liquid)]
        [TestCase("carbon-dioxide", Phase.Vapor)]
        [TestCase("acetylene", Phase.Vapor)]
        [TestCase("methane", Phase.Vapor)]
        public void ReferencePhase_At25C(string compoundId, Phase expected)
        {
            var compound = _content.Catalog.Find(compoundId);
            var profile = _content.Profile(compound.BehaviorProfileId);
            Assert.AreEqual(expected, profile.Evaluate(new Conditions(298.15, 101325)).Phase);
        }

        [Test]
        public void ExistingCompounds_StillReferenceLiquidOrGas()
        {
            foreach (var id in new[] { "ammonia", "bromine", "carbon-tetrachloride", "ethanol", "dimethyl-ether" })
            {
                var profile = _content.Profile(_content.Catalog.Find(id).BehaviorProfileId);
                Assert.AreNotEqual(Phase.Solid, profile.Evaluate(new Conditions(298.15, 101325)).Phase, id);
            }
        }

        [Test]
        public void Molecules_HaveSourcedConformers_IonicUnitsIllustrations()
        {
            foreach (var compound in _content.Catalog.Compounds)
            {
                bool ionic = compound.Graph.HasMetal;
                Assert.AreEqual(ionic, compound.Conformer.IsIllustration, compound.Id);
                if (ionic) continue;
                Assert.AreEqual("angstrom", compound.Conformer.Unit, compound.Id);
                // Every bond is a plausible covalent length; a misplaced atom or swapped id would fail this.
                // H-H (0.741 Å, S91) is the shortest covalent bond.
                foreach (var bond in compound.Graph.Bonds)
                {
                    var a = compound.Conformer.Positions[bond.AtomA];
                    var b = compound.Conformer.Positions[bond.AtomB];
                    double r = System.Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
                    Assert.That(r, Is.InRange(0.7, 2.8), $"{compound.Id} {bond.Id}");
                }
            }
        }

        [TestCase("oxygen", "O1", "O2", 1.208)]
        [TestCase("nitrogen", "N1", "N2", 1.098)]
        [TestCase("carbon-dioxide", "C1", "O2", 1.162)]
        [TestCase("ethene", "C1", "C2", 1.339)]
        [TestCase("acetylene", "C1", "C2", 1.203)]
        [TestCase("chloroform", "C1", "Cl3", 1.762)]
        [TestCase("acetone", "C1", "O2", 1.214)]
        [TestCase("methylamine", "C1", "N2", 1.471)]
        [TestCase("sulfur", "S1", "S2", 2.059)]
        [TestCase("hydrogen", "H1", "H2", 0.741)]
        [TestCase("cis-but-2-ene", "C1", "C2", 1.346)]
        [TestCase("cis-but-2-ene", "C1", "C3", 1.506)]
        [TestCase("trans-but-2-ene", "C1", "C2", 1.347)]
        [TestCase("trans-but-2-ene", "C2", "C4", 1.508)]
        public void Conformer_MatchesSourcedBondLength(string compoundId, string a, string b, double expected)
        {
            var p = _content.Catalog.Find(compoundId).Conformer.Positions;
            var u = p[a];
            var v = p[b];
            double r = System.Math.Sqrt((u.X - v.X) * (u.X - v.X) + (u.Y - v.Y) * (u.Y - v.Y) + (u.Z - v.Z) * (u.Z - v.Z));
            Assert.AreEqual(expected, r, 0.002);
        }
    }

    public class BondOrderSaveTests
    {
        string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "drmole-order-" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Test]
        public void Schema1File_ReadsSingleBonds()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"),
                "{\"schemaVersion\":1,\"introCompleted\":true,\"entries\":[{\"id\":\"d1\",\"createdUtc\":\"2026-10-20T00:00:00Z\"," +
                "\"title\":\"t\",\"observation\":\"o\",\"workspace\":{\"atoms\":[{\"id\":\"a1\",\"element\":\"O\"},{\"id\":\"a2\",\"element\":\"H\"}]," +
                "\"bonds\":[{\"id\":\"b1\",\"a\":\"a1\",\"b\":\"a2\"}]},\"samples\":[],\"sourceRefs\":[]}]}");
            var read = new FileDiscoveryStore(_dir).Read();
            Assert.AreEqual(StoreStatus.Ok, read.Status);
            Assert.AreEqual(1, read.File.Entries[0].Workspace.Bonds[0].Order);
        }

        [Test]
        public void BondOrder_RoundTrips()
        {
            var file = new DiscoveryFile();
            var entry = new DiscoveryRecord { Id = "d1", CreatedUtc = "2026-10-26T00:00:00Z", Title = "O2", Observation = "o" };
            entry.Workspace.Atoms.Add(new AtomRecord { Id = "a1", Element = Element.O });
            entry.Workspace.Atoms.Add(new AtomRecord { Id = "a2", Element = Element.O });
            entry.Workspace.Bonds.Add(new BondRecord { Id = "b1", A = "a1", B = "a2", Order = 2 });
            file.Entries.Add(entry);
            var store = new FileDiscoveryStore(_dir);
            Assert.IsTrue(store.Write(file, out var detail), detail);
            var read = store.Read();
            Assert.AreEqual(StoreStatus.Ok, read.Status);
            Assert.AreEqual(2, read.File.Entries[0].Workspace.Bonds[0].Order);
            Assert.AreEqual(DiscoveryFile.CurrentSchemaVersion, read.File.SchemaVersion);
        }
    }
}
