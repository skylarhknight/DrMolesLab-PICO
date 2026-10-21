using DrMole.Domain;
using UnityEngine;

namespace DrMole.Presentation
{
    // Material references for procedurally built lab objects. Assets are created by
    // DrMole/Setup Lab Scene so their shaders are included in player builds.
    [CreateAssetMenu(menuName = "DrMole/Lab Theme")]
    public sealed class LabTheme : ScriptableObject
    {
        [Header("Atoms and bonds")]
        public Material atomH;
        public Material atomC;
        public Material atomO;
        public Material bond;
        public Material ghostBond;
        public Material detachHighlight;
        public Material hover;

        [Header("Furniture")]
        public Material bench;
        public Material trim;
        public Material enamel;
        public Material button;
        public Material glass;
        public Material liquid;

        [Header("Why Lens")]
        public Material lensMask;
        public Material revealO;
        public Material revealH;
        public Material revealBond;
        public Material revealHighlight;
        public Material tether;

        public Material Atom(Element element)
        {
            switch (element)
            {
                case Element.H: return atomH;
                case Element.C: return atomC;
                default: return atomO;
            }
        }
    }

    // Display scale and sizes (meters). Ball-and-stick sizes are illustrative, not to scale.
    public static class LabMetrics
    {
        public const float MetersPerAngstrom = 0.065f;
        public const float DefaultBondLength = 0.06f;
        public const float JoinRadius = 0.085f;
        public const float DetachPullDistance = 0.06f;
        public const float DetachCancelDistance = 0.03f;
        public const float DispenseDistance = 0.08f;

        public static float AtomRadius(Element element) => element == Element.H ? 0.022f : 0.032f;
    }
}
