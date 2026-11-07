using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // T1: CHEM01 limits, self/duplicate-bond rejection, detach preserves atoms, undo/revision rules.
    public class GraphEditorTests
    {
        GraphEditor _editor;

        [SetUp] public void SetUp() => _editor = new GraphEditor();

        [Test]
        public void AddAtom_IncrementsRevisionAndReturnsId()
        {
            var result = _editor.Apply(new GraphCommand.AddAtom(Element.H), 0);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(1, result.Workspace.Revision);
            Assert.AreEqual(1, result.CreatedIds.Count);
            Assert.AreEqual(Element.H, _editor.Current.FindAtom(result.CreatedIds[0]).Element);
        }

        [Test]
        public void StaleRevision_LeavesStateUnchanged()
        {
            TestGraphs.AddAtoms(_editor, Element.H);
            var before = _editor.Current;
            var result = _editor.Apply(new GraphCommand.AddAtom(Element.O), 0);
            Assert.AreEqual(ErrorCode.StaleRevision, result.Error);
            Assert.AreSame(before, _editor.Current);
        }

        [Test]
        public void SelfBond_Rejected()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.C);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, ids[0], ids[0]).Error);
        }

        [Test]
        public void DuplicateBond_Rejected()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.C, Element.O);
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok);
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, ids[1], ids[0]).Error);
        }

        [Test]
        public void MissingEndpoint_NotFound()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.C);
            Assert.AreEqual(ErrorCode.NotFound, TestGraphs.Bond(_editor, ids[0], "nope").Error);
        }

        [TestCase(Element.H, 1)]
        [TestCase(Element.O, 2)]
        [TestCase(Element.C, 4)]
        public void ConnectionLimits_FollowChem01(Element center, int limit)
        {
            var c = TestGraphs.AddAtoms(_editor, center)[0];
            for (int i = 0; i < limit; i++)
            {
                var h = TestGraphs.AddAtoms(_editor, Element.H)[0];
                Assert.IsTrue(TestGraphs.Bond(_editor, c, h).Ok, $"bond {i + 1} of {limit}");
            }
            var extra = TestGraphs.AddAtoms(_editor, Element.H)[0];
            Assert.AreEqual(ErrorCode.InvalidGraph, TestGraphs.Bond(_editor, c, extra).Error);
        }

        [Test]
        public void RemoveBond_SplitsWithoutDestroyingAtoms()
        {
            var model = TestGraphs.BuildWater(_editor);
            var bond = model.Bonds[0];
            var result = _editor.Apply(new GraphCommand.RemoveBond(bond.Id), _editor.Current.Revision);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(3, _editor.Current.Atoms.Count);
            Assert.AreEqual(2, _editor.Current.Components().Count);
        }

        [Test]
        public void RemoveAtom_RemovesIncidentBondsInSameTransaction()
        {
            var model = TestGraphs.BuildWater(_editor);
            var oxygen = model.Atoms[0].Id;
            var result = _editor.Apply(new GraphCommand.RemoveAtom(oxygen), _editor.Current.Revision);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(0, _editor.Current.Bonds.Count);
            Assert.AreEqual(2, _editor.Current.Atoms.Count);
        }

        [Test]
        public void RemoveModel_RemovesOneCompleteComponent_AndUndoRedoPreserveIdentity()
        {
            var chiral = new MolecularGraph(
                new[] { new Atom("C", Element.C), new Atom("H", Element.H), new Atom("F", Element.F),
                    new Atom("Cl", Element.Cl), new Atom("Br", Element.Br) },
                new[] { new Bond("CH", "C", "H"), new Bond("CF", "C", "F"),
                    new Bond("CCl", "C", "Cl"), new Bond("CBr", "C", "Br") },
                new[] { new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, -1) });
            var added = _editor.Apply(new GraphCommand.AddModel(chiral), _editor.Current.Revision);
            Assert.IsTrue(added.Ok, added.Detail);
            var ions = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.Cl, -1));
            Assert.IsTrue(TestGraphs.Bond(_editor, ions[0], ions[1]).Ok);
            var before = _editor.Current;
            Assert.AreEqual(1, before.Stereo.Count);
            _editor.ForgetHistory();
            int raised = 0;
            _editor.WorkspaceChanged += _ => raised++;
            var command = new GraphCommand.RemoveModel(added.IdMap["H"]);

            var removed = _editor.Apply(command, before.Revision);
            Assert.IsTrue(removed.Ok, removed.Detail);
            Assert.AreSame(command, _editor.LastCommand);
            Assert.AreEqual(before.Revision + 1, _editor.Current.Revision);
            Assert.AreEqual(1, raised, "The entire model is removed by one commit.");
            Assert.AreEqual(2, _editor.Current.Atoms.Count, "The separate ionic model remains.");
            Assert.AreEqual(1, _editor.Current.Bonds.Count);
            Assert.AreEqual(BondKind.Ionic, _editor.Current.Bonds[0].Kind);
            Assert.AreEqual(1, _editor.Current.FindAtom(ions[0]).Charge);
            Assert.AreEqual(-1, _editor.Current.FindAtom(ions[1]).Charge);
            Assert.AreEqual(0, _editor.Current.Stereo.Count, "Removed stereocenters leave no orphan configuration.");
            Assert.IsEmpty(removed.CreatedIds);
            var remaining = _editor.Current;

            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), remaining.Revision).Ok);
            CollectionAssert.AreEqual(before.Atoms, _editor.Current.Atoms);
            CollectionAssert.AreEqual(before.Bonds, _editor.Current.Bonds);
            CollectionAssert.AreEqual(before.Stereo, _editor.Current.Stereo);
            Assert.IsFalse(_editor.CanUndo, "One Undo restores the whole removed model.");
            Assert.IsTrue(_editor.Apply(new GraphCommand.Redo(), _editor.Current.Revision).Ok);
            CollectionAssert.AreEqual(remaining.Atoms, _editor.Current.Atoms);
            CollectionAssert.AreEqual(remaining.Bonds, _editor.Current.Bonds);
            Assert.IsEmpty(_editor.Current.Stereo);
        }

        [Test]
        public void RemoveModel_IsolatedAtomIsOneModel()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.C, Element.O);
            var result = _editor.Apply(new GraphCommand.RemoveModel(ids[1]), _editor.Current.Revision);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(1, _editor.Current.Atoms.Count);
            Assert.AreEqual(ids[0], _editor.Current.Atoms[0].Id);
        }

        [TestCase(BondKind.Covalent)]
        [TestCase(BondKind.Ionic)]
        [TestCase(BondKind.Coordinate)]
        public void RemoveModel_FollowsAllConnectionKinds_AndUndoRestoresThem(BondKind kind)
        {
            string anchor;
            if (kind == BondKind.Ionic)
            {
                var ions = TestGraphs.AddIons(_editor, (Element.Na, 1), (Element.Cl, -1));
                Assert.IsTrue(TestGraphs.Bond(_editor, ions[0], ions[1]).Ok);
                anchor = ions[1];
            }
            else if (kind == BondKind.Coordinate)
            {
                var ids = TestGraphs.AddAtoms(_editor, Element.B, Element.F, Element.F, Element.F,
                    Element.N, Element.H, Element.H, Element.H);
                for (int i = 1; i <= 3; i++) Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[i]).Ok);
                for (int i = 5; i <= 7; i++) Assert.IsTrue(TestGraphs.Bond(_editor, ids[4], ids[i]).Ok);
                Assert.IsTrue(TestGraphs.Bond(_editor, ids[4], ids[0]).Ok);
                Assert.AreEqual(BondKind.Coordinate, _editor.Current.FindBondBetween(ids[4], ids[0]).Kind);
                anchor = ids[5];
            }
            else
            {
                var ids = TestGraphs.AddAtoms(_editor, Element.C, Element.C, Element.C);
                Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok);
                Assert.IsTrue(TestGraphs.Bond(_editor, ids[1], ids[2]).Ok);
                Assert.IsTrue(TestGraphs.Bond(_editor, ids[2], ids[0]).Ok);
                anchor = ids[2];
            }
            var before = _editor.Current;
            Assert.IsTrue(_editor.Apply(new GraphCommand.RemoveModel(anchor), before.Revision).Ok);
            Assert.IsTrue(_editor.Current.IsEmpty);
            Assert.IsEmpty(_editor.Current.Components());
            Assert.IsEmpty(_editor.Current.Bonds);
            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            CollectionAssert.AreEqual(before.Atoms, _editor.Current.Atoms, "Charges and ids survive disposal undo.");
            CollectionAssert.AreEqual(before.Bonds, _editor.Current.Bonds, "Bond kinds, orders and ids survive disposal undo.");
        }

        [Test]
        public void RemoveModel_StaleArmCannotDeleteANewlyJoinedComponent()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.C, Element.C, Element.C);
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[1]).Ok);
            int armedRevision = _editor.Current.Revision;
            var command = new GraphCommand.RemoveModel(ids[0]);
            Assert.IsTrue(TestGraphs.Bond(_editor, ids[1], ids[2]).Ok);
            var joined = _editor.Current;
            int raised = 0;
            _editor.WorkspaceChanged += _ => raised++;

            var result = _editor.Apply(command, armedRevision);
            Assert.AreEqual(ErrorCode.StaleRevision, result.Error);
            Assert.AreSame(joined, _editor.Current);
            Assert.AreEqual(3, _editor.Current.Atoms.Count);
            Assert.AreEqual(0, raised);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("missing")]
        public void RemoveModel_MissingAnchorPreservesWorkspaceAndRedo(string atomId)
        {
            TestGraphs.AddAtoms(_editor, Element.H, Element.O);
            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            var before = _editor.Current;
            var previousCommand = _editor.LastCommand;
            int raised = 0;
            _editor.WorkspaceChanged += _ => raised++;
            Assert.AreEqual(ErrorCode.NotFound, _editor.Validate(new GraphCommand.RemoveModel(atomId)));
            var result = _editor.Apply(new GraphCommand.RemoveModel(atomId), before.Revision);
            Assert.AreEqual(ErrorCode.NotFound, result.Error);
            Assert.AreSame(before, _editor.Current);
            Assert.AreSame(previousCommand, _editor.LastCommand);
            Assert.IsTrue(_editor.CanRedo);
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void RemoveModel_ValidationDoesNotDisposeOrCreateHistory()
        {
            var water = TestGraphs.BuildWater(_editor);
            _editor.ForgetHistory();
            var before = _editor.Current;
            int raised = 0;
            _editor.WorkspaceChanged += _ => raised++;
            Assert.AreEqual(ErrorCode.None, _editor.Validate(new GraphCommand.RemoveModel(water.Atoms[0].Id)));
            Assert.AreSame(before, _editor.Current);
            Assert.IsFalse(_editor.CanUndo);
            Assert.IsFalse(_editor.CanRedo);
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void Undo_RestoresContentButAdvancesRevision()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            int revBefore = _editor.Current.Revision;

            var result = _editor.Apply(new GraphCommand.Undo(), revBefore);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(revBefore + 1, _editor.Current.Revision);
            Assert.AreEqual(0, _editor.Current.Bonds.Count);
            Assert.AreEqual(2, _editor.Current.Atoms.Count);
        }

        [Test]
        public void Undo_WithEmptyHistory_Fails()
        {
            Assert.AreEqual(ErrorCode.UnsupportedOperation, _editor.Apply(new GraphCommand.Undo(), 0).Error);
        }

        [Test]
        public void Reset_ClearsAndIsUndoable()
        {
            TestGraphs.BuildWater(_editor);
            _editor.Apply(new GraphCommand.Reset(), _editor.Current.Revision);
            Assert.IsTrue(_editor.Current.IsEmpty);
            _editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision);
            Assert.AreEqual(3, _editor.Current.Atoms.Count);
        }

        [Test]
        public void Validate_DoesNotMutateOrConsumeHistory()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.H);
            var before = _editor.Current;
            Assert.AreEqual(ErrorCode.None, _editor.Validate(new GraphCommand.AddBond(ids[0], ids[1])));
            Assert.AreEqual(ErrorCode.None, _editor.Validate(new GraphCommand.Undo()));
            Assert.AreSame(before, _editor.Current);
            Assert.IsTrue(_editor.CanUndo);
        }

        [Test]
        public void AddModel_RemapsIdsAndValidates()
        {
            TestGraphs.AddAtoms(_editor, Element.O);
            var result = _editor.Apply(new GraphCommand.AddModel(TestGraphs.Water()), _editor.Current.Revision);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(4, _editor.Current.Atoms.Count);
            Assert.AreEqual(3, result.IdMap.Count);
            CollectionAssert.DoesNotContain(result.IdMap.Values, "O1");
        }

        [Test]
        public void AddModel_RejectsInvalidPreset()
        {
            var bad = new MolecularGraph(new[] { new Atom("H1", Element.H), new Atom("H2", Element.H), new Atom("H3", Element.H) },
                new[] { new Bond("b1", "H1", "H2"), new Bond("b2", "H1", "H3") });
            var before = _editor.Current;
            Assert.AreEqual(ErrorCode.InvalidGraph, _editor.Apply(new GraphCommand.AddModel(bad), 0).Error);
            Assert.AreSame(before, _editor.Current);
        }

        [Test]
        public void WorkspaceChanged_RaisedOnlyOnCommit()
        {
            int raised = 0;
            _editor.WorkspaceChanged += _ => raised++;
            _editor.Apply(new GraphCommand.AddAtom(Element.H), 0);
            _editor.Apply(new GraphCommand.AddAtom(Element.H), 0); // stale
            Assert.AreEqual(1, raised);
        }

        [Test]
        public void Formula_UsesHillOrder()
        {
            Assert.AreEqual("H2O", TestGraphs.BuildWater(_editor).Formula());
        }

        [Test]
        public void ElementValues_StableForSaves()
        {
            // Discovery saves store the enum number; CHEM01 members must keep theirs.
            Assert.AreEqual(0, (int)Element.H);
            Assert.AreEqual(1, (int)Element.C);
            Assert.AreEqual(2, (int)Element.O);
        }

        [Test]
        public void Chem06_ConnectionLimits()
        {
            Assert.AreEqual(1, ConnectionRules.MaxConnections(Element.H));
            Assert.AreEqual(4, ConnectionRules.MaxConnections(Element.C));
            Assert.AreEqual(2, ConnectionRules.MaxConnections(Element.O));
            Assert.AreEqual(4, ConnectionRules.MaxConnections(Element.Si));
            foreach (var e in new[] { Element.N, Element.P, Element.B }) Assert.AreEqual(3, ConnectionRules.MaxConnections(e), e.ToString());
            foreach (var e in new[] { Element.S, Element.Se }) Assert.AreEqual(2, ConnectionRules.MaxConnections(e), e.ToString());
            foreach (var e in new[] { Element.F, Element.Cl, Element.Br, Element.I }) Assert.AreEqual(1, ConnectionRules.MaxConnections(e), e.ToString());
            foreach (Element e in System.Enum.GetValues(typeof(Element))) Assert.DoesNotThrow(() => ConnectionRules.MaxConnections(e));
        }

        [Test]
        public void Ammonia_FourthHydrogenRejected()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.N, Element.H, Element.H, Element.H, Element.H);
            for (int i = 1; i <= 3; i++) Assert.IsTrue(TestGraphs.Bond(_editor, ids[0], ids[i]).Ok);
            Assert.IsFalse(TestGraphs.Bond(_editor, ids[0], ids[4]).Ok);
            Assert.AreEqual("H3N", _editor.Current.ComponentOf(ids[0]).Formula());
        }

        [Test]
        public void Formula_HillOrder()
        {
            var ccl = TestGraphs.AddAtoms(_editor, Element.Cl, Element.C, Element.Cl, Element.H, Element.Br);
            TestGraphs.Bond(_editor, ccl[1], ccl[0]);
            TestGraphs.Bond(_editor, ccl[1], ccl[2]);
            TestGraphs.Bond(_editor, ccl[1], ccl[3]);
            TestGraphs.Bond(_editor, ccl[1], ccl[4]);
            Assert.AreEqual("CHBrCl2", _editor.Current.ComponentOf(ccl[1]).Formula());

            var hcl = TestGraphs.AddAtoms(_editor, Element.H, Element.Cl);
            TestGraphs.Bond(_editor, hcl[0], hcl[1]);
            Assert.AreEqual("ClH", _editor.Current.ComponentOf(hcl[0]).Formula());
        }
    }
}
