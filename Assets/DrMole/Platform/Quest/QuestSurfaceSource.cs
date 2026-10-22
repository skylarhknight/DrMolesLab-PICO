using System.Collections.Generic;
using DrMole.Application;

namespace DrMole.Platform.Quest
{
    // Quest scene/plane queries are not integrated in this slice, so Quest always uses the digital bench.
    public sealed class QuestSurfaceSource : ISurfaceSource
    {
        static readonly SurfacePlane[] None = new SurfacePlane[0];

        public CapabilityState State { get; } =
            new CapabilityState(Availability.Unavailable, "Surface detection is not supported in this build.");

        public IReadOnlyList<SurfacePlane> Planes => None;
        public int SpaceRevision => 0;

        public void Start() { }
        public void Stop() { }
    }
}
