using System.Collections.Generic;
using System.IO;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Platform.Common;
using NUnit.Framework;

namespace DrMole.Tests
{
    // CHEMISTRY G1: local-state table, analysis, explicit charge edits and legacy ionic migration.
    public class LocalStateTableTests
    {
        [Test]
        public void EveryRow_HasConsistentElectronBookkeeping()
        {
            var keys = new HashSet<(Element, int, int)>();
            foreach (var state in LocalStates.All)
            {
                Assert.IsTrue(keys.Add((state.Element, state.Charge, state.ValenceUnits)), $"Duplicate {state.Element} {state.Charge} {state.ValenceUnits}");
                Assert.GreaterOrEqual(state.NonbondingElectrons, 0, $"{state.Element} {state.Charge}");
                bool isolatedMetal = ConnectionRules.IsMetal(state.Element) && state.Charge == 0;
                // d- and f-block ions can be open-shell (Fe3+ is d5).
                if (!isolatedMetal && !ElementData.OpenShellIons(state.Element)) Assert.AreEqual(0, state.NonbondingElectrons % 2, $"{state.Element} {state.Charge}: no radicals");
                Assert.IsFalse(string.IsNullOrEmpty(state.Source), $"{state.Element} {state.Charge}");
            }
        }

        [Test]
        public void NeutralRows_KeepLegacyBudgets_MetalsJoinOnlyAsCations()
        {
            foreach (Element e in System.Enum.GetValues(typeof(Element)))
            {
                var neutral = LocalStates.Find(e, 0);
                Assert.IsNotNull(neutral, e.ToString());
                if (ConnectionRules.IsMetal(e))
                {
                    Assert.AreEqual(0, neutral.ValenceUnits + neutral.IonicSlots, e.ToString());
                    var cation = LocalStates.Find(e, ConnectionRules.MaxConnections(e));
                    // Transition-metal ions bond to ligands by coordination (C14), not ionic links.
                    if (ElementData.IsDBlock(e)) Assert.AreEqual(6, cation.CoordinationSlots, e.ToString());
                    else Assert.AreEqual(ConnectionRules.MaxConnections(e), cation.IonicSlots, e.ToString());
                    Assert.AreEqual(cation.Charge, LocalStates.DefaultCharge(e));
                }
                else
                {
                    Assert.AreEqual(ConnectionRules.MaxConnections(e), neutral.ValenceUnits, e.ToString());
                    Assert.AreEqual(0, LocalStates.DefaultCharge(e));
                }
            }
        }

        [Test]
        public void Boron_IsElectronDeficient()
        {
            var b = LocalStates.Find(Element.B, 0);
            Assert.AreEqual(3, b.ValenceUnits);
            Assert.AreEqual(0, b.NonbondingElectrons, "Six electrons around B in BF3, not an octet");
        }
    }

    public class ChemistryAnalysisTests
    {
        static MolecularGraph Graph(Atom[] atoms, params Bond[] bonds) => new MolecularGraph(atoms, bonds);
        static Atom A(string id, Element e, int q = 0) => new Atom(id, e, q);
        static Bond B(string a, string b, int order = 1) => new Bond(a + b, a, b, order);

        static MolecularGraph Hydride(Element center, int hydrogens, int charge = 0)
        {
            var atoms = new List<Atom> { A("X", center, charge) };
            var bonds = new List<Bond>();
            for (int i = 0; i < hydrogens; i++)
            {
                atoms.Add(A("H" + i, Element.H));
                bonds.Add(B("X", "H" + i));
            }
            return new MolecularGraph(atoms, bonds);
        }

        [TestCase(Element.O, 2, 0, ShapeClass.Bent, 2)]
        [TestCase(Element.N, 3, 0, ShapeClass.TrigonalPyramidal, 1)]
        [TestCase(Element.C, 4, 0, ShapeClass.Tetrahedral, 0)]
        [TestCase(Element.N, 4, 1, ShapeClass.Tetrahedral, 0)]
        public void SecondRowCenters_GetVseprClass(Element center, int hydrogens, int charge, ShapeClass shape, int lonePairs)
        {
            var analysis = ChemistryAnalysis.Analyze(Hydride(center, hydrogens, charge));
            var x = analysis.Atom("X");
            Assert.IsTrue(analysis.Complete);
            Assert.AreEqual(shape, x.Shape);
            Assert.AreEqual(lonePairs, x.LonePairs);
            Assert.AreEqual(GeometrySupport.Supported, x.Support);
            Assert.AreEqual(charge, analysis.NetCharge);
        }

        [Test]
        public void MultipleBonds_UseOneDirection()
        {
            var co2 = ChemistryAnalysis.Analyze(Graph(new[] { A("C", Element.C), A("O1", Element.O), A("O2", Element.O) },
                B("C", "O1", 2), B("C", "O2", 2)));
            Assert.AreEqual(ShapeClass.Linear, co2.Atom("C").Shape);
            Assert.AreEqual(2, co2.Atom("O1").LonePairs);

            var hcn = ChemistryAnalysis.Analyze(Graph(new[] { A("H", Element.H), A("C", Element.C), A("N", Element.N) },
                B("H", "C"), B("C", "N", 3)));
            Assert.AreEqual(ShapeClass.Linear, hcn.Atom("C").Shape);
            Assert.AreEqual(1, hcn.Atom("N").LonePairs);

            var ethene = ChemistryAnalysis.Analyze(Graph(
                new[] { A("C1", Element.C), A("C2", Element.C), A("H1", Element.H), A("H2", Element.H), A("H3", Element.H), A("H4", Element.H) },
                B("C1", "C2", 2), B("C1", "H1"), B("C1", "H2"), B("C2", "H3"), B("C2", "H4")));
            Assert.AreEqual(ShapeClass.TrigonalPlanar, ethene.Atom("C1").Shape);
            Assert.AreEqual(GeometrySupport.Supported, ethene.Support);
        }

        [Test]
        public void BoronTrifluoride_IsTrigonalPlanarWithoutLonePairs()
        {
            var bf3 = ChemistryAnalysis.Analyze(Graph(
                new[] { A("B", Element.B), A("F1", Element.F), A("F2", Element.F), A("F3", Element.F) },
                B("B", "F1"), B("B", "F2"), B("B", "F3")));
            Assert.IsTrue(bf3.Complete);
            Assert.AreEqual(ShapeClass.TrigonalPlanar, bf3.Atom("B").Shape);
            Assert.AreEqual(0, bf3.Atom("B").LonePairs);
            Assert.AreEqual(3, bf3.Atom("F1").LonePairs);
        }

        [TestCase(Element.S)]
        [TestCase(Element.Se)]
        [TestCase(Element.P)]
        public void HeavierCenters_AreOnlyApproximate(Element center)
        {
            int h = center == Element.P ? 3 : 2;
            var analysis = ChemistryAnalysis.Analyze(Hydride(center, h));
            Assert.AreEqual(GeometrySupport.Approximate, analysis.Atom("X").Support);
            Assert.IsNotEmpty(analysis.Reasons);
        }

        [Test]
        public void PartialSite_IsConstruction_NotRadical()
        {
            var graph = Hydride(Element.C, 2);
            var analysis = ChemistryAnalysis.Analyze(graph);
            var c = analysis.Atom("X");
            Assert.IsFalse(analysis.Complete);
            Assert.AreEqual(2, c.OpenUnits);
            Assert.AreEqual(-1, c.LonePairs, "No lone pairs or radical assigned to an unfinished site");
            Assert.AreEqual(ShapeClass.None, c.Shape);
            Assert.AreEqual(GeometrySupport.Approximate, c.Support, "Shape is provisional");
            Assert.AreEqual(0, analysis.NetCharge, "No charge invented");
            Assert.AreEqual(3, graph.Atoms.Count, "No hydrogen added");
        }

        [Test]
        public void UnnamedStructure_AnalyzedWithoutCatalog()
        {
            // H3C-O-CH2-NH2 (methoxymethylamine) is not in the catalog.
            var atoms = new List<Atom> { A("C1", Element.C), A("O", Element.O), A("C2", Element.C), A("N", Element.N) };
            var bonds = new List<Bond> { B("C1", "O"), B("O", "C2"), B("C2", "N") };
            void H(string on, int n)
            {
                for (int i = 0; i < n; i++)
                {
                    var id = on + "H" + i;
                    atoms.Add(A(id, Element.H));
                    bonds.Add(B(on, id));
                }
            }
            H("C1", 3);
            H("C2", 2);
            H("N", 2);
            var graph = new MolecularGraph(atoms, bonds);
            var component = graph.Components()[0];
            Assert.AreNotEqual(RecognitionStatus.Recognized, ContentLoader.LoadBundled().Catalog.Recognize(component).Status);

            var analysis = ChemistryAnalysis.Analyze(component);
            Assert.IsTrue(analysis.Complete);
            Assert.AreEqual(GeometrySupport.Supported, analysis.Support);
            Assert.AreEqual(ShapeClass.Bent, analysis.Atom("O").Shape);
            Assert.AreEqual(ShapeClass.TrigonalPyramidal, analysis.Atom("N").Shape);
            Assert.AreEqual(ShapeClass.Tetrahedral, analysis.Atom("C2").Shape);
        }

        [Test]
        public void IonicAssembly_IsAnIllustration()
        {
            var nacl = ChemistryAnalysis.Analyze(Graph(new[] { A("Na", Element.Na, 1), A("Cl", Element.Cl, -1) },
                Bond.Association("l", "Na", "Cl")));
            Assert.IsTrue(nacl.Complete);
            Assert.AreEqual(GeometrySupport.Approximate, nacl.Support);
            Assert.AreEqual(0, nacl.NetCharge);
        }
    }

    public class ChargeEditTests
    {
        GraphEditor _editor;

        [SetUp] public void SetUp() => _editor = new GraphEditor();

        EditResult SetCharge(string atomId, int charge) =>
            _editor.Apply(new GraphCommand.SetCharge(atomId, charge), _editor.Current.Revision);

        [Test]
        public void Ammonium_ChargeOpensAFourthBond_AndUndoRestores()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.N, Element.H, Element.H, Element.H, Element.H);
            for (int i = 1; i < 4; i++) Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[i]).Ok);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, ids[0], ids[4]).Error, "Neutral N is full");

            Assert.IsTrue(SetCharge(ids[0], 1).Ok);
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[4]).Ok);
            Assert.AreEqual(1, _editor.Current.NetCharge);

            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            Assert.AreEqual(3, _editor.Current.Degree(ids[0]));
            Assert.AreEqual(1, _editor.Current.Charge(ids[0]), "Undo removes the bond first, then the charge");
            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            Assert.AreEqual(0, _editor.Current.Charge(ids[0]));
        }

        [Test]
        public void InvalidChargeEdits_ChangeNothing()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H, Element.H, Element.C);
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            TestGraphs.Bond(_editor, ids[0], ids[2]);
            int revision = _editor.Current.Revision;

            Assert.AreEqual(ErrorCode.UnsupportedStructure, SetCharge(ids[3], 1).Error, "C+ is not a supported state");
            Assert.AreEqual(ErrorCode.InvalidGraph, SetCharge(ids[0], -2).Error, "O2- cannot keep two bonds");
            Assert.AreEqual(ErrorCode.NotFound, SetCharge("missing", -1).Error);
            Assert.AreEqual(ErrorCode.StaleRevision,
                _editor.Apply(new GraphCommand.SetCharge(ids[3], 0), revision - 1).Error);
            Assert.AreEqual(revision, _editor.Current.Revision);
            Assert.AreEqual(0, _editor.Current.NetCharge);
            Assert.AreEqual(ErrorCode.UnsupportedStructure,
                _editor.Apply(new GraphCommand.AddAtom(Element.C, -4), revision).Error);
        }

        [Test]
        public void AssociatedIon_CannotLoseItsCharge()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.Cl, -1));
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            Assert.AreEqual(ErrorCode.InvalidGraph, SetCharge(ids[1], 0).Error);
            var bond = _editor.Current.FindBondBetween(ids[0], ids[1]).Id;
            _editor.Apply(new GraphCommand.RemoveBond(bond), _editor.Current.Revision);
            Assert.IsTrue(SetCharge(ids[1], 0).Ok, "Once separated the charge is the user's to change");
        }

        [Test]
        public void Validation_PreviewAndCommitAgree()
        {
            var ids = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.Cl, -1), (Element.C, 0));
            Assert.AreEqual(ErrorCode.None, _editor.Validate(new GraphCommand.AddBond(ids[0], ids[1])));
            Assert.AreEqual(ErrorCode.InvalidGraph, _editor.Validate(new GraphCommand.AddBond(ids[2], ids[1])));
            Assert.AreEqual(ErrorCode.None,
                ChemistryRules.JoinKind(_editor.Current, ids[0], ids[1], out var kind, out _));
            Assert.AreEqual(BondKind.Ionic, kind);
        }

        [Test]
        public void PresetsKeepChargesAndKinds()
        {
            var preset = new MolecularGraph(new[] { new Atom("n", Element.Na, 1), new Atom("c", Element.Cl, -1) },
                new[] { Bond.Association("l", "n", "c") });
            var result = _editor.Apply(new GraphCommand.AddModel(preset), _editor.Current.Revision);
            Assert.IsTrue(result.Ok);
            var ws = _editor.Current;
            Assert.AreEqual(1, ws.Charge(result.IdMap["n"]));
            Assert.AreEqual(BondKind.Ionic, ws.Bonds[0].Kind);
        }

        [Test]
        public void ValidateGraph_RejectsInconsistentKinds()
        {
            var sameSign = new MolecularGraph(new[] { new Atom("a", Element.Na, 1), new Atom("b", Element.K, 1) },
                new[] { Bond.Association("l", "a", "b") });
            Assert.AreEqual(ErrorCode.InvalidGraph, GraphEditor.ValidateGraph(sameSign, out _));
            var orderless = new MolecularGraph(new[] { new Atom("a", Element.H), new Atom("b", Element.H) },
                new[] { new Bond("l", "a", "b", 0) });
            Assert.AreEqual(ErrorCode.InvalidGraph, GraphEditor.ValidateGraph(orderless, out _));
        }
    }

    public class LegacyIonicMigrationTests
    {
        static MolecularGraph Legacy(Atom[] atoms, params Bond[] bonds) => new MolecularGraph(atoms, bonds);

        [Test]
        public void LegacyLinks_BecomeAssociationsWithDerivedCharges()
        {
            var mgo = LegacyIonic.Migrate(Legacy(new[] { new Atom("m", Element.Mg), new Atom("o", Element.O) },
                new Bond("l", "m", "o", 2)));
            Assert.AreEqual(2, mgo.Charge("m"));
            Assert.AreEqual(-2, mgo.Charge("o"));
            Assert.AreEqual(BondKind.Ionic, mgo.Bonds[0].Kind);
            Assert.AreEqual("l", mgo.Bonds[0].Id, "Bond ids are kept");
            Assert.AreEqual(ErrorCode.None, GraphEditor.ValidateGraph(mgo, out _));

            var naoh = LegacyIonic.Migrate(Legacy(
                new[] { new Atom("n", Element.Na), new Atom("o", Element.O), new Atom("h", Element.H) },
                new Bond("l", "n", "o"), new Bond("c", "o", "h")));
            Assert.AreEqual(-1, naoh.Charge("o"));
            Assert.AreEqual(0, naoh.Charge("h"));
            Assert.AreEqual(BondKind.Covalent, naoh.FindBond("c").Kind);
            Assert.AreEqual(1, naoh.FindBond("c").Order);
        }

        [Test]
        public void LegacyPartialAssembly_StaysValidButUnsupported()
        {
            // Old rules showed Mg with one chloride as Mg+; that charge is kept, not corrected.
            var partial = LegacyIonic.Migrate(Legacy(new[] { new Atom("m", Element.Mg), new Atom("c", Element.Cl) },
                new Bond("l", "m", "c")));
            Assert.AreEqual(1, partial.Charge("m"));
            Assert.AreEqual(ErrorCode.None, GraphEditor.ValidateGraph(partial, out _));
            var analysis = ChemistryAnalysis.Analyze(partial);
            Assert.AreEqual(GeometrySupport.Unsupported, analysis.Atom("m").Support);
            Assert.AreEqual(0, partial.FreeIonicSlots("m"), "Unsupported states take no new links");

            var editor = new GraphEditor();
            var restored = editor.Apply(new GraphCommand.Restore(partial), 0);
            Assert.IsTrue(restored.Ok);
            Assert.IsTrue(editor.Apply(new GraphCommand.SetCharge(restored.IdMap["m"], 2), editor.Current.Revision).Ok,
                "The user can move it to a supported state");
        }

        [Test]
        public void CovalentGraphs_AreUnchanged()
        {
            var water = TestGraphs.Water();
            var migrated = LegacyIonic.Migrate(water);
            foreach (var atom in migrated.Atoms) Assert.AreEqual(0, atom.Charge);
            foreach (var bond in migrated.Bonds) Assert.AreEqual(BondKind.Covalent, bond.Kind);
        }
    }

    public class ChargeSaveTests
    {
        string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "drmole-charge-" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        const string LegacyWorkspace =
            "\"workspace\":{\"atoms\":[{\"id\":\"a1\",\"element\":\"Na\",\"x\":0.1},{\"id\":\"a2\",\"element\":\"Cl\"}," +
            "{\"id\":\"a3\",\"element\":\"O\"},{\"id\":\"a4\",\"element\":\"H\"},{\"id\":\"a5\",\"element\":\"H\"}]," +
            "\"bonds\":[{\"id\":\"b1\",\"a\":\"a1\",\"b\":\"a2\",\"order\":1},{\"id\":\"b2\",\"a\":\"a3\",\"b\":\"a4\",\"order\":1}," +
            "{\"id\":\"b3\",\"a\":\"a3\",\"b\":\"a5\",\"order\":1}]}";

        static void AssertMigrated(ModelRecord model)
        {
            Assert.AreEqual(1, model.Atoms[0].Charge);
            Assert.AreEqual(-1, model.Atoms[1].Charge);
            Assert.AreEqual(0, model.Atoms[2].Charge);
            Assert.AreEqual(0.1, model.Atoms[0].X, 1e-9, "Poses kept");
            Assert.AreEqual(BondKind.Ionic, model.Bonds[0].Kind);
            Assert.AreEqual(0, model.Bonds[0].Order);
            Assert.AreEqual(BondKind.Covalent, model.Bonds[1].Kind);
            Assert.AreEqual(1, model.Bonds[1].Order);
        }

        [Test]
        public void LegacyDiscovery_MigratesOnce_ThenRoundTrips()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"),
                "{\"schemaVersion\":3,\"introCompleted\":true,\"completedExperiments\":[],\"entries\":[{\"id\":\"d1\"," +
                "\"createdUtc\":\"2026-10-26T00:00:00Z\",\"title\":\"t\",\"observation\":\"o\"," + LegacyWorkspace +
                ",\"samples\":[],\"sourceRefs\":[]}]}");
            var store = new FileDiscoveryStore(_dir);
            var read = store.Read();
            Assert.AreEqual(StoreStatus.Ok, read.Status);
            AssertMigrated(read.File.Entries[0].Workspace);

            var snapshot = DiscoveryService.ToSnapshot(read.File.Entries[0].Workspace);
            Assert.AreEqual(ErrorCode.None, GraphEditor.ValidateGraph(snapshot, out var detail), detail);
            var content = ContentLoader.LoadBundled();
            Assert.AreEqual("sodium-chloride", content.Catalog.Recognize(snapshot.ComponentOf("a1")).Compound?.Id,
                "Migrated legacy NaCl keeps its identity");
            Assert.AreEqual("water", content.Catalog.Recognize(snapshot.ComponentOf("a3")).Compound?.Id);

            Assert.IsTrue(store.Write(read.File, out detail), detail);
            var again = store.Read();
            Assert.AreEqual(DiscoveryFile.CurrentSchemaVersion, again.File.SchemaVersion);
            AssertMigrated(again.File.Entries[0].Workspace);
        }

        [Test]
        public void LegacySession_Migrates_AndNewSessionsKeepCharges()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "lab-session.json"),
                "{\"schemaVersion\":2,\"savedUtc\":\"2026-10-26T00:00:00Z\",\"experiment\":{\"id\":\"session\",\"title\":\"\"," +
                "\"observation\":\"\"," + LegacyWorkspace + ",\"samples\":[],\"sourceRefs\":[]},\"tools\":[]}");
            var store = new FileLabSessionStore(_dir);
            Assert.AreEqual(StoreStatus.Ok, store.Read(out var session, out var detail), detail);
            AssertMigrated(session.Experiment.Workspace);

            // A lone ion keeps its charge in a new session.
            session.Experiment.Workspace.Atoms.Add(new AtomRecord { Id = "a6", Element = Element.O, Charge = -2 });
            Assert.IsTrue(store.Write(session, out detail), detail);
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_dir).Read(out var reread, out detail), detail);
            AssertMigrated(reread.Experiment.Workspace);
            Assert.AreEqual(-2, reread.Experiment.Workspace.Atoms[5].Charge);
        }

        [Test]
        public void NewerRuleVersion_IsProtected()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"),
                "{\"schemaVersion\":4,\"ruleVersion\":" + (LocalStates.RuleVersion + 1) + ",\"entries\":[]}");
            Assert.AreEqual(StoreStatus.NewerVersion, new FileDiscoveryStore(_dir).Read().Status);
        }

        [Test]
        public void UnknownBondKind_ReadsCorrupt()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"),
                "{\"schemaVersion\":4,\"ruleVersion\":1,\"entries\":[{\"id\":\"d1\",\"workspace\":{\"atoms\":[{\"id\":\"a1\",\"element\":\"H\"}," +
                "{\"id\":\"a2\",\"element\":\"H\"}],\"bonds\":[{\"id\":\"b1\",\"a\":\"a1\",\"b\":\"a2\",\"order\":1,\"kind\":\"Metallic\"}]}," +
                "\"samples\":[],\"sourceRefs\":[]}]}");
            Assert.AreEqual(StoreStatus.Corrupt, new FileDiscoveryStore(_dir).Read().Status);
        }
    }
}
