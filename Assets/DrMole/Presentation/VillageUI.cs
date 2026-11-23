using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // Opt-in presentation only. The original theme and Shapes factories remain intact for
    // Dr. Mole, his speech controls, and the workbench, which retain their authored appearance.
    public static class VillageUI
    {
        public static readonly Color Ink = new Color(65 / 255f, 79 / 255f, 56 / 255f);
        public static readonly Color MutedInk = new Color(.33f, .39f, .29f);
        internal const float DefaultCornerFraction = .22f;
        static readonly Dictionary<(Vector3 size, float cornerFraction), Mesh> Plates = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMeshes()
        {
            foreach (var mesh in Plates.Values)
                if (mesh != null) Object.Destroy(mesh);
            Plates.Clear();
        }

        static Material Matte(LabTheme theme, string name, Color color)
        {
            var material = theme.Tint(theme.enamel, "Village UI " + name, color);
            material.SetFloat("_Smoothness", .14f);
            material.SetFloat("_Metallic", 0f);
            return material;
        }

        public static Material Paper(LabTheme theme) => Matte(theme, "Paper", new Color(1f, 249 / 255f, 232 / 255f));
        public static Material Leaf(LabTheme theme) => Matte(theme, "Leaf", new Color(80 / 255f, 108 / 255f, 52 / 255f));
        public static Material Mint(LabTheme theme) => Matte(theme, "Mint", new Color(182 / 255f, 213 / 255f, 164 / 255f));
        public static Material Wood(LabTheme theme) => Matte(theme, "Wood", new Color(218 / 255f, 177 / 255f, 124 / 255f));

        public static PokeButton Button(string name, Transform parent, Vector3 localPos, Vector2 size, string text, LabTheme theme)
            => PokeButton.Create(name, parent, localPos, size, text, theme, villageStyle: true);

        public static TextMeshPro Label(string name, Transform parent, Vector3 localPos, string text,
            float fontSize = .25f, float width = .3f, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var label = Shapes.Label(name, parent, localPos, text, fontSize, width, align);
            label.color = Ink;
            return label;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos,
            Vector3 localScale, Material material, bool keepCollider = false)
        {
            var go = Shapes.Primitive(type, name, parent, localPos, localScale, material, keepCollider);
            if (type == PrimitiveType.Cube) Round(go, localScale);
            return go;
        }

        // Replace only the render mesh. The original box, local scale, poke plane and grab
        // collider stay exactly where the functional UI put them.
        public static void Round(GameObject go, Vector3 size, float cornerFraction = DefaultCornerFraction)
        {
            var key = (size, cornerFraction);
            if (!Plates.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = Plate(size, cornerFraction);
                Plates[key] = mesh;
            }
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            // These are close-range reading surfaces. Low-angle world-light shadows from
            // their own bevels/buttons otherwise streak across the text in the XR scene.
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal static Mesh Plate(Vector3 size, float cornerFraction = DefaultCornerFraction, int cornerSteps = 5, bool keepReadable = false)
        {
            int count = 4 * cornerSteps;
            float w = Mathf.Max(.001f, size.x), h = Mathf.Max(.001f, size.y);
            float radius = Mathf.Min(w, h) * cornerFraction;
            var vertices = new Vector3[count * 4 + 2];
            var indices = new List<int>(count * 24);
            for (int ring = 0; ring < 4; ring++)
            {
                float inset = ring == 0 || ring == 3 ? Mathf.Min(radius * .18f, .002f) : 0;
                float z = ring == 0 ? -.5f : ring == 1 ? -.27f : ring == 2 ? .27f : .5f;
                for (int corner = 0; corner < 4; corner++)
                for (int step = 0; step < cornerSteps; step++)
                {
                    float a = (corner * 90 + step * 90f / (cornerSteps - 1)) * Mathf.Deg2Rad;
                    float cx = (corner == 0 || corner == 3 ? 1 : -1) * (w * .5f - radius);
                    float cy = (corner < 2 ? 1 : -1) * (h * .5f - radius);
                    int v = ring * count + corner * cornerSteps + step;
                    vertices[v] = new Vector3((cx + Mathf.Cos(a) * (radius - inset)) / w,
                        (cy + Mathf.Sin(a) * (radius - inset)) / h, z);
                }
            }
            int front = count * 4, back = front + 1;
            vertices[front] = new Vector3(0, 0, -.5f);
            vertices[back] = new Vector3(0, 0, .5f);
            for (int i = 0; i < count; i++)
            {
                int n = (i + 1) % count;
                indices.Add(front); indices.Add(n); indices.Add(i);
                indices.Add(back); indices.Add(count * 3 + i); indices.Add(count * 3 + n);
                for (int ring = 0; ring < 3; ring++)
                {
                    int a = ring * count + i, b = ring * count + n, c = (ring + 1) * count + i, d = (ring + 1) * count + n;
                    indices.Add(a); indices.Add(b); indices.Add(c);
                    indices.Add(b); indices.Add(d); indices.Add(c);
                }
            }
            var mesh = new Mesh { name = "Village rounded ceramic plate" };
            mesh.vertices = vertices;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            // Keep the broad paper face planar. Averaging its fan vertices with the bevel
            // produces diagonal shading wedges across otherwise flat reading surfaces.
            var normals = mesh.normals;
            for (int i = 0; i < count; i++)
            {
                normals[i] = Vector3.back;
                normals[count * 3 + i] = Vector3.forward;
            }
            normals[front] = Vector3.back;
            normals[back] = Vector3.forward;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(!keepReadable);
            return mesh;
        }
    }
}
