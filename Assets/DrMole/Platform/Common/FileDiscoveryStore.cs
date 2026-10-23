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
        readonly string _temp;
        readonly string _backup;
        readonly string _corrupt;

        public FileDiscoveryStore(string directory)
        {
            _path = Path.Combine(directory, FileName);
            _temp = _path + ".tmp";
            _backup = _path + ".bak";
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
                if (header.schemaVersion > DiscoveryFile.CurrentSchemaVersion) return new StoreRead(StoreStatus.NewerVersion);
                dto = JsonUtility.FromJson<FileDto>(text);
            }
            catch (ArgumentException e)
            {
                return new StoreRead(StoreStatus.Corrupt, detail: e.Message);
            }
            if (dto == null || dto.entries == null) return new StoreRead(StoreStatus.Corrupt, detail: "No entries.");

            var file = new DiscoveryFile { SchemaVersion = dto.schemaVersion, IntroCompleted = dto.introCompleted };
            foreach (var e in dto.entries)
            {
                // A structurally unreadable entry marks the whole file corrupt; DiscoveryService validates content on load.
                var entry = FromDto(e);
                if (entry == null) return new StoreRead(StoreStatus.Corrupt, detail: "An entry could not be read.");
                file.Entries.Add(entry);
            }
            return new StoreRead(StoreStatus.Ok, file);
        }

        public bool Write(DiscoveryFile file, out string detail)
        {
            detail = null;
            try
            {
                var json = JsonUtility.ToJson(ToDto(file), prettyPrint: true);
                Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
                using (var stream = new FileStream(_temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = Encoding.UTF8.GetBytes(json);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(_path))
                {
                    try
                    {
                        File.Replace(_temp, _path, _backup);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(_path, _backup, overwrite: true);
                        File.Delete(_path);
                        File.Move(_temp, _path);
                    }
                }
                else
                {
                    File.Move(_temp, _path);
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                detail = e.Message;
                Debug.LogWarning("[DrMole] Discovery save failed: " + e.Message);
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
                introCompleted = file.IntroCompleted,
                entries = new EntryDto[file.Entries.Count],
            };
            for (int i = 0; i < file.Entries.Count; i++)
            {
                var e = file.Entries[i];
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
                dto.entries[i] = new EntryDto
                {
                    id = e.Id, createdUtc = e.CreatedUtc, title = e.Title, observation = e.Observation,
                    workspace = ToDto(e.Workspace), samples = samples, sourceRefs = e.SourceRefs.ToArray(),
                };
            }
            return dto;
        }

        static ModelDto ToDto(ModelRecord model)
        {
            var dto = new ModelDto { atoms = new AtomDto[model.Atoms.Count], bonds = new BondDto[model.Bonds.Count] };
            for (int i = 0; i < dto.atoms.Length; i++)
            {
                var a = model.Atoms[i];
                dto.atoms[i] = new AtomDto { id = a.Id, element = a.Element.ToString(), x = a.X, y = a.Y, z = a.Z };
            }
            for (int i = 0; i < dto.bonds.Length; i++)
            {
                var b = model.Bonds[i];
                dto.bonds[i] = new BondDto { id = b.Id, a = b.A, b = b.B };
            }
            return dto;
        }

        static DiscoveryRecord FromDto(EntryDto e)
        {
            if (e == null) return null;
            var entry = new DiscoveryRecord
            {
                Id = e.id, CreatedUtc = e.createdUtc, Title = e.title, Observation = e.observation,
                Workspace = FromDto(e.workspace),
                SourceRefs = new List<string>(e.sourceRefs ?? new string[0]),
            };
            if (entry.Workspace == null) return null;
            foreach (var s in e.samples ?? new SampleDto[0])
            {
                if (s == null || !Enum.TryParse(s.station, out SampleStation station)) return null;
                var model = FromDto(s.model);
                if (model == null) return null;
                entry.Samples.Add(new SampleRecord
                {
                    Station = station, CompoundId = s.compoundId, ProfileId = s.profileId, ProfileVersion = s.profileVersion,
                    TemperatureK = s.temperatureK, PressurePa = s.pressurePa, Model = model,
                });
            }
            return entry;
        }

        static ModelRecord FromDto(ModelDto m)
        {
            if (m == null) return null;
            var model = new ModelRecord();
            foreach (var a in m.atoms ?? new AtomDto[0])
            {
                if (a == null || !Enum.TryParse(a.element, out Element element)) return null;
                model.Atoms.Add(new AtomRecord { Id = a.id, Element = element, X = a.x, Y = a.y, Z = a.z });
            }
            foreach (var b in m.bonds ?? new BondDto[0])
            {
                if (b == null) return null;
                model.Bonds.Add(new BondRecord { Id = b.id, A = b.a, B = b.b });
            }
            return model;
        }

#pragma warning disable 0649 // Assigned by JsonUtility.
        [Serializable] class HeaderDto { public int schemaVersion; }

        [Serializable] class FileDto
        {
            public int schemaVersion;
            public bool introCompleted;
            public EntryDto[] entries;
        }

        [Serializable] class EntryDto
        {
            public string id, createdUtc, title, observation;
            public ModelDto workspace;
            public SampleDto[] samples;
            public string[] sourceRefs;
        }

        [Serializable] class SampleDto
        {
            public string station, compoundId, profileId;
            public int profileVersion;
            public double temperatureK, pressurePa;
            public ModelDto model;
        }

        [Serializable] class ModelDto
        {
            public AtomDto[] atoms;
            public BondDto[] bonds;
        }

        [Serializable] class AtomDto { public string id, element; public double x, y, z; }
        [Serializable] class BondDto { public string id, a, b; }
#pragma warning restore 0649
    }
}
