using System.Collections.Generic;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F11 authored transformations: atomic replace, reactant matching, conservation and lesson completion.
    public class ReactionServiceTests
    {
        LabContent _content;
        GraphEditor _editor;
        SampleService _samples;
        ReactionService _reactions;

        [SetUp]
        public void SetUp()
        {
            _content = ContentLoader.LoadBundled();
            _editor = new GraphEditor();
            _samples = new SampleService(_content.Catalog, _content.Profiles, new ContentPolicy(allowDraft: false));
            _reactions = new ReactionService(_editor, _content);
        }

        void Add(string compoundId, int count = 1)
        {
            for (int i = 0; i < count; i++)
                Assert.IsTrue(_editor.Apply(new GraphCommand.AddModel(_content.Catalog.Find(compoundId).Graph), _editor.Current.Revision).Ok);
        }

        List<ModelSnapshot> All() => new List<ModelSnapshot>(_editor.Current.Components());

        List<string> Recognized()
        {
            var ids = new List<string>();
            foreach (var model in _editor.Current.Components())
            {
                var r = _content.Catalog.Recognize(model);
                ids.Add(r.Status == RecognitionStatus.Recognized ? r.Compound.Id : "?");
            }
            ids.Sort();
            return ids;
        }

        [Test]
        public void BundledReactions_LoadVerifiedAndBalanced()
        {
            var ids = new List<string>();
            foreach (var r in _content.Reactions) ids.Add(r.Id);
            CollectionAssert.AreEquivalent(new[] { "hydrogen-oxygen", "ammonia-synthesis", "methane-combustion", "neutralization" }, ids);
            foreach (var r in _content.Reactions)
            {
                Assert.AreEqual(ReviewState.Verified, r.ReviewState, r.Id);
                CollectionAssert.IsNotEmpty(r.SourceRefs, r.Id);
                Assert.IsTrue(ReactionLedger.Balanced(r, _content.Catalog, out var detail), r.Id + ": " + detail);
            }
            Assert.AreEqual(ReviewState.Verified, _content.Catalog.Find("hydrogen").ReviewState);
            foreach (var draft in _content.DraftEntries()) Assert.IsFalse(draft.StartsWith("reaction:"), draft);
        }

        [Test]
        public void HandBuiltHydrogen_IsRecognized()
        {
            var ids = TestGraphs.AddAtoms(_editor, Element.H, Element.H);
            TestGraphs.Bond(_editor, ids[0], ids[1]);
            Assert.AreEqual("hydrogen", _content.Catalog.Recognize(_editor.Current.ComponentOf(ids[0])).Compound?.Id);
        }

        [Test]
        public void Ledger_CountsAtomsAndCharge()
        {
            var r = _content.FindReaction("methane-combustion");
            var left = ReactionLedger.Tally(r.Reactants, _content.Catalog);
            var right = ReactionLedger.Tally(r.Products, _content.Catalog);
            Assert.AreEqual(1, left.Count(Element.C));
            Assert.AreEqual(4, left.Count(Element.H));
            Assert.AreEqual(4, right.Count(Element.O));
            Assert.AreEqual(0, left.Charge);
            Assert.AreEqual("CH<sub>4</sub> + 2 O<sub>2</sub> " + ReactionLedger.Arrow + " CO<sub>2</sub> + 2 H<sub>2</sub>O",
                ReactionLedger.Equation(r, _content.Catalog));
        }

        [Test]
        public void Run_ReplacesReactantsWithProducts_InOneUndoableRevision()
        {
            Add("hydrogen", 2);
            Add("oxygen");
            Add("methane"); // not a reactant: left alone
            int revision = _editor.Current.Revision;
            string fired = null;
            _reactions.ReactionRun += id => fired = id;

            var outcome = _reactions.Run(_content.FindReaction("hydrogen-oxygen"), All());

            Assert.IsTrue(outcome.Ok, outcome.Detail);
            Assert.AreEqual("hydrogen-oxygen", fired);
            Assert.AreEqual(revision + 1, _editor.Current.Revision, "One graph revision");
            CollectionAssert.AreEqual(new[] { "methane", "water", "water" }, Recognized());
            Assert.AreEqual(2, outcome.IdMaps.Count);

            Assert.IsTrue(_editor.Apply(new GraphCommand.Undo(), _editor.Current.Revision).Ok);
            CollectionAssert.AreEqual(new[] { "hydrogen", "hydrogen", "methane", "oxygen" }, Recognized());
        }

        [Test]
        public void Run_WithMissingReactants_ChangesNothingAndSaysWhat()
        {
            Add("hydrogen");
            int revision = _editor.Current.Revision;
            bool fired = false;
            _reactions.ReactionRun += _ => fired = true;

            var outcome = _reactions.Run(_content.FindReaction("hydrogen-oxygen"), All());

            Assert.IsFalse(outcome.Ok);
            StringAssert.Contains("1 more hydrogen", outcome.Detail);
            StringAssert.Contains("1 more oxygen", outcome.Detail);
            Assert.AreEqual(revision, _editor.Current.Revision);
            Assert.IsFalse(fired);
        }

        [Test]
        public void Match_PicksExactCounts()
        {
            Add("hydrogen", 4);
            Add("nitrogen");
            Assert.IsTrue(_reactions.Match(_content.FindReaction("ammonia-synthesis"), All(), out var chosen, out var missing));
            Assert.AreEqual(4, chosen.Count, "1 N2 + 3 of the 4 H2");
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void Run_LeavesSamplesAlone()
        {
            Add("water");
            var sample = _samples.Create(_editor.Current.Components()[0], "room");
            Assert.IsTrue(sample.Ok, sample.Detail);
            Add("methane");
            Add("oxygen", 2);
            Assert.IsTrue(_reactions.Run(_content.FindReaction("methane-combustion"), All()).Ok);
            Assert.IsNotNull(_samples.Find(sample.Sample.Id), "Samples are independent of models");
        }

        [Test]
        public void Neutralization_KeepsIonicProduct()
        {
            Add("sodium-hydroxide");
            Add("hydrogen-chloride");
            Assert.IsTrue(_reactions.Run(_content.FindReaction("neutralization"), All()).Ok);
            CollectionAssert.AreEqual(new[] { "sodium-chloride", "water" }, Recognized());
        }
    }

    public class ReplaceCommandTests
    {
        [Test]
        public void UnknownAtom_FailsAndLeavesWorkspace()
        {
            var editor = new GraphEditor();
            TestGraphs.AddAtoms(editor, Element.O);
            var before = editor.Current;
            var result = editor.Apply(new GraphCommand.Replace(new[] { "nope" }, new MolecularGraph[0]), before.Revision);
            Assert.AreEqual(ErrorCode.NotFound, result.Error);
            Assert.AreSame(before, editor.Current);
        }

        [Test]
        public void InvalidProduct_FailsAndLeavesWorkspace()
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.O);
            var before = editor.Current;
            // H bonded to two atoms exceeds its one connection.
            var bad = new MolecularGraph(
                new[] { new Atom("a", Element.H), new Atom("b", Element.H), new Atom("c", Element.H) },
                new[] { new Bond("1", "a", "b"), new Bond("2", "a", "c") });
            var result = editor.Apply(new GraphCommand.Replace(ids, new[] { bad }), before.Revision);
            Assert.IsFalse(result.Ok);
            Assert.AreSame(before, editor.Current);
        }
    }

    public class ReactionContentTests
    {
        const string Compounds =
            "{\"id\":\"h2\",\"displayName\":\"H2\",\"atoms\":[{\"id\":\"H1\",\"element\":\"H\"},{\"id\":\"H2\",\"element\":\"H\"}]," +
            "\"bonds\":[{\"id\":\"b\",\"a\":\"H1\",\"b\":\"H2\"}],\"conformerUnit\":\"angstrom\",\"sourceRefs\":[\"S1\"],\"reviewState\":\"Draft\"}," +
            "{\"id\":\"h\",\"displayName\":\"H\",\"atoms\":[{\"id\":\"H1\",\"element\":\"H\"}],\"bonds\":[],\"conformerUnit\":\"angstrom\"," +
            "\"sourceRefs\":[\"S1\"],\"reviewState\":\"Draft\"}";

        static string Json(string reactions, string experiments = "") =>
            "{\"schemaVersion\":1,\"elements\":[],\"profiles\":[],\"captions\":[],\"compounds\":[" + Compounds +
            "],\"reactions\":[" + reactions + "],\"experiments\":[" + experiments + "]}";

        static string Reaction(string reactants = "{\"compound\":\"h2\",\"count\":1}",
            string products = "{\"compound\":\"h\",\"count\":2}") =>
            "{\"id\":\"r\",\"title\":\"R\",\"reactants\":[" + reactants + "],\"products\":[" + products + "]," +
            "\"explanation\":\"X\",\"sourceRefs\":[\"S1\"],\"reviewState\":\"Draft\"}";

        static string ReactLesson(string reaction) =>
            "{\"id\":\"e\",\"title\":\"E\",\"question\":\"Q\",\"explanation\":\"X\",\"sourceRefs\":[\"S1\"],\"reviewState\":\"Draft\"," +
            "\"objectives\":[{\"id\":\"o\",\"kind\":\"React\",\"reaction\":\"" + reaction + "\",\"text\":\"T\",\"hints\":[\"a\",\"b\",\"c\"]}]}";

        [Test]
        public void BalancedReaction_Loads_AndDraftIsReported()
        {
            var content = ContentLoader.Parse(Json(Reaction()));
            Assert.AreEqual(1, content.Reactions.Count);
            CollectionAssert.Contains(content.DraftEntries(), "reaction:r");
        }

        [Test]
        public void UnbalancedAtoms_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Reaction(products: "{\"compound\":\"h\",\"count\":1}"))));

        [Test]
        public void UnknownCompound_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Reaction(products: "{\"compound\":\"missing\",\"count\":2}"))));

        [Test]
        public void ZeroCount_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Reaction(reactants: "{\"compound\":\"h2\",\"count\":0}"))));

        [Test]
        public void ReactObjective_NeedsKnownReaction()
        {
            Assert.AreEqual("r", ContentLoader.Parse(Json(Reaction(), ReactLesson("r"))).Experiments[0].Objectives[0].Reaction);
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Reaction(), ReactLesson("other"))));
        }
    }

    public class ReactObjectiveTests
    {
        [Test]
        public void React_AdvancesOnlyOnARunWhileCurrent()
        {
            var content = ContentLoader.LoadBundled();
            var editor = new GraphEditor();
            var samples = new SampleService(content.Catalog, content.Profiles, new ContentPolicy(allowDraft: false));
            var reactions = new ReactionService(editor, content);
            var runner = new ExperimentRunner(editor, samples, content, null, reactions);
            void Add(string id) => editor.Apply(new GraphCommand.AddModel(content.Catalog.Find(id).Graph), editor.Current.Revision);

            // An earlier run does not count.
            Add("hydrogen"); Add("hydrogen"); Add("oxygen");
            Assert.IsTrue(reactions.Run(content.FindReaction("hydrogen-oxygen"), editor.Current.Components()).Ok);
            Assert.IsTrue(runner.Start("make-water"));
            Assert.AreEqual(0, runner.ObjectiveIndex, "No hydrogen left after the earlier run");

            Add("hydrogen");
            Assert.AreEqual(1, runner.ObjectiveIndex, "Built hydrogen");
            Assert.AreEqual(ObjectiveKind.React, runner.Objective.Kind);
            Add("hydrogen"); Add("oxygen");
            Assert.AreEqual(1, runner.ObjectiveIndex, "Having the reactants is not running the reaction");

            Assert.IsTrue(reactions.Run(content.FindReaction("hydrogen-oxygen"), editor.Current.Components()).Ok);
            Assert.IsTrue(runner.IsComplete);
            runner.Dispose();
        }
    }
}
