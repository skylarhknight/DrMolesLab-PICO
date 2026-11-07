using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DrMole.Application;
using DrMole.Domain;
using UnityEngine;

namespace DrMole.Platform.Common
{
    // StorageAdapter for both targets: versioned JSON in app-private storage (Application.persistentDataPath,
    // Android app-specific storage [A01]). Writes go to a temp file, are flushed, then replace the current
    // file while the previous one is kept as the last-known-good backup.
    public sealed class FileDiscoveryStore : IDiscoveryStore
    {
        const string FileName = "discoveries.json";

        readonly string _path;
        readonly string _corrupt;

        public FileDiscoveryStore(string directory)
        {
            _path = Path.Combine(directory, FileName);
            _corrupt = Path.Combine(directory, "discoveries.corrupt.json");
        }

        public static FileDiscoveryStore Default() => new FileDiscoveryStore(UnityEngine.Application.persistentDataPath);

        public StoreRead Read()
        {
            string text;
            try
            {
                if (!File.Exists(_path)) return new StoreRead(StoreStatus.Missing);
                text = File.ReadAllText(_path, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new StoreRead(StoreStatus.Failed, detail: e.Message);
            }

            FileDto dto;
            try
            {
                var header = JsonUtility.FromJson<HeaderDto>(text);
                if (header == null || header.schemaVersion < 1) return new StoreRead(StoreStatus.Corrupt, detail: "No schema version.");
                if (header.schemaVersion > DiscoveryFile.CurrentSchemaVersion || header.ruleVersion > LocalStates.RuleVersion)
                    return new StoreRead(StoreStatus.NewerVersion);
                dto = JsonUtility.FromJson<FileDto>(text);
            }
            catch (ArgumentException e)
            {
                return new StoreRead(StoreStatus.Corrupt, detail: e.Message);
            }
            if (dto == null || dto.entries == null) return new StoreRead(StoreStatus.Corrupt, detail: "No entries.");

            var file = new DiscoveryFile { SchemaVersion = dto.schemaVersion, IntroCompleted = dto.introCompleted };
            foreach (var id in dto.completedExperiments ?? new string[0])
                if (!string.IsNullOrEmpty(id) && !file.CompletedExperiments.Contains(id)) file.CompletedExperiments.Add(id);
            foreach (var id in dto.foundCompounds ?? new string[0])
                if (!string.IsNullOrEmpty(id) && !file.FoundCompounds.Contains(id)) file.FoundCompounds.Add(id);
            bool legacy = dto.schemaVersion < DiscoveryFile.FirstChargeSchema;
            foreach (var e in dto.entries)
            {
                // A structurally unreadable entry marks the whole file corrupt; DiscoveryService validates content on load.
                var entry = FromDto(e, legacy);
                if (entry == null) return new StoreRead(StoreStatus.Corrupt, detail: "An entry could not be read.");
                file.Entries.Add(entry);
            }
            return new StoreRead(StoreStatus.Ok, file);
        }

        public bool Write(DiscoveryFile file, out string detail)
        {
            if (WriteAtomically(_path, JsonUtility.ToJson(ToDto(file), prettyPrint: true), out detail)) return true;
            Debug.LogWarning("[DrMole] Discovery save failed: " + detail);
            return false;
        }

        // Temp file, flushed, then swapped in; the previous file is kept as `<path>.bak`.
        internal static bool WriteAtomically(string path, string json, out string detail)
        {
            detail = null;
            var temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = Encoding.UTF8.GetBytes(json);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(temp, path, path + ".bak");
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(path, path + ".bak", overwrite: true);
                        File.Delete(path);
                        File.Move(temp, path);
                    }
                }
                else
                {
                    File.Move(temp, path);
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                detail = e.Message;
                return false;
            }
        }

        public bool SetAsideCorrupt(out string detail)
        {
            detail = null;
            try
            {
                if (File.Exists(_corrupt)) File.Delete(_corrupt);
                if (File.Exists(_path)) File.Move(_path, _corrupt);
                Debug.LogWarning("[DrMole] Unreadable discoveries file kept as " + _corrupt);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                detail = e.Message;
                return false;
            }
        }

        static FileDto ToDto(DiscoveryFile file)
        {
            var dto = new FileDto
            {
                schemaVersion = DiscoveryFile.CurrentSchemaVersion,
                ruleVersion = LocalStates.RuleVersion,
                introCompleted = file.IntroCompleted,
                completedExperiments = file.CompletedExperiments.ToArray(),
                foundCompounds = file.FoundCompounds.ToArray(),
                entries = new EntryDto[file.Entries.Count],
            };
            for (int i = 0; i < file.Entries.Count; i++) dto.entries[i] = ToDto(file.Entries[i]);
            return dto;
        }

        internal static EntryDto ToDto(DiscoveryRecord e)
        {
            var samples = new SampleDto[e.Samples.Count];
            for (int s = 0; s < samples.Length; s++)
            {
                var r = e.Samples[s];
                samples[s] = new SampleDto
                {
                    station = r.Station.ToString(), compoundId = r.CompoundId, profileId = r.ProfileId,
                    profileVersion = r.ProfileVersion, temperatureK = r.TemperatureK, pressurePa = r.PressurePa,
                    model = ToDto(r.Model),
                };
            }
            return new EntryDto
            {
                id = e.Id, createdUtc = e.CreatedUtc, title = e.Title, observation = e.Observation,
                workspace = ToDto(e.Workspace), samples = samples, sourceRefs = e.SourceRefs.ToArray(),
            };
        }

        static ModelDto ToDto(ModelRecord model)
        {
            var dto = new ModelDto
            {
                atoms = new AtomDto[model.Atoms.Count], bonds = new BondDto[model.Bonds.Count], stereo = new StereoDto[model.Stereo.Count],
            };
            for (int i = 0; i < dto.stereo.Length; i++)
            {
                var s = model.Stereo[i];
                dto.stereo[i] = new StereoDto { kind = s.Kind.ToString(), atoms = s.Atoms, sign = s.Sign };
            }
            for (int i = 0; i < dto.atoms.Length; i++)
            {
                var a = model.Atoms[i];
                dto.atoms[i] = new AtomDto { id = a.Id, element = a.Element.ToString(), charge = a.Charge, x = a.X, y = a.Y, z = a.Z };
            }
            for (int i = 0; i < dto.bonds.Length; i++)
            {
                var b = model.Bonds[i];
                dto.bonds[i] = new BondDto { id = b.Id, a = b.A, b = b.B, order = b.Order, kind = b.Kind.ToString() };
            }
            return dto;
        }

        // legacy: written before schema 4 (no charges or kinds); its ionic links are migrated once here.
        internal static DiscoveryRecord FromDto(EntryDto e, bool legacy)
        {
            if (e == null) return null;
            var entry = new DiscoveryRecord
            {
                Id = e.id, CreatedUtc = e.createdUtc, Title = e.title, Observation = e.observation,
                Workspace = FromDto(e.workspace, legacy),
                SourceRefs = new List<string>(e.sourceRefs ?? new string[0]),
            };
            if (entry.Workspace == null) return null;
            foreach (var s in e.samples ?? new SampleDto[0])
            {
                if (s == null || !Enum.TryParse(s.station, out SampleStation station)) return null;
                var model = FromDto(s.model, legacy);
                if (model == null) return null;
                entry.Samples.Add(new SampleRecord
                {
                    Station = station, CompoundId = s.compoundId, ProfileId = s.profileId, ProfileVersion = s.profileVersion,
                    TemperatureK = s.temperatureK, PressurePa = s.pressurePa, Model = model,
                });
            }
            return entry;
        }

        static ModelRecord FromDto(ModelDto m, bool legacy)
        {
            if (m == null) return null;
            var model = new ModelRecord();
            foreach (var a in m.atoms ?? new AtomDto[0])
            {
                if (a == null || !Enum.TryParse(a.element, out Element element)) return null;
                model.Atoms.Add(new AtomRecord { Id = a.id, Element = element, Charge = legacy ? 0 : a.charge, X = a.x, Y = a.y, Z = a.z });
            }
            foreach (var b in m.bonds ?? new BondDto[0])
            {
                if (b == null) return null;
                if (legacy)
                {
                    model.Bonds.Add(new BondRecord { Id = b.id, A = b.a, B = b.b, Order = b.order == 0 ? 1 : b.order });
                    continue;
                }
                if (!Enum.TryParse(b.kind, out BondKind kind) || !Enum.IsDefined(typeof(BondKind), kind)) return null;
                model.Bonds.Add(new BondRecord { Id = b.id, A = b.a, B = b.b, Order = b.order, Kind = kind });
            }
            foreach (var s in m.stereo ?? new StereoDto[0])
            {
                // A malformed configuration marks the file corrupt; one that no longer fits the graph is dropped on load.
                if (s == null || !Enum.TryParse(s.kind, out StereoKind kind) || !Enum.IsDefined(typeof(StereoKind), kind)
                    || s.atoms == null || s.atoms.Length != 4 || (s.sign != 1 && s.sign != -1)) return null;
                model.Stereo.Add(new StereoRecord { Kind = kind, Atoms = s.atoms, Sign = s.sign });
            }
            if (legacy) model.MigrateLegacyIonic();
            return model;
        }

#pragma warning disable 0649 // Assigned by JsonUtility.
        [Serializable] class HeaderDto { public int schemaVersion, ruleVersion; }

        [Serializable] class FileDto
        {
            public int schemaVersion;
            // Schema 4: LocalStates.RuleVersion the charges and kinds were written under.
            public int ruleVersion;
            public bool introCompleted;
            // Schema 3 (F10). Absent in older files: none completed.
            public string[] completedExperiments;
            // Schema 6 (F12 compound log). Absent in older files: none found.
            public string[] foundCompounds;
            public EntryDto[] entries;
        }

        [Serializable] internal class EntryDto
        {
            public string id, createdUtc, title, observation;
            public ModelDto workspace;
            public SampleDto[] samples;
            public string[] sourceRefs;
        }

        [Serializable] internal class SampleDto
        {
            public string station, compoundId, profileId;
            public int profileVersion;
            public double temperatureK, pressurePa;
            public ModelDto model;
        }

        [Serializable] internal class ModelDto
        {
            public AtomDto[] atoms;
            public BondDto[] bonds;
            // Schema 5: specified stereo; absent before (unspecified).
            public StereoDto[] stereo;
        }

        [Serializable] internal class StereoDto { public string kind; public string[] atoms; public int sign; }

        // charge: schema 4; absent before (legacy charges are derived from ionic links on read).
        [Serializable] internal class AtomDto { public string id, element; public int charge; public double x, y, z; }
        // order 0 (absent in schema 1 files) reads as a single bond; from schema 4 it is an ionic association's order.
        // kind (schema 4): "Covalent" or "Ionic".
        [Serializable] internal class BondDto { public string id, a, b; public int order; public string kind; }
#pragma warning restore 0649
    }
}
