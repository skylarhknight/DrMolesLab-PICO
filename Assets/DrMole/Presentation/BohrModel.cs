using System.Collections.Generic;
using DrMole.Application;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Presentation
{
    // Simplified, animated Bohr model: a packed nucleus and one flat orbit per electron shell, with the
    // electrons circling it. Shell counts come from the element's sourced configuration; the nucleus shows
    // at most MaxNucleons spheres in the real proton:neutron ratio.
    public sealed class BohrModel : MonoBehaviour
    {
        public const int MaxNucleons = 60;
        const float NucleonDiameter = 0.0055f;
        const float ElectronDiameter = 0.0035f;
        const float OuterRadius = 0.065f;
        const float RingWidth = 0.0004f;
        const int RingSegments = 64;
        const float Tilt = 22f;
        const float SpinDegreesPerSecond = 8f;
        const float InnerOrbitDegreesPerSecond = 70f;

        Material _proton, _neutron, _electron, _orbit;
        Transform _spin;
        Transform _content;
        readonly List<Transform> _shells = new List<Transform>();
        int _electrons;

        public int ShellCount => _shells.Count;
        public int ElectronCount => _electrons;
        public Transform Shell(int index) => _shells[index];

        public static BohrModel Create(LabTheme theme, Transform parent, Vector3 localPos)
        {
            var go = Shapes.Empty("Bohr Model", parent, localPos);
            var model = go.AddComponent<BohrModel>();
            // Copies are owned here, never changes to the shared theme or atom colors.
            model._proton = Tint(theme.atomO, "Proton red", new Color(0.78f, 0.1f, 0.12f));
            model._neutron = Tint(theme.atomH, "Neutron blue", new Color(0.16f, 0.3f, 0.9f));
            model._electron = Tint(theme.atomH, "Electron green", new Color(0.3f, 0.8f, 0.25f));
            model._orbit = Tint(theme.tether, "Orbit grey", new Color(0.75f, 0.78f, 0.82f, 0.8f));
            var tilt = Shapes.Empty("Tilt", go.transform).transform;
            tilt.localRotation = Quaternion.Euler(-Tilt, 0, 0);
            model._spin = Shapes.Empty("Spin", tilt).transform;
            return model;
        }

        static Material Tint(Material source, string name, Color color)
        {
            var mat = new Material(source) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        public void Show(ReferenceElement element)
        {
            if (_content != null) Destroy(_content.gameObject);
            _shells.Clear();
            _electrons = 0;
            _content = Shapes.Empty("Content " + element.Symbol, _spin).transform;

            float nucleusRadius = BuildNucleus(element.AtomicNumber, element.NeutronCount);
            var shells = element.Facts.Shells;
            float inner = nucleusRadius + 0.008f;
            float step = shells.Count > 1 ? (OuterRadius - inner) / (shells.Count - 1) : 0f;
            for (int k = 0; k < shells.Count; k++)
            {
                float radius = shells.Count > 1 ? inner + k * step : Mathf.Max(inner, OuterRadius * 0.6f);
                BuildShell(k, radius, shells[k]);
            }
        }

        // Nucleons fill a ball from the center out along a golden-angle spiral, so any count packs into a blob.
        float BuildNucleus(int protons, int neutrons)
        {
            int total = protons + neutrons;
            int shown = Mathf.Min(total, MaxNucleons);
            int shownProtons = Mathf.Clamp(Mathf.RoundToInt(shown * (float)protons / total), 1, shown);
            float radius = shown == 1 ? 0f : NucleonDiameter * 0.55f * Mathf.Pow(shown, 1f / 3f);
            var nucleus = Shapes.Empty("Nucleus", _content).transform;
            int placedProtons = 0;
            for (int i = 0; i < shown; i++)
            {
                float t = (i + 0.5f) / shown;
                float y = 1f - 2f * t;
                float ring = Mathf.Sqrt(1f - y * y);
                float angle = i * 2.39996323f;
                var dir = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
                var pos = dir * radius * Mathf.Pow((i * 7919 % shown + 0.5f) / shown, 1f / 3f);
                // Spread protons evenly through the sequence instead of clustering them.
                bool proton = Mathf.FloorToInt((i + 1f) * shownProtons / shown) > placedProtons;
                if (proton) placedProtons++;
                Sphere(proton ? "Proton" : "Neutron", nucleus, pos, NucleonDiameter, proton ? _proton : _neutron);
            }
            return radius + NucleonDiameter * 0.5f;
        }

        void BuildShell(int index, float radius, int electrons)
        {
            var shell = Shapes.Empty("Shell " + (index + 1), _content).transform;
            _shells.Add(shell);

            var ring = shell.gameObject.AddComponent<LineRenderer>();
            ring.sharedMaterial = _orbit;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = RingSegments;
            ring.widthMultiplier = RingWidth;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius));
            }

            // Offset each shell's start so the electrons do not line up across shells.
            float phase = index * 0.7f;
            for (int i = 0; i < electrons; i++)
            {
                float a = phase + i * Mathf.PI * 2f / electrons;
                Sphere("Electron", shell, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius), ElectronDiameter, _electron);
            }
            _electrons += electrons;
        }

        static void Sphere(string name, Transform parent, Vector3 pos, float diameter, Material material)
        {
            var go = Shapes.Primitive(PrimitiveType.Sphere, name, parent, pos, Vector3.one * diameter, material);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void Update()
        {
            if (LabMotion.Reduced) return;
            float dt = Time.deltaTime;
            _spin.Rotate(0, SpinDegreesPerSecond * dt, 0, Space.Self);
            // Outer shells circle more slowly, as in the planetary picture the model is drawn from.
            for (int k = 0; k < _shells.Count; k++)
                _shells[k].Rotate(0, InnerOrbitDegreesPerSecond / Mathf.Sqrt(k + 1) * dt, 0, Space.Self);
        }

        void OnDestroy()
        {
            Destroy(_proton);
            Destroy(_neutron);
            Destroy(_electron);
            Destroy(_orbit);
        }
    }
}
