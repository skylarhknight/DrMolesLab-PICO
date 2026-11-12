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
        readonly Dictionary<string, Material> _reveals = new Dictionary<string, Material>();
        readonly Dictionary<string, Material> _tints = new Dictionary<string, Material>();
        Material _connection;
        Shader _moleculeShader;
        Mesh _atomMesh;

        // Shared by workspace atoms: a round silhouette without per-atom mesh allocations.
        public Mesh AtomMesh
        {
            get
            {
                if (_atomMesh != null) return _atomMesh;
                const int rings = 32, segments = 48;
                var vertices = new Vector3[(rings + 1) * (segments + 1)];
                var normals = new Vector3[vertices.Length];
                var indices = new int[rings * segments * 6];
                int index = 0;
                for (int y = 0; y <= rings; y++)
                {
                    float latitude = y * Mathf.PI / rings;
                    for (int x = 0; x <= segments; x++)
                    {
                        float longitude = x * 2f * Mathf.PI / segments;
                        int v = y * (segments + 1) + x;
                        normals[v] = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude),
                            Mathf.Sin(latitude) * Mathf.Sin(longitude));
                        vertices[v] = normals[v] * 0.5f;
                        if (y == rings || x == segments) continue;
                        int next = v + segments + 1;
                        indices[index++] = v; indices[index++] = v + 1; indices[index++] = next;
                        indices[index++] = next; indices[index++] = v + 1; indices[index++] = next + 1;
                    }
                }
                _atomMesh = new Mesh { name = "Smooth molecule sphere" };
                _atomMesh.vertices = vertices;
                _atomMesh.normals = normals;
                _atomMesh.triangles = indices;
                _atomMesh.RecalculateBounds();
                _atomMesh.UploadMeshData(true);
                return _atomMesh;
            }
        }

        // Resources keeps the shader in both players; no scene/material migration required.
        Material MoleculeMaterial(Material source, string label, Color color, float gloss)
        {
            if (_moleculeShader == null) _moleculeShader = Resources.Load<Shader>("MoleculeSurface");
            var material = new Material(source) { name = label };
            if (_moleculeShader != null) material.shader = _moleculeShader;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", gloss);
            return material;
        }

        public Material Connection => _connection != null ? _connection
            : (_connection = MoleculeMaterial(bond, "Sky blue connector", new Color(0.18f, 0.66f, 0.86f), 0.55f));

        // F06 overlay tints: drawn only through the Why Lens, like revealBond.
        public Material Reveal(string label, Color color)
        {
            if (!_reveals.TryGetValue(label, out var mat) || mat == null)
            {
                mat = new Material(revealBond != null ? revealBond : bond) { name = "Reveal " + label };
                mat.SetColor("_Color", color);
                mat.SetFloat("_Emission", 0.45f);
                _reveals[label] = mat;
            }
            return mat;
        }

        // A recolored copy of a theme material, cached by label (periodic-table category tiles).
        public Material Tint(Material source, string label, Color color)
        {
            if (!_tints.TryGetValue(label, out var mat) || mat == null)
            {
                mat = new Material(source) { name = label };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                _tints[label] = mat;
            }
            return mat;
        }

        public Material Atom(Element element)
        {
            if (!_variants.TryGetValue(element, out var mat) || mat == null)
            {
                var source = element == Element.H ? atomH : element == Element.O ? atomO : atomC;
                mat = MoleculeMaterial(source, "Polished " + element, AtomColor(element), 0.9f);
                _variants[element] = mat;
            }
            return mat;
        }

        // CPK-style colors, paired with floating labels and symbols on grasped atoms.
        public static Color AtomColor(Element element)
        {
            switch (element)
            {
                case Element.H: return new Color(0.78f, 0.84f, 0.9f);
                case Element.C: return new Color(0.19f, 0.23f, 0.29f);
                case Element.O: return new Color(1f, 0.025f, 0.08f);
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
                // Jmol CPK colors (jmol_constants.js) for the rest of the table; Jmol lists none past Mt.
                case Element.He: return new Color(0.851f, 1f, 1f);
                case Element.Be: return new Color(0.761f, 1f, 0f);
                case Element.Ne: return new Color(0.702f, 0.89f, 0.961f);
                case Element.Ar: return new Color(0.502f, 0.82f, 0.89f);
                case Element.Ca: return new Color(0.239f, 1f, 0f);
                case Element.Sc: return new Color(0.902f, 0.902f, 0.902f);
                case Element.Ti: return new Color(0.749f, 0.761f, 0.78f);
                case Element.V: return new Color(0.651f, 0.651f, 0.671f);
                case Element.Cr: return new Color(0.541f, 0.6f, 0.78f);
                case Element.Mn: return new Color(0.612f, 0.478f, 0.78f);
                case Element.Fe: return new Color(0.878f, 0.4f, 0.2f);
                case Element.Co: return new Color(0.941f, 0.565f, 0.627f);
                case Element.Ni: return new Color(0.314f, 0.816f, 0.314f);
                case Element.Cu: return new Color(0.784f, 0.502f, 0.2f);
                case Element.Zn: return new Color(0.49f, 0.502f, 0.69f);
                case Element.Ga: return new Color(0.761f, 0.561f, 0.561f);
                case Element.Kr: return new Color(0.361f, 0.722f, 0.82f);
                case Element.Rb: return new Color(0.439f, 0.18f, 0.69f);
                case Element.Sr: return new Color(0f, 1f, 0f);
                case Element.Y: return new Color(0.58f, 1f, 1f);
                case Element.Zr: return new Color(0.58f, 0.878f, 0.878f);
                case Element.Nb: return new Color(0.451f, 0.761f, 0.788f);
                case Element.Mo: return new Color(0.329f, 0.71f, 0.71f);
                case Element.Tc: return new Color(0.231f, 0.62f, 0.62f);
                case Element.Ru: return new Color(0.141f, 0.561f, 0.561f);
                case Element.Rh: return new Color(0.0392f, 0.49f, 0.549f);
                case Element.Pd: return new Color(0f, 0.412f, 0.522f);
                case Element.Ag: return new Color(0.753f, 0.753f, 0.753f);
                case Element.Cd: return new Color(1f, 0.851f, 0.561f);
                case Element.In: return new Color(0.651f, 0.459f, 0.451f);
                case Element.Sn: return new Color(0.4f, 0.502f, 0.502f);
                case Element.Sb: return new Color(0.62f, 0.388f, 0.71f);
                case Element.Xe: return new Color(0.259f, 0.62f, 0.69f);
                case Element.Cs: return new Color(0.341f, 0.0902f, 0.561f);
                case Element.Ba: return new Color(0f, 0.788f, 0f);
                case Element.La: return new Color(0.439f, 0.831f, 1f);
                case Element.Ce: return new Color(1f, 1f, 0.78f);
                case Element.Pr: return new Color(0.851f, 1f, 0.78f);
                case Element.Nd: return new Color(0.78f, 1f, 0.78f);
                case Element.Pm: return new Color(0.639f, 1f, 0.78f);
                case Element.Sm: return new Color(0.561f, 1f, 0.78f);
                case Element.Eu: return new Color(0.38f, 1f, 0.78f);
                case Element.Gd: return new Color(0.271f, 1f, 0.78f);
                case Element.Tb: return new Color(0.188f, 1f, 0.78f);
                case Element.Dy: return new Color(0.122f, 1f, 0.78f);
                case Element.Ho: return new Color(0f, 1f, 0.612f);
                case Element.Er: return new Color(0f, 0.902f, 0.459f);
                case Element.Tm: return new Color(0f, 0.831f, 0.322f);
                case Element.Yb: return new Color(0f, 0.749f, 0.22f);
                case Element.Lu: return new Color(0f, 0.671f, 0.141f);
                case Element.Hf: return new Color(0.302f, 0.761f, 1f);
                case Element.Ta: return new Color(0.302f, 0.651f, 1f);
                case Element.W: return new Color(0.129f, 0.58f, 0.839f);
                case Element.Re: return new Color(0.149f, 0.49f, 0.671f);
                case Element.Os: return new Color(0.149f, 0.4f, 0.588f);
                case Element.Ir: return new Color(0.0902f, 0.329f, 0.529f);
                case Element.Pt: return new Color(0.816f, 0.816f, 0.878f);
                case Element.Au: return new Color(1f, 0.82f, 0.137f);
                case Element.Hg: return new Color(0.722f, 0.722f, 0.816f);
                case Element.Tl: return new Color(0.651f, 0.329f, 0.302f);
                case Element.Pb: return new Color(0.341f, 0.349f, 0.38f);
                case Element.Bi: return new Color(0.62f, 0.31f, 0.71f);
                case Element.Po: return new Color(0.671f, 0.361f, 0f);
                case Element.At: return new Color(0.459f, 0.31f, 0.271f);
                case Element.Rn: return new Color(0.259f, 0.51f, 0.588f);
                case Element.Fr: return new Color(0.259f, 0f, 0.4f);
                case Element.Ra: return new Color(0f, 0.49f, 0f);
                case Element.Ac: return new Color(0.439f, 0.671f, 0.98f);
                case Element.Th: return new Color(0f, 0.729f, 1f);
                case Element.Pa: return new Color(0f, 0.631f, 1f);
                case Element.U: return new Color(0f, 0.561f, 1f);
                case Element.Np: return new Color(0f, 0.502f, 1f);
                case Element.Pu: return new Color(0f, 0.42f, 1f);
                case Element.Am: return new Color(0.329f, 0.361f, 0.949f);
                case Element.Cm: return new Color(0.471f, 0.361f, 0.89f);
                case Element.Bk: return new Color(0.541f, 0.31f, 0.89f);
                case Element.Cf: return new Color(0.631f, 0.212f, 0.831f);
                case Element.Es: return new Color(0.702f, 0.122f, 0.831f);
                case Element.Fm: return new Color(0.702f, 0.122f, 0.729f);
                case Element.Md: return new Color(0.702f, 0.051f, 0.651f);
                case Element.No: return new Color(0.741f, 0.051f, 0.529f);
                case Element.Lr: return new Color(0.78f, 0f, 0.4f);
                case Element.Rf: return new Color(0.8f, 0f, 0.349f);
                case Element.Db: return new Color(0.82f, 0f, 0.31f);
                case Element.Sg: return new Color(0.851f, 0f, 0.271f);
                case Element.Bh: return new Color(0.878f, 0f, 0.22f);
                case Element.Hs: return new Color(0.902f, 0f, 0.18f);
                case Element.Mt: return new Color(0.922f, 0f, 0.149f);
                default: return new Color(0.62f, 0.62f, 0.66f);
            }
        }

        // Dark symbol text on light atoms, white on dark ones.
        public static Color SymbolColor(Element element)
        {
            var c = AtomColor(element);
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b > 0.5f ? new Color(0.1f, 0.1f, 0.12f) : Color.white;
        }

        void OnDisable()
        {
            foreach (var material in _variants.Values)
                if (material != null) { if (UnityEngine.Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
            _variants.Clear();
            foreach (var material in _reveals.Values)
                if (material != null) { if (UnityEngine.Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
            _reveals.Clear();
            if (_connection != null) { if (UnityEngine.Application.isPlaying) Destroy(_connection); else DestroyImmediate(_connection); }
            _connection = null;
            if (_atomMesh != null) { if (UnityEngine.Application.isPlaying) Destroy(_atomMesh); else DestroyImmediate(_atomMesh); }
            _atomMesh = null;
        }
    }

    // Display scale and sizes (meters). Ball-and-stick sizes are illustrative, not to scale.
    public static class LabMetrics
    {
        // Extra spacing exposes the connectors without enlarging the atom spheres.
        public const float MetersPerAngstrom = 0.135f;
        public const float JoinRadius = 0.17f;
        public const float BondRadius = 0.0035f;
        public const float DetachPullDistance = 0.06f;
        public const float DetachCancelDistance = 0.03f;
        // Pulled this far past the bond's rest, the red bond breaks without waiting for the release.
        public const float DetachSnapDistance = 0.12f;
        public const float DispenseDistance = 0.08f;

        // Larger for period 3 and beyond, as a qualitative size cue.
        public static float AtomRadius(Element element)
        {
            switch (element)
            {
                case Element.H: return 0.017f;
                case Element.C:
                case Element.O:
                case Element.N:
                case Element.F:
                case Element.B:
                case Element.Li: return 0.032f;
                case Element.K: return 0.042f;
            }
            // Whole table: the same qualitative steps by period, with the heavier alkali and alkaline-earth metals largest.
            int period = ElementData.Period(element), group = ElementData.Group(element);
            if (period == 1) return 0.02f;
            if (period == 2) return 0.032f;
            if (period >= 4 && (group == 1 || group == 2)) return 0.042f;
            return 0.037f;
        }
    }
}
