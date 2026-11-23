using System.Collections.Generic;

namespace DrMole.Application
{
    // Where a tool was in the lab: meters and yaw (degrees) relative to the workspace frame.
    public sealed class ToolPlacementRecord
    {
        public string Tool;
        public double X, Y, Z, Yaw;
    }

    // The auto-saved lab that Load Lab resumes (docs/CONTRACTS <persistence_v1>): the experiment in the
    // same shape as a discovery (validated the same way) plus which tools were out and where.
    public sealed class LabSessionRecord
    {
        // 2: bond orders in the saved workspace (same change as DiscoveryFile schema 2).
        // 3: explicit charges, bond kinds and rule version (same change as DiscoveryFile schema 4).
        // 4: specified stereo (same change as DiscoveryFile schema 5).
        // 5: the workbench (F17). Schema 1-4 sessions have none: the bench follows the Workbench setting.
        // 6: the room anchor (F17). Schema 1-5 sessions have none: the lab opens in front of the user.
        // 7: the lab's display name and optional tutorial checkpoint. Earlier labs resume in Sandbox.
        public const int CurrentSchemaVersion = 7;
        public const int FirstChargeSchema = 3;
        public const string ExperimentId = "session";
        public const int MaxNameLength = 24;

        public string Name;
        public string GuideCheckpoint;
        public string SavedUtc;
        public DiscoveryRecord Experiment = new DiscoveryRecord { Id = ExperimentId };
        public List<ToolPlacementRecord> Tools = new List<ToolPlacementRecord>();
        // Null when the session predates schema 5.
        public BenchRecord Bench;
        // The headset's id for a spatial anchor at the lab's spot in the room (frame pose without the work height
        // setting); null when none was kept. Only the headset can resolve it, and only in the same room.
        public string RoomAnchor;
    }

    // The workbench as it was: off, on a detected table (found again by a new search, since the room may have
    // changed) or digital at a frame-relative pose (meters, yaw degrees).
    public sealed class BenchRecord
    {
        public bool On;
        public bool Digital;
        public double X, Y, Z, Yaw;
    }

    // StorageAdapter for the lab session: one slot, replaced atomically on every save.
    public interface ILabSessionStore
    {
        bool Exists { get; }
        StoreStatus Read(out LabSessionRecord session, out string detail);
        bool Write(LabSessionRecord session, out string detail);
    }
}
