using UnityEngine;

namespace DrMole.Presentation
{
    // F01 immersive VR laboratory: a quiet, cozy room drawn around the tracking-space origin (the floor), used when
    // the user chooses the virtual lab instead of passthrough. Purely cosmetic: no colliders, nothing interactive,
    // and the workspace, tools and bench are the same objects in both modes. Walls stand well outside arm's reach.
    public sealed class LabEnvironment : MonoBehaviour
    {
        public const float RoomHalfWidth = 3.2f;
        public const float WallHeight = 3f;
        // Opaque background behind the room in VR (MR clears to transparent for passthrough).
        public static readonly Color Background = new Color(0.16f, 0.18f, 0.22f, 1f);

        public static LabEnvironment Create(LabTheme theme, Transform trackingSpace)
        {
            var go = Shapes.Empty("Virtual Lab", trackingSpace);
            var env = go.AddComponent<LabEnvironment>();
            var t = go.transform;
            var floor = theme.Tint(theme.enamel, "VR Floor", new Color(0.36f, 0.30f, 0.26f));
            var wall = theme.Tint(theme.enamel, "VR Wall", new Color(0.78f, 0.80f, 0.74f));
            var trim = theme.Tint(theme.enamel, "VR Trim", new Color(0.30f, 0.42f, 0.46f));
            var wood = theme.Tint(theme.enamel, "VR Wood", new Color(0.55f, 0.40f, 0.27f));
            var glass = theme.Tint(theme.enamel, "VR Window", new Color(0.62f, 0.80f, 0.92f));
            float w = RoomHalfWidth * 2f;

            Shapes.Primitive(PrimitiveType.Cube, "Floor", t, new Vector3(0, -0.01f, 0), new Vector3(w, 0.02f, w), floor);
            Shapes.Primitive(PrimitiveType.Cube, "Rug", t, new Vector3(0, 0.002f, 0), new Vector3(2.4f, 0.004f, 1.8f), trim);
            Shapes.Primitive(PrimitiveType.Cube, "Ceiling", t, new Vector3(0, WallHeight, 0), new Vector3(w, 0.02f, w), wall);
            for (int i = 0; i < 4; i++)
            {
                var side = Shapes.Empty("Wall " + i, t).transform;
                side.localRotation = Quaternion.Euler(0, 90f * i, 0);
                Shapes.Primitive(PrimitiveType.Cube, "Panel", side, new Vector3(0, WallHeight / 2f, RoomHalfWidth), new Vector3(w, WallHeight, 0.04f), wall);
                Shapes.Primitive(PrimitiveType.Cube, "Skirting", side, new Vector3(0, 0.06f, RoomHalfWidth - 0.03f), new Vector3(w, 0.12f, 0.03f), trim);
                if (i % 2 == 0)
                {
                    // Two tall windows of soft sky, framed.
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Shapes.Primitive(PrimitiveType.Cube, "Window Frame", side, new Vector3(k * 1.3f, 1.6f, RoomHalfWidth - 0.03f), new Vector3(1.0f, 1.4f, 0.03f), trim);
                        Shapes.Primitive(PrimitiveType.Cube, "Window", side, new Vector3(k * 1.3f, 1.6f, RoomHalfWidth - 0.05f), new Vector3(0.88f, 1.28f, 0.02f), glass);
                    }
                }
                else
                {
                    // A shelf of flasks and jars along the side walls.
                    for (int level = 0; level < 3; level++)
                    {
                        float y = 0.9f + level * 0.45f;
                        Shapes.Primitive(PrimitiveType.Cube, "Shelf", side, new Vector3(0, y, RoomHalfWidth - 0.18f), new Vector3(2.4f, 0.03f, 0.3f), wood);
                        for (int j = 0; j < 6; j++)
                        {
                            var jar = theme.Tint(theme.enamel, "VR Jar " + ((j + level) % 4), Color.HSVToRGB(((j + level) % 4) / 4f * 0.8f + 0.05f, 0.35f, 0.85f));
                            Shapes.Primitive(j % 2 == 0 ? PrimitiveType.Cylinder : PrimitiveType.Sphere, "Jar", side,
                                new Vector3(-1.0f + j * 0.4f, y + 0.1f, RoomHalfWidth - 0.18f), new Vector3(0.12f, j % 2 == 0 ? 0.08f : 0.14f, 0.12f), jar);
                        }
                    }
                }
            }
            // A long lab counter behind the user's start position, far from the workspace.
            Shapes.Primitive(PrimitiveType.Cube, "Counter", t, new Vector3(0, 0.45f, RoomHalfWidth - 0.9f), new Vector3(2.6f, 0.9f, 0.6f), wood);
            Shapes.Primitive(PrimitiveType.Cube, "Counter Top", t, new Vector3(0, 0.915f, RoomHalfWidth - 0.9f), new Vector3(2.7f, 0.03f, 0.66f), trim);

            var light = Shapes.Empty("Room Light", t).AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.55f;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.shadows = LightShadows.None;
            light.transform.localRotation = Quaternion.Euler(55f, -30f, 0f);
            go.SetActive(false);
            return env;
        }
    }
}
