using System;
using System.IO;
using System.Text;
using DrMole.Application;
using DrMole.Domain;
using UnityEngine;

namespace DrMole.Platform.Common
{
    // The auto-saved lab session as versioned JSON next to the discoveries (app-private storage). Same
    // atomic replace and last-known-good backup as FileDiscoveryStore; unchanged saves are skipped.
    public sealed class FileLabSessionStore : ILabSessionStore
    {
        const string FileName = "lab-session.json";

        readonly string _path;
        string _lastWritten;

        public FileLabSessionStore(string directory)
        {
            _path = Path.Combine(directory, FileName);
        }

        public static FileLabSessionStore Default() => new FileLabSessionStore(UnityEngine.Application.persistentDataPath);

        public bool Exists
        {
            get
            {
                try { return File.Exists(_path); }
                catch (Exception) { return false; }
            }
        }

        public StoreStatus Read(out LabSessionRecord session, out string detail)
        {
            session = null;
            detail = null;
            string text;
            try
            {
                if (!File.Exists(_path)) return StoreStatus.Missing;
                text = File.ReadAllText(_path, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                detail = e.Message;
                return StoreStatus.Failed;
            }

            SessionDto dto;
            try
            {
                dto = JsonUtility.FromJson<SessionDto>(text);
            }
            catch (ArgumentException e)
            {
                detail = e.Message;
                return StoreStatus.Corrupt;
            }
            if (dto == null || dto.schemaVersion < 1) return StoreStatus.Corrupt;
            if (dto.schemaVersion > LabSessionRecord.CurrentSchemaVersion || dto.ruleVersion > LocalStates.RuleVersion)
                return StoreStatus.NewerVersion;

            var experiment = FileDiscoveryStore.FromDto(dto.experiment, dto.schemaVersion < LabSessionRecord.FirstChargeSchema);
            if (experiment == null) return StoreStatus.Corrupt;
            session = new LabSessionRecord { SavedUtc = dto.savedUtc, Experiment = experiment };
            if (dto.schemaVersion >= 7)
            {
                session.Name = dto.labName;
                session.GuideCheckpoint = dto.guideCheckpoint;
            }
            if (dto.schemaVersion >= 5 && dto.bench != null)
            {
                if (!Finite(dto.bench.x) || !Finite(dto.bench.y) || !Finite(dto.bench.z) || !Finite(dto.bench.yaw)) return StoreStatus.Corrupt;
                session.Bench = new BenchRecord { On = dto.bench.on, Digital = dto.bench.digital, X = dto.bench.x, Y = dto.bench.y, Z = dto.bench.z, Yaw = dto.bench.yaw };
            }
            if (dto.schemaVersion >= 6 && !string.IsNullOrEmpty(dto.roomAnchor)) session.RoomAnchor = dto.roomAnchor;
            foreach (var t in dto.tools ?? new ToolDto[0])
            {
                if (t == null || string.IsNullOrEmpty(t.tool)) return StoreStatus.Corrupt;
                session.Tools.Add(new ToolPlacementRecord { Tool = t.tool, X = t.x, Y = t.y, Z = t.z, Yaw = t.yaw });
            }
            return StoreStatus.Ok;
        }

        public bool Write(LabSessionRecord session, out string detail)
        {
            detail = null;
            var dto = new SessionDto
            {
                schemaVersion = LabSessionRecord.CurrentSchemaVersion,
                ruleVersion = LocalStates.RuleVersion,
                savedUtc = session.SavedUtc,
                labName = session.Name,
                guideCheckpoint = session.GuideCheckpoint,
                experiment = FileDiscoveryStore.ToDto(session.Experiment),
                tools = new ToolDto[session.Tools.Count],
                bench = session.Bench == null ? new BenchDto() : new BenchDto
                {
                    on = session.Bench.On, digital = session.Bench.Digital, x = session.Bench.X, y = session.Bench.Y, z = session.Bench.Z, yaw = session.Bench.Yaw,
                },
                roomAnchor = session.RoomAnchor ?? "",
            };
            for (int i = 0; i < dto.tools.Length; i++)
            {
                var t = session.Tools[i];
                dto.tools[i] = new ToolDto { tool = t.Tool, x = t.X, y = t.Y, z = t.Z, yaw = t.Yaw };
            }
            // Compared without the timestamp so an idle lab is not rewritten every autosave.
            var stamp = dto.savedUtc;
            dto.savedUtc = null;
            var content = JsonUtility.ToJson(dto);
            if (content == _lastWritten && Exists) return true;
            dto.savedUtc = stamp;
            if (!FileDiscoveryStore.WriteAtomically(_path, JsonUtility.ToJson(dto, prettyPrint: true), out detail))
            {
                Debug.LogWarning("[DrMole] Lab session save failed: " + detail);
                return false;
            }
            _lastWritten = content;
            return true;
        }

#pragma warning disable 0649 // Assigned by JsonUtility.
        [Serializable] class SessionDto
        {
            public int schemaVersion;
            // Schema 3: LocalStates.RuleVersion (CHEM11).
            public int ruleVersion;
            public string savedUtc;
            public string labName;
            public string guideCheckpoint;
            public FileDiscoveryStore.EntryDto experiment;
            public ToolDto[] tools;
            // Schema 5 (F17).
            public BenchDto bench;
            // Schema 6 (F17): the headset's id for the lab's spot in the room; empty when none.
            public string roomAnchor;
        }

        [Serializable] class ToolDto { public string tool; public double x, y, z, yaw; }
        [Serializable] class BenchDto { public bool on, digital; public double x, y, z, yaw; }

        static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
#pragma warning restore 0649
    }
}
