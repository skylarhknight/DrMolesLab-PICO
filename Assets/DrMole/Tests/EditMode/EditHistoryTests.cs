using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F03: undo and redo of graph edits, and chemistry-specific reasons for a rejected join.
    public class EditHistoryTests
    {
        static string Add(GraphEditor editor, Element e) =>
            editor.Apply(new GraphCommand.AddAtom(e), editor.Current.Revision).CreatedIds[0];

        [Test]
        public void Redo_ReappliesUndoneEdits_UntilANewEdit()
        {
            var editor = new GraphEditor();
            var o = Add(editor, Element.O);
            var h = Add(editor, Element.H);
            Assert.IsTrue(editor.Apply(new GraphCommand.AddBond(o, h), editor.Current.Revision).Ok);
            Assert.IsFalse(editor.CanRedo);
            Assert.AreEqual(ErrorCode.UnsupportedOperation, editor.Apply(new GraphCommand.Redo(), editor.Current.Revision).Error);

            Assert.IsTrue(editor.Apply(new GraphCommand.Undo(), editor.Current.Revision).Ok);
            Assert.IsTrue(editor.Apply(new GraphCommand.Undo(), editor.Current.Revision).Ok);
            Assert.AreEqual(1, editor.Current.Atoms.Count);
            Assert.IsTrue(editor.CanRedo);

            int revision = editor.Current.Revision;
            Assert.IsTrue(editor.Apply(new GraphCommand.Redo(), revision).Ok);
            Assert.Greater(editor.Current.Revision, revision, "redo moves the revision forward");
            Assert.AreEqual(2, editor.Current.Atoms.Count);
            Assert.IsTrue(editor.Apply(new GraphCommand.Redo(), editor.Current.Revision).Ok);
            Assert.IsNotNull(editor.Current.FindBondBetween(o, h), "same ids come back");
            Assert.IsFalse(editor.CanRedo);

            // Undo then a different edit: the undone step can no longer be redone.
            Assert.IsTrue(editor.Apply(new GraphCommand.Undo(), editor.Current.Revision).Ok);
            Assert.IsTrue(editor.CanRedo);
            Add(editor, Element.C);
            Assert.IsFalse(editor.CanRedo);
            Assert.IsTrue(editor.CanUndo);

            Assert.IsTrue(editor.Apply(new GraphCommand.Undo(), editor.Current.Revision).Ok);
            editor.ForgetHistory();
            Assert.IsFalse(editor.CanRedo);
            Assert.IsFalse(editor.CanUndo);
        }

        [Test]
        public void RejectedJoin_NamesTheFullAtom()
        {
            var editor = new GraphEditor();
            var h1 = Add(editor, Element.H);
            var h2 = Add(editor, Element.H);
            Assert.IsTrue(editor.Apply(new GraphCommand.AddBond(h1, h2), editor.Current.Revision).Ok);
            var c = Add(editor, Element.C);
            Assert.AreNotEqual(ErrorCode.None, ChemistryRules.JoinKind(editor.Current, h1, c, out _, out var detail));
            StringAssert.Contains("H has no free connection site", detail);
            var h3 = Add(editor, Element.H);
            var h4 = Add(editor, Element.H);
            Assert.IsTrue(editor.Apply(new GraphCommand.AddBond(h3, h4), editor.Current.Revision).Ok);
            ChemistryRules.JoinKind(editor.Current, h1, h3, out _, out detail);
            StringAssert.Contains("H and H have no free connection sites", detail);
        }
    }
}
