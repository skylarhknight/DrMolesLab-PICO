using System;
using System.Collections.Generic;
using DrMole.Domain;

namespace DrMole.Application
{
    // F08 Discovery Cabinet records (docs/CONTRACTS <persistence_v1>). Plain data only: no engine
    // objects, no SDK handles. Atom poses are meters relative to the workspace frame, re-placed each launch.
    public enum SampleStation { Chamber, StandA, StandB }

    public sealed class AtomRecord
    {
        public string Id;
        public Element Element;
        // Schema 4 (CHEM11): explicit charge. Older files are migrated once on read (LegacyIonic).
        public int Charge;
        public double X, Y, Z;
    }

    public sealed class BondRecord
    {
        public string Id, A, B;
        // CHEM07 (schema 2). Schema 1 files have no order: single bond. Ionic associations: 0.
        public int Order = 1;
        // Schema 4 (CHEM11).
        public BondKind Kind = BondKind.Covalent;
    }

    // Schema 5 (CHEM11 G3): a specified stereo configuration (StereoSpec). Older files have none: unspecified.
    public sealed class StereoRecord
    {
        public StereoKind Kind;
        public string[] Atoms;
        public int Sign;
    }

    public sealed class ModelRecord
    {
        public List<AtomRecord> Atoms = new List<AtomRecord>();
        public List<BondRecord> Bonds = new List<BondRecord>();
        public List<StereoRecord> Stereo = new List<StereoRecord>();

        // Pre-schema-4 models: ionic links become associations and ions keep the charge the old rules derived.
        // Atom ids and poses are kept. Run once, when an old file is read.
        public void MigrateLegacyIonic()
        {
            // A malformed record is left for validation to report as corrupt.
            if (Atoms.Exists(x => x == null || string.IsNullOrEmpty(x.Id)) || Bonds.Exists(x => x == null || string.IsNullOrEmpty(x.Id)))
                return;
            var migrated = LegacyIonic.Migrate(DiscoveryService.ToSnapshot(this));
            for (int i = 0; i < Atoms.Count; i++) Atoms[i].Charge = migrated.Atoms[i].Charge;
            for (int i = 0; i < Bonds.Count; i++)
            {
                Bonds[i].Kind = migrated.Bonds[i].Kind;
                Bonds[i].Order = migrated.Bonds[i].Order;
            }
        }
    }

    // A sample keeps its own model snapshot, which may differ from the workspace after later edits.
    public sealed class SampleRecord
    {
        public SampleStation Station;
        public string CompoundId, ProfileId;
        public int ProfileVersion;
        public double TemperatureK, PressurePa;
        public ModelRecord Model = new ModelRecord();
    }

    public sealed class DiscoveryRecord
    {
        public string Id, CreatedUtc, Title, Observation;
        public ModelRecord Workspace = new ModelRecord();
        public List<SampleRecord> Samples = new List<SampleRecord>();
        public List<string> SourceRefs = new List<string>();
    }

    public sealed class DiscoveryFile
    {
        // 2: bond orders (CHEM07) and the CHEM08 elements. Schema 1 files read as single bonds.
        // 3: completed experiment IDs (F10). Schema 1-2 files read as none completed.
        // 4: explicit atom charges, bond kinds and the local-state rule version (CHEM11). Schema 1-3 models migrate
        // their ionic links once on read.
        // 5: specified stereo per model (CHEM11 G3). Schema 1-4 models read as unspecified.
        // 6: found compound IDs, the F12 compound log. Schema 1-5 files read as none found.
        public const int CurrentSchemaVersion = 6;
        public const int FirstChargeSchema = 4;

        public int SchemaVersion = CurrentSchemaVersion;
        public int RuleVersion = LocalStates.RuleVersion;
        public bool IntroCompleted;
        public List<string> CompletedExperiments = new List<string>();
        public List<string> FoundCompounds = new List<string>();
        public List<DiscoveryRecord> Entries = new List<DiscoveryRecord>();
    }

    public enum StoreStatus { Ok, Missing, Corrupt, NewerVersion, Failed }

    public sealed class StoreRead
    {
        public StoreStatus Status { get; }
        public DiscoveryFile File { get; }
        public string Detail { get; }

        public StoreRead(StoreStatus status, DiscoveryFile file = null, string detail = null)
        {
            Status = status;
            File = file;
            Detail = detail;
        }
    }

    // StorageAdapter (docs/CONTRACTS <platform_contracts>): app-private versioned storage with explicit
    // success/failure. Write must replace atomically and keep the last-known-good copy.
    public interface IDiscoveryStore
    {
        StoreRead Read();
        bool Write(DiscoveryFile file, out string detail);
        // Moves an unreadable file aside so it is kept, not silently overwritten.
        bool SetAsideCorrupt(out string detail);
    }

    public sealed class SaveResult
    {
        public bool Ok => Error == ErrorCode.None;
        public ErrorCode Error { get; }
        public string Detail { get; }
        public string EntryId { get; }

        SaveResult(ErrorCode error, string detail, string entryId)
        {
            Error = error;
            Detail = detail;
            EntryId = entryId;
        }

        public static SaveResult Success(string id) => new SaveResult(ErrorCode.None, null, id);
        public static SaveResult Fail(ErrorCode error, string detail) => new SaveResult(error, detail, null);
    }

    public sealed class LoadResult
    {
        public bool Ok => Error == ErrorCode.None;
        public ErrorCode Error { get; }
        public string Detail { get; }
        public DiscoveryRecord Entry { get; }

        LoadResult(ErrorCode error, string detail, DiscoveryRecord entry)
        {
            Error = error;
            Detail = detail;
            Entry = entry;
        }

        public static LoadResult Success(DiscoveryRecord entry) => new LoadResult(ErrorCode.None, null, entry);
        public static LoadResult Fail(ErrorCode error, string detail) => new LoadResult(error, detail, null);
    }

    public sealed class DiscoveryService
    {
        // F08: a bounded collection; the cabinet shows six cards per page (a shelf layout, not the save limit).
        public const int Capacity = 60;
        public const int MaxTitleLength = 40;

        readonly IDiscoveryStore _store;
        readonly CompoundCatalog _catalog;
        readonly IReadOnlyList<BehaviorProfile> _profiles;
        readonly ContentPolicy _policy;
        DiscoveryFile _file = new DiscoveryFile();

        public event Action<string> DiscoverySaved;
        // Any change to the stored entries: save, rename or delete.
        public event Action EntriesChanged;

        public IReadOnlyList<DiscoveryRecord> Entries => _file.Entries;
        public bool IsFull => _file.Entries.Count >= Capacity;
        public bool IntroCompleted => _file.IntroCompleted;
        public bool IsExperimentCompleted(string id) => _file.CompletedExperiments.Contains(id);
        // F12 compound log: catalog compounds the user has built (or made by a reaction) at least once, in order.
        public IReadOnlyList<string> FoundCompounds => _found;
        public bool IsFound(string compoundId) => _found.Contains(compoundId);
        readonly List<string> _found = new List<string>();
        // Saving is refused (with this reason) when the stored file must not be overwritten.
        public string ReadOnlyReason { get; private set; }
        public bool CanSave => ReadOnlyReason == null;
        // Shown to the user after Open when stored discoveries could not be used.
        public string OpenProblem { get; private set; }

        public DiscoveryService(IDiscoveryStore store, CompoundCatalog catalog, IReadOnlyList<BehaviorProfile> profiles,
            ContentPolicy policy)
        {
            _store = store;
            _catalog = catalog;
            _profiles = profiles;
            _policy = policy;
        }

        public void Open()
        {
            ReadOnlyReason = null;
            OpenProblem = null;
            _file = new DiscoveryFile();
            var read = _store.Read();
            switch (read.Status)
            {
                case StoreStatus.Ok:
                    _file = read.File ?? new DiscoveryFile();
                    break;
                case StoreStatus.Missing:
                    break;
                case StoreStatus.NewerVersion:
                    ReadOnlyReason = "Saved discoveries come from a newer version of the lab, so saving is off to protect them.";
                    OpenProblem = ReadOnlyReason;
                    break;
                case StoreStatus.Corrupt:
                    if (_store.SetAsideCorrupt(out var detail))
                        OpenProblem = "Saved discoveries could not be read. A copy was kept; the cabinet starts empty.";
                    else
                    {
                        ReadOnlyReason = "Saved discoveries could not be read or set aside, so saving is off. " + detail;
                        OpenProblem = ReadOnlyReason;
                    }
                    break;
                default:
                    ReadOnlyReason = "Saved discoveries could not be opened, so saving is off. " + read.Detail;
                    OpenProblem = ReadOnlyReason;
                    break;
            }
            _found.Clear();
            _found.AddRange(_file.FoundCompounds);
        }

        // replaceOldest must be true to save into a full cabinet; the caller confirms that with the user.
        public SaveResult Save(DiscoveryRecord entry, bool replaceOldest = false)
        {
            if (!CanSave) return SaveResult.Fail(ErrorCode.SaveFailed, ReadOnlyReason);
            if (entry == null) return SaveResult.Fail(ErrorCode.InvalidGraph, "Nothing to save.");
            if (IsFull && !replaceOldest)
                return SaveResult.Fail(ErrorCode.SaveFailed, $"The cabinet is full ({Capacity} discoveries).");

            entry.Id = NextId();
            var check = Validate(entry);
            if (!check.Ok) return SaveResult.Fail(check.Error, check.Detail);

            var next = Copy(_file);
            if (next.Entries.Count >= Capacity) next.Entries.RemoveAt(0);
            next.Entries.Add(entry);
            if (!_store.Write(next, out var detail)) return SaveResult.Fail(ErrorCode.SaveFailed, "Could not save: " + detail);

            _file = next;
            DiscoverySaved?.Invoke(entry.Id);
            EntriesChanged?.Invoke();
            return SaveResult.Success(entry.Id);
        }

        // F08 rename: a trimmed, non-empty title of at most MaxTitleLength characters, written atomically.
        public SaveResult Rename(string entryId, string title)
        {
            if (!CanSave) return SaveResult.Fail(ErrorCode.SaveFailed, ReadOnlyReason);
            int index = _file.Entries.FindIndex(e => e.Id == entryId);
            if (index < 0) return SaveResult.Fail(ErrorCode.NotFound, "That discovery is no longer in the cabinet.");
            title = (title ?? "").Trim();
            if (title.Length == 0) return SaveResult.Fail(ErrorCode.InvalidGraph, "A name needs at least one character.");
            if (title.Length > MaxTitleLength)
                return SaveResult.Fail(ErrorCode.InvalidGraph, $"Names can be at most {MaxTitleLength} characters.");
            var next = Copy(_file);
            var old = next.Entries[index];
            next.Entries[index] = new DiscoveryRecord
            {
                Id = old.Id, CreatedUtc = old.CreatedUtc, Title = title, Observation = old.Observation,
                Workspace = old.Workspace, Samples = old.Samples, SourceRefs = old.SourceRefs,
            };
            if (!_store.Write(next, out var detail)) return SaveResult.Fail(ErrorCode.SaveFailed, "Could not rename: " + detail);
            _file = next;
            EntriesChanged?.Invoke();
            return SaveResult.Success(entryId);
        }

        // F08 delete; the cabinet confirms with the user first.
        public SaveResult Delete(string entryId)
        {
            if (!CanSave) return SaveResult.Fail(ErrorCode.SaveFailed, ReadOnlyReason);
            int index = _file.Entries.FindIndex(e => e.Id == entryId);
            if (index < 0) return SaveResult.Fail(ErrorCode.NotFound, "That discovery is no longer in the cabinet.");
            var next = Copy(_file);
            next.Entries.RemoveAt(index);
            if (!_store.Write(next, out var detail)) return SaveResult.Fail(ErrorCode.SaveFailed, "Could not delete: " + detail);
            _file = next;
            EntriesChanged?.Invoke();
            return SaveResult.Success(entryId);
        }

        // F08 search: newest first; an empty query lists everything. Matches title, observation and compound ids.
        public List<DiscoveryRecord> Search(string query)
        {
            query = (query ?? "").Trim();
            var found = new List<DiscoveryRecord>();
            for (int i = _file.Entries.Count - 1; i >= 0; i--)
            {
                var e = _file.Entries[i];
                if (query.Length == 0 || Contains(e.Title, query) || Contains(e.Observation, query)
                    || e.Samples.Exists(s => Contains(s.CompoundId, query)))
                    found.Add(e);
            }
            return found;
        }

        static bool Contains(string text, string query) =>
            text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        public LoadResult Load(string entryId)
        {
            var entry = _file.Entries.Find(e => e.Id == entryId);
            if (entry == null) return LoadResult.Fail(ErrorCode.NotFound, "That discovery is no longer in the cabinet.");
            return Validate(entry);
        }

        // Best effort: an unwritable store only means the intro plays again next launch.
        public void MarkIntroCompleted()
        {
            if (_file.IntroCompleted || !CanSave) return;
            var next = Copy(_file);
            next.IntroCompleted = true;
            if (_store.Write(next, out _)) _file = next;
        }

        // F10 progress. Returns false with a reason when it could not be kept; the experiment still counts
        // as finished for this session, but the card will not show it next launch.
        public bool MarkExperimentCompleted(string id, out string detail)
        {
            detail = null;
            if (IsExperimentCompleted(id)) return true;
            if (!CanSave)
            {
                detail = ReadOnlyReason;
                return false;
            }
            var next = Copy(_file);
            next.CompletedExperiments.Add(id);
            if (!_store.Write(next, out detail)) return false;
            _file = next;
            return true;
        }

        string NextId()
        {
            int max = 0;
            foreach (var e in _file.Entries)
                if (e.Id != null && e.Id.Length > 1 && e.Id[0] == 'd' && int.TryParse(e.Id.Substring(1), out var n) && n > max)
                    max = n;
            return "d" + (max + 1);
        }

        // Adds a compound to the log; true the first time. It counts for this session even when it cannot be kept
        // (read-only or failed write); the log is never a reason to block building.
        public bool MarkFound(string compoundId)
        {
            if (string.IsNullOrEmpty(compoundId) || _found.Contains(compoundId)) return false;
            _found.Add(compoundId);
            if (!CanSave) return true;
            var next = Copy(_file);
            if (!next.FoundCompounds.Contains(compoundId)) next.FoundCompounds.Add(compoundId);
            if (_store.Write(next, out _)) _file = next;
            return true;
        }

        static DiscoveryFile Copy(DiscoveryFile file) => new DiscoveryFile
        {
            SchemaVersion = DiscoveryFile.CurrentSchemaVersion,
            IntroCompleted = file.IntroCompleted,
            CompletedExperiments = new List<string>(file.CompletedExperiments),
            FoundCompounds = new List<string>(file.FoundCompounds),
            Entries = new List<DiscoveryRecord>(file.Entries),
        };

        // Schema, finite numbers, IDs, graph rules, catalog/profile compatibility and content policy.
        public LoadResult Validate(DiscoveryRecord entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Id) || entry.Workspace == null || entry.Samples == null)
                return LoadResult.Fail(ErrorCode.CorruptSave, "The discovery record is incomplete.");

            var error = CheckModel(entry.Workspace, requirePoses: true, out var detail);
            if (error != ErrorCode.None) return LoadResult.Fail(error, detail);

            var stations = new HashSet<SampleStation>();
            foreach (var sample in entry.Samples)
            {
                if (sample == null || !stations.Add(sample.Station))
                    return LoadResult.Fail(ErrorCode.CorruptSave, "The discovery has a missing or repeated sample.");
                error = CheckSample(sample, out detail);
                if (error != ErrorCode.None) return LoadResult.Fail(error, detail);
            }
            return LoadResult.Success(entry);
        }

        ErrorCode CheckSample(SampleRecord sample, out string detail)
        {
            var compound = _catalog.Find(sample.CompoundId);
            if (compound == null)
            {
                detail = $"This lab has no compound '{sample.CompoundId}'.";
                return ErrorCode.NotFound;
            }
            BehaviorProfile profile = null;
            foreach (var p in _profiles)
                if (p.Id == sample.ProfileId) profile = p;
            if (profile == null || compound.BehaviorProfileId != profile.Id)
            {
                detail = $"{compound.DisplayName} has no matching sample profile '{sample.ProfileId}'.";
                return ErrorCode.NotFound;
            }
            if (profile.Version != sample.ProfileVersion)
            {
                detail = $"{compound.DisplayName} was saved with profile version {sample.ProfileVersion}; this lab has {profile.Version}.";
                return ErrorCode.UnsupportedSaveVersion;
            }
            if (!_policy.Allows(compound.ReviewState) || !_policy.Allows(profile.ReviewState))
            {
                detail = $"{compound.DisplayName} content is not verified.";
                return ErrorCode.UnverifiedContent;
            }
            if (!Finite(sample.TemperatureK) || !Finite(sample.PressurePa))
            {
                detail = "The saved conditions are not valid numbers.";
                return ErrorCode.CorruptSave;
            }
            if (!profile.InEnvelope(new Conditions(sample.TemperatureK, sample.PressurePa)))
            {
                detail = $"The saved conditions lie outside {compound.DisplayName}'s supported range.";
                return ErrorCode.OutOfRange;
            }

            var error = CheckModel(sample.Model, requirePoses: false, out detail);
            if (error != ErrorCode.None) return error;
            var recognition = _catalog.Recognize(ToSnapshot(sample.Model));
            if (recognition.Status != RecognitionStatus.Recognized || recognition.Compound.Id != compound.Id)
            {
                detail = $"The saved {compound.DisplayName} sample model does not match its structure.";
                return ErrorCode.InvalidGraph;
            }
            return ErrorCode.None;
        }

        static ErrorCode CheckModel(ModelRecord model, bool requirePoses, out string detail)
        {
            detail = null;
            if (model == null || model.Atoms == null || model.Bonds == null)
            {
                detail = "The saved model is incomplete.";
                return ErrorCode.CorruptSave;
            }
            foreach (var atom in model.Atoms)
            {
                if (atom == null || string.IsNullOrEmpty(atom.Id) || !Enum.IsDefined(typeof(Element), atom.Element))
                {
                    detail = "The saved model has an invalid atom.";
                    return ErrorCode.CorruptSave;
                }
                if (requirePoses && (!Finite(atom.X) || !Finite(atom.Y) || !Finite(atom.Z)))
                {
                    detail = "The saved model has an invalid position.";
                    return ErrorCode.CorruptSave;
                }
            }
            foreach (var bond in model.Bonds)
            {
                if (bond == null || string.IsNullOrEmpty(bond.Id))
                {
                    detail = "The saved model has an invalid bond.";
                    return ErrorCode.CorruptSave;
                }
            }
            return GraphEditor.ValidateGraph(ToSnapshot(model), out detail);
        }

        public static ModelSnapshot ToSnapshot(ModelRecord model)
        {
            var atoms = new List<Atom>();
            foreach (var a in model.Atoms) atoms.Add(new Atom(a.Id, a.Element, a.Charge));
            var bonds = new List<Bond>();
            foreach (var b in model.Bonds) bonds.Add(new Bond(b.Id, b.A, b.B, b.Order, b.Kind));
            var stereo = new List<StereoSpec>();
            foreach (var s in model.Stereo) stereo.Add(new StereoSpec(s.Kind, s.Atoms, s.Sign));
            return new ModelSnapshot(atoms, bonds, stereo);
        }

        public static ModelRecord ToRecord(MolecularGraph graph, Func<string, (double x, double y, double z)> pose = null)
        {
            var record = new ModelRecord();
            foreach (var a in graph.Atoms)
            {
                (double x, double y, double z) p = pose != null ? pose(a.Id) : (0d, 0d, 0d);
                record.Atoms.Add(new AtomRecord { Id = a.Id, Element = a.Element, Charge = a.Charge, X = p.x, Y = p.y, Z = p.z });
            }
            foreach (var b in graph.Bonds) record.Bonds.Add(new BondRecord { Id = b.Id, A = b.AtomA, B = b.AtomB, Order = b.Order, Kind = b.Kind });
            foreach (var s in graph.Stereo)
                record.Stereo.Add(new StereoRecord { Kind = s.Kind, Atoms = new List<string>(s.Atoms).ToArray(), Sign = s.Sign });
            return record;
        }

        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
