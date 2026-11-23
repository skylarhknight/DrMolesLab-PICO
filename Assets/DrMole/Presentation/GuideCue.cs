using System.Collections.Generic;
using DrMole.Application;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09 contextual demonstration: marks the station the current step needs with a pulsing ring and a
    // bobbing "Here" marker (shape and text, not color alone), and during TakeAtom shows a ghost atom
    // travelling from the periodic table's H tile to the cradle ("Dr. Mole demonstrates taking one atom").
    // Steps done from the hand menu point briefly at the menu hand instead of a station: the reminder shows for a
    // few seconds when the step begins, never while that hand is busy, and ends once the menu opens. While an
    // F10 experiment runs, its current objective chooses the station instead of the intro step.
    public sealed partial class GuideCue : MonoBehaviour
    {
        const float DemoSeconds = 2.4f;
        const float HandCueSeconds = 4f;

        LabContext _ctx;
        GuideStep _step;
        bool _demonstrating;
        float _nextResolve;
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
        readonly Dictionary<ObjectiveKind, string> _objectiveTargets = new Dictionary<ObjectiveKind, string>
        {
            [ObjectiveKind.Build] = "Construction Cradle",
            [ObjectiveKind.Sample] = "Matter Maker",
            [ObjectiveKind.Compare] = "Comparison Stand",
            [ObjectiveKind.Lens] = "Lens Dock",
            [ObjectiveKind.Save] = "Discovery Cabinet",
            [ObjectiveKind.React] = "Reaction Station",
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
        string _handCueKey;
        float _handCueUntil = -1f;

        public static GuideCue Create(LabContext ctx, HandMenu menu)
        {
            var go = Shapes.Empty("Guide Cue", ctx.LabRoot);
            var cue = go.AddComponent<GuideCue>();
            cue._ctx = ctx;
            cue._menu = menu;
            cue._ring = Shapes.Primitive(PrimitiveType.Cylinder, "Ring", go.transform, Vector3.zero, new Vector3(0.12f, 0.001f, 0.12f), ctx.Theme.hover).transform;
            cue._marker = Shapes.Empty("Marker", go.transform).transform;
            Shapes.Primitive(PrimitiveType.Cube, "Pointer", cue._marker, Vector3.zero, Vector3.one * 0.014f, ctx.Theme.hover)
                .transform.localRotation = Quaternion.Euler(45f, 0, 45f);
            cue._label = Shapes.Label("Here", cue._marker, new Vector3(0, 0.025f, 0), "<b>Here</b>", 0.09f, 0.12f);
            cue._label.alignment = TextAlignmentOptions.Center;
            cue._ghost = Shapes.Primitive(PrimitiveType.Sphere, "Ghost Atom", go.transform, Vector3.zero,
                Vector3.one * LabMetrics.AtomRadius(DrMole.Domain.Element.H) * 2f, ctx.Theme.ghostBond).transform;
            cue.BuildTutorialCues();
            ctx.Guide.GuidanceStepChanged += cue.Show;
            if (ctx.Experiments != null) ctx.Experiments.Changed += cue.OnExperimentChanged;
            if (ctx.Hints != null) ctx.Hints.Changed += cue.OnExperimentChanged;
            cue.Show(ctx.Guide.Step);
            return cue;
        }

        void OnDestroy()
        {
            if (_ctx == null) return;
            _ctx.Guide.GuidanceStepChanged -= Show;
            if (_ctx.Experiments != null) _ctx.Experiments.Changed -= OnExperimentChanged;
            if (_ctx.Hints != null) _ctx.Hints.Changed -= OnExperimentChanged;
        }

        public void Demonstrate(GuideStep step)
        {
            _demonstrating = true;
            _step = step;
            _modelRefreshFrame = Time.frameCount + 1;
            Resolve();
        }

        public void StopDemonstration()
        {
            _demonstrating = false;
            Show(_ctx.Guide.Step);
        }

        void Show(GuideStep step)
        {
            _demonstrating = false;
            _step = step;
            _modelRefreshFrame = Time.frameCount + 1;
            Resolve();
        }

        void OnExperimentChanged() => Resolve();

        ExperimentObjective Objective => _ctx.Experiments != null && _ctx.Experiments.IsRunning ? _ctx.Experiments.Objective : null;

        string TargetName()
        {
            var objective = Objective;
            if (objective != null) return _objectiveTargets.TryGetValue(objective.Kind, out var station) ? station : null;
            var hint = SandboxHint;
            if (hint != null) return SandboxHelp.Target(hint.Value);
            return _targets.TryGetValue(_step, out var name) ? name : null;
        }

        // Tools come and go (toolkit, guide spawning), so targets are looked up again while missing.
        void Resolve()
        {
            HideTutorialCues();
            if (_demonstrating || _ctx.Guide.IsTutorial) return;
            var objective = Objective;
            _menuStep = objective != null
                ? objective.Kind == ObjectiveKind.Compare || objective.Kind == ObjectiveKind.Save
                : _step == GuideStep.Compare || _step == GuideStep.SaveDiscovery || SandboxHint == HintSkill.Undo;
            // Each new menu step earns one short reminder at the hand; re-resolving the same step does not.
            string key = _menuStep ? (objective != null ? "objective " + objective.Id : _step + " " + SandboxHint) : null;
            if (key != _handCueKey)
            {
                _handCueKey = key;
                _handCueUntil = key != null ? Time.unscaledTime + HandCueSeconds : -1f;
            }
            var name = TargetName();
            _target = name != null ? FindOut(name) : null;
            if (_cabinet == null || !_cabinet.gameObject.activeInHierarchy) _cabinet = FindOut("Tile H");
            if (_cradle == null || !_cradle.gameObject.activeInHierarchy) _cradle = FindOut("Construction Cradle");
            bool on = _target != null;
            _ring.gameObject.SetActive(on && !DemoTakeAtom);
            _marker.gameObject.SetActive(on);
            _ghost.gameObject.SetActive(DemoTakeAtom && _cabinet != null && _cradle != null);
        }

        Transform FindOut(string name)
        {
            var found = FindDeep(_ctx.LabRoot, name);
            return found != null && found.gameObject.activeInHierarchy ? found : null;
        }

        static bool TryControllerCue(bool left, out Vector3 position)
        {
            position = default;
            if (!HandPoses.TryGetController(left, out var pose)) return false;
            position = pose.position;
            return true;
        }

        void LateUpdate()
        {
            if (_demonstrating || _ctx.Guide.IsTutorial)
            {
                DrawTutorial();
                return;
            }
            bool missing = (_target == null && TargetName() != null) || (_target != null && !_target.gameObject.activeInHierarchy)
                           || (DemoTakeAtom && !_ghost.gameObject.activeSelf);
            if (missing && Time.unscaledTime >= _nextResolve)
            {
                _nextResolve = Time.unscaledTime + 0.5f;
                Resolve();
            }
            float t = Time.time;
            var palm = Vector3.zero;
            bool menuHandLeft = !_menu.LeftHanded;
            if (_menu.IsOpen) _handCueUntil = -1f;
            bool controller = LabInput.UsingControllers;
            bool atHand = _menuStep && Time.unscaledTime < _handCueUntil && !HandPoses.IsHolding(menuHandLeft)
                          && (controller ? TryControllerCue(menuHandLeft, out palm) : HandPoses.TryGetPalm(menuHandLeft, out palm, out _));
            _label.text = atHand ? (controller ? "<b>Menu button: menu</b>" : "<b>Back of hand: menu</b>") : "<b>Here</b>";
            if (atHand)
            {
                _ring.gameObject.SetActive(false);
                _marker.gameObject.SetActive(true);
                _marker.position = palm + Vector3.up * (0.1f + 0.01f * LabMotion.Bob * Mathf.Sin(t * 3f));
                Face(_marker);
            }
            else if (_target != null)
            {
                bool takingAtom = DemoTakeAtom;
                _ring.gameObject.SetActive(!takingAtom);
                _marker.gameObject.SetActive(true);
                float pulse = 1f + 0.12f * LabMotion.Bob * Mathf.Sin(t * 4f);
                _ring.SetPositionAndRotation(_target.position + Vector3.up * 0.003f, Quaternion.identity);
                _ring.localScale = new Vector3(0.14f * pulse, 0.001f, 0.14f * pulse);
                // Point to the H socket from outside the grid so the first-use hint leaves the legend and symbols clear.
                var markerPosition = takingAtom && _cabinet != null
                    ? _cabinet.position - _cabinet.right * .03f + Vector3.up * .055f
                    : _target.position + Vector3.up * .17f;
                _marker.position = markerPosition + Vector3.up * (.01f * LabMotion.Bob * Mathf.Sin(t * 3f));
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
                float k = LabMotion.Reduced ? .65f : Mathf.Repeat(t, DemoSeconds) / DemoSeconds;
                var from = _cabinet.position + Vector3.up * 0.06f;
                var to = _cradle.position;
                _ghost.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, k)) + Vector3.up * (0.06f * Mathf.Sin(k * Mathf.PI));
            }
        }

        // F09: in the sandbox the next interaction hint chooses the target; a demonstration plays for taking an atom.
        HintSkill? SandboxHint => Objective == null && _step == GuideStep.Sandbox ? _ctx.Hints?.Next : null;

        bool DemoTakeAtom => Objective == null && (_step == GuideStep.TakeAtom || SandboxHint == HintSkill.Take);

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
