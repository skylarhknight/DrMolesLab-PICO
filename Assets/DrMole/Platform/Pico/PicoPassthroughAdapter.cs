using DrMole.Application;
using ByteDance.PICO.XR;

namespace DrMole.Platform.Pico
{
    // PICO compositor video see-through. The SDK setter does not report success, so the result
    // stays Unknown rather than claiming passthrough is visible.
    public sealed class PicoPassthroughAdapter : IPassthroughAdapter
    {
        public CapabilityState Request(bool enabled)
        {
            PXR_Manager.EnableVideoSeeThrough = enabled;
            return new CapabilityState(Availability.Unknown, "Requested PICO video see-through; the SDK does not confirm state.");
        }
    }
}
