namespace DrMole.Presentation
{
    // F15 reduced motion: cosmetic easing, bobbing and particle speed shrink or stop. Chemistry, geometry results
    // and feedback are unchanged (EXPERIENCE <chemistry_feedback>).
    public static class LabMotion
    {
        public static bool Reduced { get; set; }

        // Multiplier for decorative oscillation (bobbing, pulsing): none when reduced.
        public static float Bob => Reduced ? 0f : 1f;
    }
}
