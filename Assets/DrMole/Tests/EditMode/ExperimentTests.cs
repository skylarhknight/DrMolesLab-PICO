using System.Collections.Generic;
using System.IO;
using DrMole.Application;
using DrMole.Content;
using DrMole.Domain;
using DrMole.Platform.Common;
using NUnit.Framework;

namespace DrMole.Tests
{
    // F10 experiment library: bundled lessons, committed-event completion, hints and progress.
    public class ExperimentRunnerTests
    {
        LabContent _content;
        GraphEditor _editor;
        SampleService _samples;
        MemoryStore _store;
        DiscoveryService _discoveries;
        ExperimentRunner _runner;

        [SetUp]
        public void SetUp()
        {
            _content = ContentLoader.LoadBundled();
            _editor = new GraphEditor();
            var policy = new ContentPolicy(allowDraft: false);
            _samples = new SampleService(_content.Catalog, _content.Profiles, policy);
            _store = new MemoryStore();
            _discoveries = new DiscoveryService(_store, _content.Catalog, _content.Profiles, policy);
            _discoveries.Open();
            _runner = new ExperimentRunner(_editor, _samples, _content, _discoveries);
        }

        [TearDown]
        public void TearDown() => _runner.Dispose();

        string[] AddModel(string compoundId) =>
            new List<string>(_editor.Apply(new GraphCommand.AddModel(_content.Catalog.Find(compoundId).Graph), _editor.Current.Revision)
                .CreatedIds).ToArray();

        // The model must be added before reading the workspace that contains it.
        ModelSnapshot Model(string compoundId)
        {
            var anchor = AddModel(compoundId)[0];
            return _editor.Current.ComponentOf(anchor);
        }

        // Two atoms joined through the editor, then the bond stepped to `order`, like a cradle pinch.
        void BuildDiatomic(Element element, int order)
        {
            var ids = TestGraphs.AddAtoms(_editor, element, element);
            var bond = TestGraphs.Bond(_editor, ids[0], ids[1]).Workspace.FindBondBetween(ids[0], ids[1]).Id;
            for (int o = 2; o <= order; o++)
                Assert.IsTrue(_editor.Apply(new GraphCommand.SetBondOrder(bond, o), _editor.Current.Revision).Ok);
        }

        [Test]
        public void BundledLessons_LoadVerifiedWithThreeHintsEach()
        {
            Assert.AreEqual(10, _content.Experiments.Count);
            foreach (var e in _content.Experiments)
            {
                Assert.AreEqual(ReviewState.Verified, e.ReviewState, e.Id);
                CollectionAssert.IsNotEmpty(e.SourceRefs, e.Id);
                Assert.IsFalse(string.IsNullOrEmpty(e.Explanation), e.Id);
                foreach (var o in e.Objectives)
                    Assert.AreEqual(ExperimentObjective.HintLevels, o.Hints.Count, e.Id + "/" + o.Id);
            }
            Assert.IsTrue(_content.FindExperiment("challenge-acetone").Challenge);
            CollectionAssert.AreEqual(new[] { "carbon-multiple-bonds" }, _content.FindExperiment("challenge-acetone").Prerequisites);
        }

        [Test]
        public void Build_AdvancesOnlyOnTheRecognizedCompound()
        {
            Assert.IsTrue(_runner.Start("bond-order-gases"));
            var ids = TestGraphs.AddAtoms(_editor, Element.O, Element.O);
            var bond = TestGraphs.Bond(_editor, ids[0], ids[1]).Workspace.FindBondBetween(ids[0], ids[1]).Id;
            Assert.AreEqual(0, _runner.ObjectiveIndex, "A single O-O bond is not oxygen");

            // A stale edit is rejected and changes nothing.
            var stale = _editor.Current.Revision - 1;
            Assert.IsFalse(_editor.Apply(new GraphCommand.SetBondOrder(bond, 2), stale).Ok);
            Assert.AreEqual(0, _runner.ObjectiveIndex);

            Assert.IsTrue(_editor.Apply(new GraphCommand.SetBondOrder(bond, 2), _editor.Current.Revision).Ok);
            Assert.AreEqual(1, _runner.ObjectiveIndex);
            Assert.IsFalse(_runner.IsComplete);

            BuildDiatomic(Element.N, 3);
            Assert.IsTrue(_runner.IsComplete);
            Assert.IsNull(_runner.ProgressProblem);
        }

        [Test]
        public void WorkAlreadyOnTheBench_CountsOnStart()
        {
            AddModel("oxygen");
            AddModel("nitrogen");
            var completed = new List<string>();
            _runner.ExperimentCompleted += completed.Add;
            _runner.Start("bond-order-gases");
            Assert.IsTrue(_runner.IsComplete);
            CollectionAssert.AreEqual(new[] { "bond-order-gases" }, completed);
        }

        [Test]
        public void Completion_IsSavedToProgress_AndReplayStartsOver()
        {
            _runner.Start("hydrogen-halides");
            AddModel("hydrogen-fluoride");
            AddModel("hydrogen-chloride");
            Assert.IsTrue(_runner.IsComplete);
            Assert.IsTrue(_runner.IsCompleted("hydrogen-halides"));
            CollectionAssert.Contains(_store.Written.CompletedExperiments, "hydrogen-halides");

            // Reopening the store keeps the progress.
            _store.NextRead = new StoreRead(StoreStatus.Ok, _store.Written);
            _discoveries.Open();
            Assert.IsTrue(_discoveries.IsExperimentCompleted("hydrogen-halides"));

            _editor.Apply(new GraphCommand.Reset(), _editor.Current.Revision);
            _runner.Start("hydrogen-halides");
            Assert.IsTrue(_runner.IsRunning, "Replay starts from the first objective");
            Assert.AreEqual(0, _runner.ObjectiveIndex);
            int writes = _store.Writes;
            AddModel("hydrogen-fluoride");
            AddModel("hydrogen-chloride");
            Assert.IsTrue(_runner.IsComplete);
            Assert.AreEqual(writes, _store.Writes, "Already recorded: no second write");
        }

        [Test]
        public void ProgressWriteFailure_IsReported()
        {
            _store.FailWrites = true;
            _runner.Start("challenge-acetone");
            AddModel("acetone");
            Assert.IsTrue(_runner.IsComplete);
            StringAssert.Contains("disk full", _runner.ProgressProblem);
            Assert.IsFalse(_runner.IsCompleted("challenge-acetone"));
        }

        [Test]
        public void Hints_GetMoreDetailed_CapAtThree_AndResetOnTheNextObjective()
        {
            _runner.Start("hydride-family");
            Assert.IsNull(_runner.Hint);
            for (int i = 0; i < 5; i++) _runner.RequestHint();
            Assert.AreEqual(ExperimentObjective.HintLevels, _runner.HintLevel);
            Assert.AreEqual(_runner.Objective.Hints[2], _runner.Hint);
            AddModel("methane");
            Assert.AreEqual(1, _runner.ObjectiveIndex);
            Assert.AreEqual(0, _runner.HintLevel);
        }

        [Test]
        public void Quit_LeavesTheLabAsItIs()
        {
            _runner.Start("hydride-family");
            AddModel("methane");
            var revision = _editor.Current.Revision;
            _runner.Quit();
            Assert.IsNull(_runner.Current);
            Assert.IsFalse(_runner.IsRunning);
            Assert.AreEqual(revision, _editor.Current.Revision);
            AddModel("ammonia");
            Assert.IsNull(_runner.Current, "No experiment runs after quitting");
            Assert.IsFalse(_runner.Start("no-such-experiment"));
        }

        [Test]
        public void Compare_ThenSave_NeedsANewSave()
        {
            // A discovery saved before the objective is current does not count.
            var early = new DiscoveryRecord { Workspace = new ModelRecord(), Title = "t", Observation = "o", CreatedUtc = "2026-10-27T00:00:00Z" };
            Assert.IsTrue(_discoveries.Save(early).Ok);

            _runner.Start("same-atoms-different-shape");
            Assert.IsTrue(_samples.Create(Model("ethanol"), "room").Ok);
            Assert.AreEqual(0, _runner.ObjectiveIndex, "Needs both structures");
            Assert.IsTrue(_samples.Create(Model("dimethyl-ether"), "room").Ok);
            Assert.AreEqual(1, _runner.ObjectiveIndex);
            Assert.AreEqual(ObjectiveKind.Save, _runner.Objective.Kind);

            var record = new DiscoveryRecord { Workspace = new ModelRecord(), Title = "t2", Observation = "o", CreatedUtc = "2026-10-27T00:00:00Z" };
            Assert.IsTrue(_discoveries.Save(record).Ok);
            Assert.IsTrue(_runner.IsComplete);
        }

        [Test]
        public void SamplePhase_ThenLens_ThenSave()
        {
            _runner.Start("water-up-close");
            _runner.NotifyLensInspected();
            Assert.AreEqual(0, _runner.ObjectiveIndex, "Looking early does not skip ahead");

            var sample = _samples.Create(Model("water"), "room").Sample;
            Assert.AreEqual(1, _runner.ObjectiveIndex);
            _samples.SetTemperature(sample.Id, 330);
            Assert.AreEqual(1, _runner.ObjectiveIndex, "Still liquid");
            _samples.SetTemperature(sample.Id, 380);
            Assert.AreEqual(2, _runner.ObjectiveIndex);
            Assert.AreEqual(ObjectiveKind.Lens, _runner.Objective.Kind);

            _runner.NotifyLensInspected();
            Assert.AreEqual(ObjectiveKind.Save, _runner.Objective.Kind);
            var record = new DiscoveryRecord { Workspace = new ModelRecord(), Title = "w", Observation = "o", CreatedUtc = "2026-10-27T00:00:00Z" };
            Assert.IsTrue(_discoveries.Save(record).Ok);
            Assert.IsTrue(_runner.IsComplete);
        }
    }

    public class ExperimentContentTests
    {
        const string Compound =
            "{\"id\":\"x\",\"displayName\":\"X\",\"atoms\":[{\"id\":\"H1\",\"element\":\"H\"}],\"bonds\":[],\"conformerUnit\":\"angstrom\"," +
            "\"sourceRefs\":[\"S1\"],\"reviewState\":\"Verified\",\"verifiedBy\":\"t\",\"verifiedUtc\":\"2026-10-27\"}";

        static string Json(string experiment) =>
            "{\"schemaVersion\":1,\"elements\":[],\"profiles\":[],\"captions\":[],\"compounds\":[" + Compound + "],\"experiments\":[" + experiment + "]}";

        static string Experiment(string compound = "x", string hints = "\"a\",\"b\",\"c\"", string prerequisites = "") =>
            "{\"id\":\"e\",\"title\":\"E\",\"question\":\"Q\",\"prerequisites\":[" + prerequisites + "],\"explanation\":\"X\"," +
            "\"sourceRefs\":[\"S1\"],\"reviewState\":\"Draft\",\"objectives\":[{\"id\":\"o\",\"kind\":\"Build\",\"compounds\":[\"" + compound +
            "\"],\"text\":\"T\",\"hints\":[" + hints + "]}]}";

        [Test]
        public void ValidExperiment_Loads_AndDraftIsReported()
        {
            var content = ContentLoader.Parse(Json(Experiment()));
            Assert.AreEqual(1, content.Experiments.Count);
            CollectionAssert.Contains(content.DraftEntries(), "experiment:e");
        }

        [Test]
        public void UnknownCompound_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Experiment(compound: "missing"))));

        [Test]
        public void WrongHintCount_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Experiment(hints: "\"a\",\"b\""))));

        [Test]
        public void UnknownPrerequisite_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Experiment(prerequisites: "\"later\""))));

        [Test]
        public void DuplicateId_Rejected() =>
            Assert.Throws<ContentException>(() => ContentLoader.Parse(Json(Experiment() + "," + Experiment())));
    }

    public class ExperimentProgressStoreTests
    {
        string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "drmole-progress-" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Test]
        public void CompletedExperiments_RoundTrip()
        {
            var file = new DiscoveryFile();
            file.CompletedExperiments.Add("bond-order-gases");
            var store = new FileDiscoveryStore(_dir);
            Assert.IsTrue(store.Write(file, out var detail), detail);
            var read = store.Read();
            Assert.AreEqual(StoreStatus.Ok, read.Status);
            Assert.AreEqual(DiscoveryFile.CurrentSchemaVersion, read.File.SchemaVersion);
            CollectionAssert.AreEqual(new[] { "bond-order-gases" }, read.File.CompletedExperiments);
        }

        [Test]
        public void Schema2File_ReadsAsNoneCompleted()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"), "{\"schemaVersion\":2,\"introCompleted\":true,\"entries\":[]}");
            var read = new FileDiscoveryStore(_dir).Read();
            Assert.AreEqual(StoreStatus.Ok, read.Status);
            Assert.IsTrue(read.File.IntroCompleted);
            CollectionAssert.IsEmpty(read.File.CompletedExperiments);
        }
    }
}
