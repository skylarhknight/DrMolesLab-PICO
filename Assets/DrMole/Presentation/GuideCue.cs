using System.Collections.Generic;
using DrMole.Application;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09 contextual demonstration: marks the station the current step needs with a pulsing ring and a
    // bobbing "Here" marker (shape and text, not color alone), and during TakeAtom shows a ghost atom
    // travelling from the periodic table's H tile to the cradle ("Dr. Mole demonstrates taking one atom").
    // Steps done from the palm menu point at the menu hand instead of a station.
    public sealed class GuideCue : MonoBehaviour
    {
        const float DemoSeconds = 2.4f;

        LabContext _ctx;
        Transform _bench;
        readonly Dictionary<GuideStep, string> _targets = new Dictionary<GuideStep, string>
        {
            [GuideStep.TakeAtom] = "Periodic Table",
            [GuideStep.BuildWater] = "Construction Cradle",
            [GuideStep.MakeSample] = "Matter Maker",
            [GuideStep.ChangeTemperature] = "Dial Mount",
            [GuideStep.InspectLens] = "Lens Dock",
            [GuideStep.Compare] = "Comparison Stand",
            [GuideStep.SaveDiscovery] = "Discovery Cabinet",
        };
        Transform _target;
        Transform _ring;
        Transform _marker;
        Transform _ghost;
        Transform _cabinet;
        Transform _cradle;
        HandMenu _menu;
        TextMeshPro _label;
        bool _menuStep;

        public static GuideCue Create(LabContext ctx, Transform bench, HandMenu menu)
        {
            var go = Shapes.Empty("Guide Cue", ctx.LabRoot);
            var cue = go.AddComponent<GuideCue>();
            cue._ctx = ctx;
            cue._bench = bench;
            cue._menu = menu;
            cue._ring = Shapes.Primitive(PrimitiveType.Cylinder, "Ring", go.transform, Vector3.zero, new Vector3(0.12f, 0.001f, 0.12f), ctx.Theme.hover).transform;
            cue._marker = Shapes.Empty("Marker", go.transform).transform;
            Shapes.Primitive(PrimitiveType.Cube, "Pointer", cue._marker, Vector3.zero, Vector3.one * 0.014f, ctx.Theme.hover)
                .transform.localRotation = Quaternion.Euler(45f, 0, 45f);
            cue._label = Shapes.Label("Here", cue._marker, new Vector3(0, 0.025f, 0), "<b>Here</b>", 0.09f, 0.12f);
            cue._label.alignment = TextAlignmentOptions.Center;
            cue._ghost = Shapes.Primitive(PrimitiveType.Sphere, "Ghost Atom", go.transform, Vector3.zero,
                Vector3.one * LabMetrics.AtomRadius(DrMole.Domain.Element.H) * 2f, ctx.Theme.ghostBond).transform;
            cue._cabinet = FindDeep(bench, "Tile H");
            cue._cradle = bench.Find("Construction Cradle");

            ctx.Guide.GuidanceStepChanged += cue.Show;
            cue.Show(ctx.Guide.Step);
            return cue;
        }

        void OnDestroy()
        {
            if (_ctx != null) _ctx.Guide.GuidanceStepChanged -= Show;
        }

        void Show(GuideStep step)
        {
            _target = _targets.TryGetValue(step, out var name) ? FindDeep(_bench, name) : null;
            _menuStep = step == GuideStep.Compare || step == GuideStep.SaveDiscovery;
            bool on = _target != null;
            _ring.gameObject.SetActive(on);
            _marker.gameObject.SetActive(on);
            _ghost.gameObject.SetActive(step == GuideStep.TakeAtom && _cabinet != null && _cradle != null);
        }

        void LateUpdate()
        {
            float t = Time.time;
            var palm = Vector3.zero;
            bool atHand = _menuStep && !_menu.IsOpen && HandPoses.TryGetPalm(!_menu.LeftHanded, out palm, out _);
            _label.text = atHand ? "<b>Turn palm up</b>" : "<b>Here</b>";
            if (atHand)
            {
                _ring.gameObject.SetActive(false);
                _marker.gameObject.SetActive(true);
                _marker.position = palm + Vector3.up * (0.1f + 0.01f * Mathf.Sin(t * 3f));
                Face(_marker);
            }
            else if (_target != null)
            {
                _ring.gameObject.SetActive(true);
                _marker.gameObject.SetActive(true);
                float pulse = 1f + 0.12f * Mathf.Sin(t * 4f);
                _ring.SetPositionAndRotation(_target.position + _bench.up * 0.003f, _bench.rotation);
                _ring.localScale = new Vector3(0.14f * pulse, 0.001f, 0.14f * pulse);
                _marker.position = _target.position + _bench.up * (0.17f + 0.01f * Mathf.Sin(t * 3f));
                Face(_marker);
            }
            else if (_marker.gameObject.activeSelf)
            {
                _ring.gameObject.SetActive(false);
                _marker.gameObject.SetActive(false);
            }
            if (_ghost.gameObject.activeSelf)
            {
                // Lift off the H tile, travel to the cradle, then restart; illustrative only.
                float k = Mathf.Repeat(t, DemoSeconds) / DemoSeconds;
                var from = _cabinet.position + _bench.up * 0.06f;
                var to = _cradle.position;
                _ghost.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, k)) + _bench.up * (0.06f * Mathf.Sin(k * Mathf.PI));
            }
        }

        static void Face(Transform marker)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var away = marker.position - cam.transform.position;
            away.y = 0;
            if (away.sqrMagnitude > 1e-4f) marker.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
