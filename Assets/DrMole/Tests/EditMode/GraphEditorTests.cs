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
