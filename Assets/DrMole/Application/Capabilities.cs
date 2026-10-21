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
