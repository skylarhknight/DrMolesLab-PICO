using DrMole.Application;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F09: hints follow the interaction vocabulary and finish from committed edits (Move from a deliberate release).
    public class SandboxHintsTests
    {
        static string Add(GraphEditor editor, Element e) =>
            editor.Apply(new GraphCommand.AddAtom(e), editor.Current.Revision).CreatedIds[0];

        [Test]
        public void Hints_AdvanceFromCommittedEdits_InOrder()
        {
            var editor = new GraphEditor();
            var hints = new SandboxHints(editor);
            int changes = 0;
            hints.Changed += () => changes++;
            Assert.AreEqual(HintSkill.Take, hints.Next);

            var o = Add(editor, Element.O);
            Assert.AreEqual(HintSkill.Join, hints.Next);
            var h = Add(editor, Element.H);
            Assert.IsTrue(editor.Apply(new GraphCommand.AddBond(o, h), editor.Current.Revision).Ok);
            Assert.AreEqual(HintSkill.Move, hints.Next);
            hints.NotifyMoved();
            Assert.AreEqual(HintSkill.Detach, hints.Next);
            var bond = editor.Current.FindBondBetween(o, h).Id;
            Assert.IsTrue(editor.Apply(new GraphCommand.RemoveBond(bond), editor.Current.Revision).Ok);
            Assert.AreEqual(HintSkill.Undo, hints.Next);
            Assert.IsTrue(editor.Apply(new GraphCommand.Undo(), editor.Current.Revision).Ok);
            Assert.IsNull(hints.Next);
            Assert.IsTrue(hints.AllDone);
            Assert.AreEqual(5, changes, "one change per skill learned, none for repeats");

            var again = new SandboxHints(editor, hints.DoneMask);
            Assert.IsTrue(again.AllDone, "remembered between launches");
            again.Reset();
            Assert.AreEqual(HintSkill.Take, again.Next);
            again.Enabled = false;
            Assert.IsNull(again.Next, "hidden hints never show");
            hints.Dispose();
            again.Dispose();
        }

        [Test]
        public void Hints_LaterSkillsCanBeDoneFirst()
        {
            var editor = new GraphEditor();
            var hints = new SandboxHints(editor);
            hints.NotifyMoved();
            Assert.AreEqual(HintSkill.Take, hints.Next);
            Add(editor, Element.C);
            Assert.AreEqual(HintSkill.Join, hints.Next);
            Assert.IsTrue(hints.IsDone(HintSkill.Move));
        }
    }
}
