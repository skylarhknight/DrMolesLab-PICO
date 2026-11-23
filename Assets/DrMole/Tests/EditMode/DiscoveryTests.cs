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
    // In-memory StorageAdapter; can be told to fail writes or report stored states.
    sealed class MemoryStore : IDiscoveryStore
    {
        public StoreRead NextRead = new StoreRead(StoreStatus.Missing);
        public DiscoveryFile Written;
        public int Writes;
        public bool FailWrites;
        public bool SetAside;

        public StoreRead Read() => NextRead;

        public bool Write(DiscoveryFile file, out string detail)
        {
            detail = FailWrites ? "disk full" : null;
            if (FailWrites) return false;
            Writes++;
            Written = file;
            return true;
        }

        public bool SetAsideCorrupt(out string detail)
        {
            detail = null;
            SetAside = true;
            return true;
        }
    }

    // T5: save/restore, failures and schema handling (docs/CONTRACTS <persistence_v1>).
    public class DiscoveryServiceTests
    {
        LabContent _content;
        MemoryStore _store;
        DiscoveryService _service;

        [SetUp]
        public void SetUp()
        {
            _content = ContentLoader.LoadBundled();
            _store = new MemoryStore();
            _service = new DiscoveryService(_store, _content.Catalog, _content.Profiles, new ContentPolicy(allowDraft: false));
            _service.Open();
        }

        DiscoveryRecord WaterDiscovery(double temperatureK = 360)
        {
            var water = _content.Catalog.Find("water");
            var record = new DiscoveryRecord
            {
                CreatedUtc = "2026-10-22T12:00:00Z",
                Title = "Water",
                Observation = "Water at 86.9 °C: liquid.",
                Workspace = DiscoveryService.ToRecord(water.Graph, id => (0.1, 0.2, 0.3)),
            };
            record.Samples.Add(new SampleRecord
            {
                Station = SampleStation.Chamber, CompoundId = "water", ProfileId = "water-liquid-vapor", ProfileVersion = 1,
                TemperatureK = temperatureK, PressurePa = 101325, Model = DiscoveryService.ToRecord(water.Graph),
            });
            record.SourceRefs.Add("S14");
            return record;
        }

        [Test]
        public void Save_ThenLoad_RoundTrips()
        {
            string saved = null;
            _service.DiscoverySaved += id => saved = id;

            var result = _service.Save(WaterDiscovery());
            Assert.IsTrue(result.Ok, result.Detail);
            Assert.AreEqual(result.EntryId, saved);
            Assert.AreEqual(1, _store.Written.Entries.Count);

            var load = _service.Load(result.EntryId);
            Assert.IsTrue(load.Ok, load.Detail);
            Assert.AreEqual(360, load.Entry.Samples[0].TemperatureK, 1e-9);
            Assert.AreEqual(3, load.Entry.Workspace.Atoms.Count);
        }

        [Test]
        public void WriteFailure_NoEventAndNoEntry()
        {
            bool raised = false;
            _service.DiscoverySaved += _ => raised = true;
            _store.FailWrites = true;

            var result = _service.Save(WaterDiscovery());
            Assert.AreEqual(ErrorCode.SaveFailed, result.Error);
            Assert.IsFalse(raised);
            Assert.AreEqual(0, _service.Entries.Count);
        }

        [Test]
        public void NewerSchema_IsReadOnly()
        {
            _store.NextRead = new StoreRead(StoreStatus.NewerVersion);
            _service.Open();

            Assert.IsFalse(_service.CanSave);
            Assert.AreEqual(ErrorCode.SaveFailed, _service.Save(WaterDiscovery()).Error);
            Assert.AreEqual(0, _store.Writes);
            Assert.IsNotNull(_service.OpenProblem);
        }

        [Test]
        public void CorruptFile_SetAsideAndStartsEmpty()
        {
            _store.NextRead = new StoreRead(StoreStatus.Corrupt, detail: "truncated");
            _service.Open();

            Assert.IsTrue(_store.SetAside);
            Assert.IsTrue(_service.CanSave);
            Assert.AreEqual(0, _service.Entries.Count);
            Assert.IsNotNull(_service.OpenProblem);
        }

        [Test]
        public void InvalidContent_Rejected()
        {
            var nan = WaterDiscovery(double.NaN);
            Assert.AreEqual(ErrorCode.CorruptSave, _service.Save(nan).Error);

            var outOfRange = WaterDiscovery(500);
            Assert.AreEqual(ErrorCode.OutOfRange, _service.Save(outOfRange).Error);

            var unknown = WaterDiscovery();
            unknown.Samples[0].CompoundId = "benzene";
            Assert.AreEqual(ErrorCode.NotFound, _service.Save(unknown).Error);

            var newerProfile = WaterDiscovery();
            newerProfile.Samples[0].ProfileVersion = 2;
            Assert.AreEqual(ErrorCode.UnsupportedSaveVersion, _service.Save(newerProfile).Error);

            var mismatched = WaterDiscovery();
            mismatched.Samples[0].Model.Bonds.RemoveAt(0);
            Assert.AreEqual(ErrorCode.InvalidGraph, _service.Save(mismatched).Error);

            var badPose = WaterDiscovery();
            badPose.Workspace.Atoms[0].X = double.PositiveInfinity;
            Assert.AreEqual(ErrorCode.CorruptSave, _service.Save(badPose).Error);

            Assert.AreEqual(0, _store.Writes);
        }

        [Test]
        public void FullCabinet_NeedsReplaceOldest()
        {
            var first = _service.Save(WaterDiscovery()).EntryId;
            for (int i = 1; i < DiscoveryService.Capacity; i++) Assert.IsTrue(_service.Save(WaterDiscovery()).Ok);
            Assert.IsTrue(_service.IsFull);

            Assert.AreEqual(ErrorCode.SaveFailed, _service.Save(WaterDiscovery()).Error);
            var replaced = _service.Save(WaterDiscovery(), replaceOldest: true);
            Assert.IsTrue(replaced.Ok, replaced.Detail);
            Assert.AreEqual(DiscoveryService.Capacity, _service.Entries.Count);
            Assert.AreEqual(ErrorCode.NotFound, _service.Load(first).Error);
            Assert.AreNotEqual(first, replaced.EntryId);
        }

        [Test]
        public void Collection_KeepsMoreThanAShelf_RenamesDeletesAndSearches()
        {
            var ids = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 8; i++) ids.Add(_service.Save(WaterDiscovery()).EntryId);
            Assert.AreEqual(8, _service.Entries.Count, "six is a shelf layout, not the save limit");
            Assert.Greater(DiscoveryService.Capacity, 6);

            Assert.IsTrue(_service.Rename(ids[2], "  Boiling water  ").Ok);
            Assert.AreEqual("Boiling water", _service.Load(ids[2]).Entry.Title);
            Assert.AreEqual(ErrorCode.InvalidGraph, _service.Rename(ids[2], "   ").Error);
            Assert.AreEqual(ErrorCode.InvalidGraph, _service.Rename(ids[2], new string('a', DiscoveryService.MaxTitleLength + 1)).Error);
            Assert.AreEqual(ErrorCode.NotFound, _service.Rename("nope", "x").Error);

            var found = _service.Search("boiling");
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual(ids[2], found[0].Id);
            Assert.AreEqual(8, _service.Search("water").Count, "compound id and observation match too");
            Assert.AreEqual(ids[7], _service.Search("").First().Id, "newest first");

            int writes = _store.Writes;
            Assert.IsTrue(_service.Delete(ids[0]).Ok);
            Assert.AreEqual(writes + 1, _store.Writes);
            Assert.AreEqual(7, _service.Entries.Count);
            Assert.AreEqual(ErrorCode.NotFound, _service.Load(ids[0]).Error);
            Assert.AreEqual(ErrorCode.NotFound, _service.Delete(ids[0]).Error);
            Assert.AreEqual(7, _store.Written.Entries.Count, "the deletion was written");
        }

        [Test]
        public void IntroCompleted_Persists()
        {
            _service.MarkIntroCompleted();
            Assert.IsTrue(_store.Written.IntroCompleted);
            _store.NextRead = new StoreRead(StoreStatus.Ok, _store.Written);
            _service.Open();
            Assert.IsTrue(_service.IntroCompleted);
        }
    }

    public class FileDiscoveryStoreTests
    {
        string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "drmole-store-" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static DiscoveryFile Fixture()
        {
            var file = new DiscoveryFile { IntroCompleted = true };
            var entry = new DiscoveryRecord { Id = "d1", CreatedUtc = "2026-10-22T12:00:00Z", Title = "Water", Observation = "obs" };
            entry.Workspace.Atoms.Add(new AtomRecord { Id = "a1", Element = Element.O, X = 0.1, Y = 0.2, Z = -0.3 });
            entry.Samples.Add(new SampleRecord
            {
                Station = SampleStation.StandB, CompoundId = "dimethyl-ether", ProfileId = "dimethyl-ether-reference",
                ProfileVersion = 1, TemperatureK = 298.15, PressurePa = 101325,
                Model = new ModelRecord { Atoms = new List<AtomRecord> { new AtomRecord { Id = "x", Element = Element.C } } },
            });
            entry.SourceRefs.Add("S12");
            file.Entries.Add(entry);
            return file;
        }

        [Test]
        public void WriteRead_RoundTripsAndKeepsBackup()
        {
            var store = new FileDiscoveryStore(_dir);
            Assert.AreEqual(StoreStatus.Missing, store.Read().Status);
            Assert.IsTrue(store.Write(Fixture(), out var detail), detail);
            Assert.IsTrue(store.Write(Fixture(), out detail), detail);

            var read = store.Read();
            Assert.AreEqual(StoreStatus.Ok, read.Status, read.Detail);
            Assert.IsTrue(read.File.IntroCompleted);
            var entry = read.File.Entries[0];
            Assert.AreEqual(Element.O, entry.Workspace.Atoms[0].Element);
            Assert.AreEqual(-0.3, entry.Workspace.Atoms[0].Z, 1e-9);
            Assert.AreEqual(SampleStation.StandB, entry.Samples[0].Station);
            Assert.AreEqual("S12", entry.SourceRefs[0]);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "discoveries.json.bak")));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "discoveries.json.tmp")));
        }

        [Test]
        public void TruncatedFile_ReadsCorrupt_AndIsSetAside()
        {
            var store = new FileDiscoveryStore(_dir);
            store.Write(Fixture(), out _);
            var path = Path.Combine(_dir, "discoveries.json");
            var text = File.ReadAllText(path);
            File.WriteAllText(path, text.Substring(0, text.Length / 2));

            Assert.AreEqual(StoreStatus.Corrupt, store.Read().Status);
            Assert.IsTrue(store.SetAsideCorrupt(out _));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "discoveries.corrupt.json")));
            Assert.AreEqual(StoreStatus.Missing, store.Read().Status);
        }

        [Test]
        public void NewerSchema_NotParsed()
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(Path.Combine(_dir, "discoveries.json"), "{\"schemaVersion\":" + (DiscoveryFile.CurrentSchemaVersion + 1) + ",\"entries\":[]}");
            Assert.AreEqual(StoreStatus.NewerVersion, new FileDiscoveryStore(_dir).Read().Status);
        }
    }

    public class FileLabSessionStoreTests
    {
        string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "drmole-session-" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static LabSessionRecord Fixture(string saved = "2026-10-25T12:00:00Z")
        {
            var session = new LabSessionRecord { SavedUtc = saved };
            session.Experiment.Workspace.Atoms.Add(new AtomRecord { Id = "a1", Element = Element.N, X = 0.1, Y = 0.05, Z = -0.2 });
            session.Tools.Add(new ToolPlacementRecord { Tool = "MatterMaker", X = 0.3, Y = 0.1, Z = -0.05, Yaw = 20 });
            return session;
        }

        [Test]
        public void WriteRead_RoundTripsExperimentAndTools()
        {
            var store = new FileLabSessionStore(_dir);
            Assert.IsFalse(store.Exists);
            Assert.AreEqual(StoreStatus.Missing, store.Read(out _, out _));
            Assert.IsTrue(store.Write(Fixture(), out var detail), detail);
            Assert.IsTrue(store.Exists);

            Assert.AreEqual(StoreStatus.Ok, store.Read(out var read, out detail), detail);
            Assert.AreEqual("2026-10-25T12:00:00Z", read.SavedUtc);
            Assert.AreEqual(Element.N, read.Experiment.Workspace.Atoms[0].Element);
            Assert.AreEqual(-0.2, read.Experiment.Workspace.Atoms[0].Z, 1e-9);
            Assert.AreEqual("MatterMaker", read.Tools[0].Tool);
            Assert.AreEqual(20, read.Tools[0].Yaw, 1e-9);
        }

        [Test]
        public void LabNameAndTutorialCheckpoint_RoundTripAndDefaultForOlderLabs()
        {
            var store = new FileLabSessionStore(_dir);
            var session = Fixture();
            session.Name = "Bubble works";
            session.GuideCheckpoint = "ReadElement";
            Assert.IsTrue(store.Write(session, out var detail), detail);
            Assert.AreEqual(StoreStatus.Ok, store.Read(out var named, out detail), detail);
            Assert.AreEqual(session.Name, named.Name);
            Assert.AreEqual(session.GuideCheckpoint, named.GuideCheckpoint);

            var path = Path.Combine(_dir, "lab-session.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"schemaVersion\": " + LabSessionRecord.CurrentSchemaVersion, "\"schemaVersion\": 6"));
            Assert.AreEqual(StoreStatus.Ok, store.Read(out var legacy, out detail), detail);
            Assert.IsNull(legacy.Name);
            Assert.IsNull(legacy.GuideCheckpoint);
            Assert.AreEqual(Element.N, legacy.Experiment.Workspace.Atoms[0].Element);
        }

        [Test]
        public void UnchangedLab_IsNotRewritten()
        {
            var store = new FileLabSessionStore(_dir);
            store.Write(Fixture("2026-10-25T12:00:00Z"), out _);
            store.Write(Fixture("2026-10-25T12:00:10Z"), out _);
            store.Read(out var read, out _);
            Assert.AreEqual("2026-10-25T12:00:00Z", read.SavedUtc, "Same lab, only a newer time: kept as is");

            var moved = Fixture("2026-10-25T12:00:20Z");
            moved.Tools[0].X = 0.4;
            store.Write(moved, out _);
            store.Read(out read, out _);
            Assert.AreEqual(0.4, read.Tools[0].X, 1e-9);
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "lab-session.json.bak")));
        }

        [Test]
        public void Bench_RoundTrips_AndOlderSessionsHaveNone()
        {
            var store = new FileLabSessionStore(_dir);
            var session = new LabSessionRecord { SavedUtc = "2026-11-07T00:00:00Z" };
            session.Bench = new BenchRecord { On = true, Digital = true, X = 0.2, Y = -0.1, Z = 0.05, Yaw = 15 };
            Assert.IsTrue(store.Write(session, out var detail), detail);
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_dir).Read(out var read, out _));
            Assert.IsTrue(read.Bench.On && read.Bench.Digital);
            Assert.AreEqual(0.2, read.Bench.X, 1e-9);
            Assert.AreEqual(15, read.Bench.Yaw, 1e-9);
            var path = Path.Combine(_dir, "lab-session.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"schemaVersion\": " + LabSessionRecord.CurrentSchemaVersion, "\"schemaVersion\": 4"));
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_dir).Read(out var old, out _));
            Assert.IsNull(old.Bench, "Schema 4 sessions carry no bench");
        }

        [Test]
        public void RoomAnchor_RoundTrips_AndOlderSessionsHaveNone()
        {
            var store = new FileLabSessionStore(_dir);
            var session = new LabSessionRecord { SavedUtc = "2026-11-07T00:00:00Z", RoomAnchor = "0b9f3c2e-5d41-4a7a-9a11-3f2c6d8e1b20" };
            Assert.IsTrue(store.Write(session, out var detail), detail);
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_dir).Read(out var read, out _));
            Assert.AreEqual(session.RoomAnchor, read.RoomAnchor);

            session.RoomAnchor = null;
            Assert.IsTrue(store.Write(session, out detail), detail);
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_dir).Read(out var none, out _));
            Assert.IsNull(none.RoomAnchor, "A forgotten spot reads back as none");

            session.RoomAnchor = "0b9f3c2e-5d41-4a7a-9a11-3f2c6d8e1b20";
            Assert.IsTrue(store.Write(session, out detail), detail);
            var path = Path.Combine(_dir, "lab-session.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"schemaVersion\": " + LabSessionRecord.CurrentSchemaVersion, "\"schemaVersion\": 5"));
            Assert.AreEqual(StoreStatus.Ok, new FileLabSessionStore(_dir).Read(out var old, out _));
            Assert.IsNull(old.RoomAnchor, "Schema 5 sessions carry no room anchor");
        }

        [Test]
        public void BadFiles_ReadCorruptOrNewer()
        {
            Directory.CreateDirectory(_dir);
            var path = Path.Combine(_dir, "lab-session.json");
            var store = new FileLabSessionStore(_dir);
            File.WriteAllText(path, "{\"schemaVersion\":" + (LabSessionRecord.CurrentSchemaVersion + 1) + "}");
            Assert.AreEqual(StoreStatus.NewerVersion, store.Read(out _, out _));
            File.WriteAllText(path, "{\"schemaVersion\":1,\"tools\":[");
            Assert.AreEqual(StoreStatus.Corrupt, store.Read(out _, out _));
        }
    }

    public class RestoreCommandTests
    {
        [Test]
        public void Restore_ReplacesWorkspaceInOneRevision_AndIsUndoable()
        {
            var editor = new GraphEditor();
            TestGraphs.AddAtoms(editor, Element.C, Element.H);
            int before = editor.Current.Revision;

            var result = editor.Apply(new GraphCommand.Restore(TestGraphs.Water("o", "h1", "h2")), before);
            Assert.IsTrue(result.Ok, result.Detail);
            Assert.AreEqual(before + 1, editor.Current.Revision);
            Assert.AreEqual(3, editor.Current.Atoms.Count);
            Assert.IsNotNull(editor.Current.FindAtom(result.IdMap["o"]));
            Assert.AreNotEqual("o", result.IdMap["o"]);

            Assert.IsTrue(editor.Apply(new GraphCommand.Undo(), editor.Current.Revision).Ok);
            Assert.AreEqual(2, editor.Current.Atoms.Count);
        }

        [Test]
        public void Restore_InvalidGraph_LeavesWorkspaceUnchanged()
        {
            var editor = new GraphEditor();
            var ids = TestGraphs.AddAtoms(editor, Element.O);
            var bad = new MolecularGraph(new[] { new Atom("h", Element.H) }, new[] { new Bond("b", "h", "h") });

            var result = editor.Apply(new GraphCommand.Restore(bad), editor.Current.Revision);
            Assert.AreEqual(ErrorCode.InvalidGraph, result.Error);
            Assert.AreEqual(1, editor.Current.Atoms.Count);
            Assert.IsNotNull(editor.Current.FindAtom(ids[0]));
        }

        [Test]
        public void Restore_EmptyGraph_ClearsWorkspace()
        {
            var editor = new GraphEditor();
            TestGraphs.AddAtoms(editor, Element.O);
            var result = editor.Apply(new GraphCommand.Restore(new MolecularGraph(null, null)), editor.Current.Revision);
            Assert.IsTrue(result.Ok, result.Detail);
            Assert.IsTrue(editor.Current.IsEmpty);
        }
    }
}
