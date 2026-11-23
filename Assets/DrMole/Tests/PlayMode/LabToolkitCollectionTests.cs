#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DrMole.Domain;
using DrMole.Application;
using DrMole.App;
using DrMole.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace DrMole.Tests
{
    public partial class LabToolkitTests
    {
        [UnityTest]
        public IEnumerator Comparison_PreservesOriginalAndUpdatesAfterEditAndUndo()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ComparisonStand);
            var stand = _kit.Get(ToolId.ComparisonStand).GetComponent<ComparisonStand>();
            var original = new MolecularGraph(
                new[] { new Atom("C", Element.C), new Atom("H", Element.H), new Atom("F", Element.F),
                    new Atom("Cl", Element.Cl), new Atom("Br", Element.Br) },
                new[] { new Bond("1", "C", "H"), new Bond("2", "C", "F"),
                    new Bond("3", "C", "Cl"), new Bond("4", "C", "Br") },
                new[] { new StereoSpec(StereoKind.Tetrahedral, new[] { "C", "Br", "Cl", "F" }, 1) });
            var added = ctx.Editor.Apply(new GraphCommand.AddModel(original), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok, added.Detail);
            var originalIds = added.IdMap.Values.ToArray();
            yield return Frames(3);
            Button("Stand Mirror").Press();
            yield return Frames(3);
            Assert.AreEqual(StructureRelation.MirrorImages, stand.Relation);
            int revision = ctx.Editor.Current.Revision;
            Button("Stand Load").Press();
            yield return Frames(3);
            Assert.IsTrue(originalIds.All(id => ctx.Editor.Current.FindAtom(id) != null), "The player's source survives another comparison");
            Assert.AreEqual(revision + 1, ctx.Editor.Current.Revision, "One graph edit loads both slots");
            Assert.AreEqual(StructureRelation.StructuralIsomers, stand.Relation);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.Undo(), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            Assert.AreEqual(2, ctx.Editor.Current.Components().Count, "One Undo returns the original and its mirror");
            Assert.AreEqual(StructureRelation.MirrorImages, stand.Relation, "Relation follows Undo");
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.Redo(), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var ethanol = ctx.Editor.Current.Components().Single(model => ctx.Content.Catalog.Recognize(model).Compound?.Id == "ethanol");
            var hydrogen = ethanol.Atoms.First(atom => atom.Element == Element.H);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.RemoveAtom(hydrogen.Id), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            Assert.AreEqual(StructureRelation.Different, stand.Relation, "Relation follows the edited structures");
            StringAssert.Contains("Different formulas", stand.Status);
            Assert.IsTrue(stand.GetComponentsInChildren<TMPro.TextMeshPro>().Any(text => text.text.Contains("Load A")),
                "Catalog choices identify their pending Load action");
        }

        [UnityTest]
        public IEnumerator Comparison_UsesNearbyPlayerModelsWithoutReplacingThem()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ComparisonStand);
            var stand = _kit.Get(ToolId.ComparisonStand).GetComponent<ComparisonStand>();
            foreach (var id in new[] { "water", "methane" })
                Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find(id).Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var models = ctx.Workspace.Models.ToArray();
            for (int i = 0; i < models.Length; i++)
            {
                var position = stand.transform.TransformPoint(new Vector3(i == 0 ? -0.11f : 0.11f, 0.1f, -0.13f));
                models[i].transform.position += position - models[i].Centroid();
            }
            int revision = ctx.Editor.Current.Revision;
            Button("Stand Use Models").Press();
            Assert.AreEqual(revision, ctx.Editor.Current.Revision, "Selecting builds does not edit them");
            Assert.AreEqual(StructureRelation.Different, stand.Relation);
            var originalIds = ctx.Editor.Current.Atoms.Select(a => a.Id).ToArray();
            stand.Load();
            yield return Frames(3);
            Assert.IsTrue(originalIds.All(id => ctx.Editor.Current.FindAtom(id) != null));
        }

        [UnityTest]
        public IEnumerator Reaction_RequiresReleasedOnPadInputsAndKeepsProductsVisible()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.ReactionStation);
            var station = _kit.Get(ToolId.ReactionStation).GetComponent<ReactionStation>();
            station.LoadReactants();
            yield return Frames(4);
            var oxygen = ctx.Workspace.Models.Single(view => view.Atoms.Count == 2 && view.Atoms.All(a => a.Element == Element.O));
            var originalCenter = oxygen.Centroid();
            oxygen.transform.position += station.transform.TransformPoint(new Vector3(0, 0.07f, -0.19f)) - oxygen.Centroid();
            int revision = ctx.Editor.Current.Revision;
            station.React();
            Assert.AreEqual(revision, ctx.Editor.Current.Revision, "An input beyond the front edge cannot be consumed");
            oxygen.transform.position += originalCenter - oxygen.Centroid();
            var handObject = new GameObject("Reaction test hand");
            handObject.transform.SetParent(ctx.LabRoot);
            var hand = handObject.AddComponent<FeedbackTestInteractor>();
            hand.interactionManager = oxygen.Grab.interactionManager;
            hand.transform.position = oxygen.Centroid();
            hand.Target = oxygen.Grab;
            hand.Selecting = true;
            hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)oxygen.Grab);
            Assert.IsTrue(oxygen.IsHeld);
            station.React();
            Assert.AreEqual(revision, ctx.Editor.Current.Revision, "Held inputs cannot be consumed");
            hand.Selecting = false;
            hand.interactionManager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)oxygen.Grab);
            hand.Target = null;
            station.React();
            yield return Frames(3);
            Assert.IsTrue(station.HasResult);
            Assert.AreEqual(2, ctx.Editor.Current.Components().Count);
            yield return new WaitForSeconds(0.4f);
            StringAssert.Contains("Products ready", station.LedgerText);
            StringAssert.DoesNotContain("0 of", station.LedgerText);
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.Undo(), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            Assert.IsFalse(station.HasResult);
            Assert.AreEqual(3, ctx.Editor.Current.Components().Count);
            Object.Destroy(handObject);
        }

        [UnityTest]
        public IEnumerator Discovery_PreviewsAndProtectsMovedModelsBeforeOpening()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.DiscoveryCabinet);
            var cabinet = _kit.Get(ToolId.DiscoveryCabinet).GetComponent<DiscoveryCabinet>();
            var added = ctx.Editor.Apply(new GraphCommand.AddAtom(Element.O), ctx.Editor.Current.Revision);
            Assert.IsTrue(added.Ok);
            yield return Frames(3);
            var model = ctx.Workspace.Models.Single();
            var saved = model.Centroid();
            cabinet.RequestSave();
            yield return Frames(3);
            var entry = ctx.Discoveries.Entries.Last();
            model.transform.position += Vector3.right * 0.15f;
            var moved = model.Centroid();
            int revision = ctx.Editor.Current.Revision;
            Button("View discovery " + entry.Id).Press();
            Assert.IsNotEmpty(cabinet.PreviewText);
            Assert.AreEqual(revision, ctx.Editor.Current.Revision, "Preview preserves the current workspace");
            Button("Discovery Open").Press();
            StringAssert.Contains("unsaved work", cabinet.PromptText);
            Assert.IsTrue(cabinet.ChoosePrompt("Cancel"));
            Assert.Less(Vector3.Distance(moved, model.Centroid()), 0.001f);
            cabinet.Preview(entry.Id);
            yield return new WaitForSecondsRealtime(0.6f);
            Button("Discovery Open").Press();
            Assert.IsTrue(cabinet.ChoosePrompt("Open anyway"));
            yield return Frames(3);
            Assert.Less(Vector3.Distance(saved, ctx.Workspace.Models.Single().Centroid()), 0.003f);
        }

        [UnityTest]
        public IEnumerator Discovery_RecordsNamedModelsAndSourcesAndDisplaysConventionalEquations()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.DiscoveryCabinet);
            var cabinet = _kit.Get(ToolId.DiscoveryCabinet).GetComponent<DiscoveryCabinet>();
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var record = cabinet.Capture();
            StringAssert.Contains("Water", record.Title);
            Assert.IsNotEmpty(record.SourceRefs, "Known models keep sources even without a sample");
            StringAssert.Contains("Water", record.Observation);
            var equation = ReactionLedger.Equation(ctx.Content.FindReaction("neutralization"), ctx.Content.Catalog);
            StringAssert.Contains("NaOH + HCl", equation);
            StringAssert.Contains("NaCl + H<sub>2</sub>O", equation);
            var ammonia = ReactionLedger.Equation(ctx.Content.FindReaction("ammonia-synthesis"), ctx.Content.Catalog);
            StringAssert.Contains("NH<sub>3</sub>", ammonia);
        }

        [UnityTest]
        public IEnumerator Discovery_LongPreviewPagesAtTheRequestedTextSize()
        {
            yield return Boot(SimulatedSurface.Denied);
            var ctx = _lab.Context;
            ctx.Guide.Skip();
            _kit.Ensure(ToolId.DiscoveryCabinet);
            var cabinet = _kit.Get(ToolId.DiscoveryCabinet).GetComponent<DiscoveryCabinet>();
            Assert.IsTrue(ctx.Editor.Apply(new GraphCommand.AddModel(ctx.Content.Catalog.Find("water").Graph), ctx.Editor.Current.Revision).Ok);
            yield return Frames(3);
            var record = cabinet.Capture();
            record.Observation = string.Join(" ", Enumerable.Repeat("Water remains editable in the saved model.", 36));
            Assert.IsTrue(ctx.Discoveries.Save(record).Ok);
            float previousScale = Shapes.TextScale;
            try
            {
                Shapes.TextScale = LabSettings.TextScales[2];
                cabinet.Preview(record.Id);
                yield return Frames(3);
                var body = cabinet.transform.Find("Discovery Preview/Preview details").GetComponent<TMPro.TextMeshPro>();
                Assert.AreEqual(0.072f * LabSettings.TextScales[2], body.fontSize, 0.00001f,
                    "Long observations retain the selected text size");
                Assert.Greater(cabinet.PreviewPageCount, 1);
                Assert.AreEqual(record.Observation, body.text, "The complete observation remains available");
                int count = cabinet.PreviewPageCount;
                int lastCharacter = -1;
                for (int page = 1; page <= count; page++)
                {
                    Assert.AreEqual("Observation", cabinet.PreviewSection);
                    Assert.AreEqual(page, cabinet.PreviewPage);
                    body.ForceMeshUpdate();
                    var info = body.textInfo.pageInfo[page - 1];
                    Assert.Greater(info.lastCharacterIndex, lastCharacter, "Every page advances through the observation");
                    lastCharacter = info.lastCharacterIndex;
                    yield return new WaitForSecondsRealtime(0.36f);
                    Button("Discovery Details").Press();
                    yield return Frames(2);
                }
                Assert.AreEqual("Saved conditions", cabinet.PreviewSection);
                Assert.AreEqual(1, cabinet.PreviewPage);
                Assert.AreEqual(0.072f * LabSettings.TextScales[2], body.fontSize, 0.00001f);
                Shapes.TextScale = 1f;
                yield return Frames(2);
                Assert.AreEqual(0.072f, body.fontSize, 0.00001f, "An open preview follows a changed text setting");
            }
            finally
            {
                Shapes.TextScale = previousScale;
            }
        }
    }
}
#endif
