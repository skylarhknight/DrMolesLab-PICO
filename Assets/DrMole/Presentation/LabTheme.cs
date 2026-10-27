using System.Collections.Generic;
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

        readonly Dictionary<Element, Material> _variants = new Dictionary<Element, Material>();

        public Material Atom(Element element)
        {
            switch (element)
            {
                case Element.H: return atomH;
                case Element.C: return atomC;
                case Element.O: return atomO;
            }
            // CHEM06 elements reuse the carbon material (its shader is already in builds) with their own color.
            if (!_variants.TryGetValue(element, out var mat) || mat == null)
            {
                mat = new Material(atomC) { name = "Atom" + element };
                mat.SetColor("_BaseColor", AtomColor(element));
                _variants[element] = mat;
            }
            return mat;
        }

        // CPK-style colors; every atom also shows its symbol, so color is never the only cue.
        public static Color AtomColor(Element element)
        {
            switch (element)
            {
                case Element.H: return new Color(0.95f, 0.95f, 0.93f);
                case Element.C: return new Color(0.18f, 0.18f, 0.2f);
                case Element.O: return new Color(0.85f, 0.16f, 0.14f);
                case Element.N: return new Color(0.19f, 0.31f, 0.97f);
                case Element.F: return new Color(0.56f, 0.88f, 0.31f);
                case Element.Si: return new Color(0.94f, 0.78f, 0.63f);
                case Element.P: return new Color(1f, 0.5f, 0f);
                case Element.S: return new Color(1f, 0.9f, 0.19f);
                case Element.Cl: return new Color(0.12f, 0.75f, 0.12f);
                case Element.Se: return new Color(0.8f, 0.55f, 0.1f);
                case Element.Br: return new Color(0.65f, 0.16f, 0.16f);
                case Element.I: return new Color(0.58f, 0f, 0.58f);
                case Element.B: return new Color(1f, 0.71f, 0.71f);
                // Jmol CPK colors for the CHEM07/CHEM08 additions.
                case Element.Ge: return new Color(0.4f, 0.56f, 0.56f);
                case Element.As: return new Color(0.74f, 0.5f, 0.89f);
                case Element.Te: return new Color(0.83f, 0.48f, 0f);
                case Element.Li: return new Color(0.8f, 0.5f, 1f);
                case Element.Na: return new Color(0.67f, 0.36f, 0.95f);
                case Element.K: return new Color(0.56f, 0.25f, 0.83f);
                case Element.Mg: return new Color(0.54f, 1f, 0f);
                case Element.Al: return new Color(0.75f, 0.65f, 0.65f);
                default: return Color.magenta;
            }
        }

        // Dark symbol text on light atoms, white on dark ones.
        public static Color SymbolColor(Element element)
        {
            var c = AtomColor(element);
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b > 0.5f ? new Color(0.1f, 0.1f, 0.12f) : Color.white;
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

        // Larger for period 3 and beyond, as a qualitative size cue.
        public static float AtomRadius(Element element)
        {
            switch (element)
            {
                case Element.H: return 0.022f;
                case Element.C:
                case Element.O:
                case Element.N:
                case Element.F:
                case Element.B:
                case Element.Li: return 0.032f;
                case Element.K: return 0.042f;
                default: return 0.037f;
            }
        }
    }
}
