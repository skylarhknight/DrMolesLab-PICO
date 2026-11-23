using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace DrMole.Presentation
{
    // F15 alternate input: which input the user is holding right now, so instructions name the gesture that works.
    // Hands remain the primary path; XRI's modality manager reports MotionController while controllers are tracked.
    public static class LabInput
    {
        // Test hook: forces the reported input (null follows the XR rig).
        public static bool? ControllersOverride;

        public static bool UsingControllers => ControllersOverride
            ?? XRInputModalityManager.currentInputMode.Value == XRInputModalityManager.InputMode.MotionController;

        // The hands wording, or the controller wording while controllers are in use.
        public static string Pick(string hands, string controllers) => UsingControllers ? controllers : hands;
    }
}
