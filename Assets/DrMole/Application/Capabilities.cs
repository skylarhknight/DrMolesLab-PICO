namespace DrMole.Application
{
    public enum Availability { Unknown, Available, Unavailable, Denied, NotReady }

    public readonly struct CapabilityState
    {
        public readonly Availability Availability;
        public readonly string Reason;

        public CapabilityState(Availability availability, string reason = null)
        {
            Availability = availability;
            Reason = reason;
        }

        public bool IsAvailable => Availability == Availability.Available;
    }

    // Requests compositor passthrough and reports what actually happened. Never returns camera frames.
    public interface IPassthroughAdapter
    {
        CapabilityState Request(bool enabled);
    }

    // F17 depth occlusion: real things in front of a model hide it, where the headset reports environment depth.
    // Requested on in mixed reality only; State reports what actually happened (NotReady until depth arrives).
    public interface IDepthOcclusion
    {
        CapabilityState Request(bool enabled);
        CapabilityState State { get; }
    }

    // A pose in the headset's world space (meters, yaw in degrees about the vertical).
    public readonly struct RoomPose
    {
        public readonly double X, Y, Z, Yaw;
        public RoomPose(double x, double y, double z, double yaw) { X = x; Y = y; Z = z; Yaw = yaw; }
    }

    // F17 room anchors: the lab's place in the room, kept by the headset across launches. Results arrive on the
    // main thread. Find reports null when the anchor is not in this room (moved house, map reset, forgotten).
    public interface IRoomAnchors
    {
        CapabilityState State { get; }
        // Places and persists a new anchor; done(id, null) or done(null, reason).
        void Save(RoomPose pose, System.Action<string, string> done);
        // done(pose, null) when found and located, or done(null, reason).
        void Find(string id, System.Action<RoomPose?, string> done);
        // Erases the persisted anchor; done(true) once it is gone or was already unknown.
        void Forget(string id, System.Action<bool> done);
    }

    // Hand tracking status. Times use one monotonic clock owned by the adapter.
    public interface ITrackingMonitor
    {
        double Now { get; }
        CapabilityState Hands { get; }
        // True if any hand lost tracking at or after `time`. Release after loss must cancel, never commit.
        bool LostSince(double time);
        event System.Action TrackingLost;
    }
}
