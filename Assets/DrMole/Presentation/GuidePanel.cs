using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09: captions driven by GuideFlow during the optional water tour; in the sandbox, contextual help for the
    // model in hand, else the next interaction hint (SandboxHints). A truthful status line; actions live in the HandMenu.
    public sealed class GuidePanel : MonoBehaviour
    {
        LabContext _ctx;
        TextMeshPro _caption;
        TextMeshPro _status;

        public static GuidePanel Create(LabContext ctx, Transform parent, string contentBadge)
        {
            var go = Shapes.Empty("Guide Panel", parent);
            var panel = go.AddComponent<GuidePanel>();
            panel._ctx = ctx;
            // The root stays upright (it is carried as a tool); the face leans back slightly.
            var face = Shapes.Empty("Face", go.transform).transform;
            face.localRotation = Quaternion.Euler(-15f, 0, 0);
            var board = Shapes.Primitive(PrimitiveType.Cube, "Board", face, new Vector3(0, 0, 0.006f), new Vector3(0.46f, 0.17f, 0.01f), ctx.Theme.enamel);
            board.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("Guide", go.transform);
            Shapes.Label("Title", face, new Vector3(0, 0.08f, 0), "<b>Dr. Mole says</b>", 0.11f, 0.42f);
            panel._caption = Shapes.Caption("Caption", face, new Vector3(0, 0.02f, 0), "", 0.1f, 0.42f);
            panel._status = Shapes.Caption("Status", face, new Vector3(0, -0.055f, 0), "", 0.08f, 0.42f);
            Shapes.Label("Badge", face, new Vector3(0.17f, -0.07f, 0), contentBadge, 0.06f, 0.12f);

            ctx.Guide.GuidanceStepChanged += panel.Show;
            if (ctx.Hints != null) ctx.Hints.Changed += panel.Refresh;
            if (ctx.Experiments != null)
            {
                ctx.Experiments.Changed += panel.Refresh;
                ctx.Experiments.ExperimentCompleted += panel.OnCompleted;
            }
            panel.Refresh();
            return panel;
        }

        void OnDestroy()
        {
            if (_ctx == null) return;
            _ctx.Guide.GuidanceStepChanged -= Show;
            if (_ctx.Hints != null) _ctx.Hints.Changed -= Refresh;
            if (_ctx.Experiments != null)
            {
                _ctx.Experiments.Changed -= Refresh;
                _ctx.Experiments.ExperimentCompleted -= OnCompleted;
            }
        }

        void Show(GuideStep step) => Refresh();

        // F10: a running experiment replaces the step caption with its objective and any requested hint;
        // a finished one shows its explanation until it is closed.
        void Refresh()
        {
            var run = _ctx.Experiments;
            var experiment = run?.Current;
            if (experiment == null)
            {
                _caption.text = SandboxCaption();
                return;
            }
            if (run.IsComplete)
            {
                _caption.text = $"<b>{experiment.Title}: done!</b>\n<size=75%>{experiment.Explanation}</size>";
                return;
            }
            var text = $"<b>{experiment.Title}</b> <size=75%>step {run.ObjectiveIndex + 1} of {experiment.Objectives.Count}</size>\n" +
                       run.Objective.Text;
            var hint = run.Hint;
            text += hint != null
                ? $"\n<size=75%>Hint {run.HintLevel} of {ExperimentObjective.HintLevels}: {hint}</size>"
                : "\n<size=75%>Palm up and choose Hint if you are stuck.</size>";
            _caption.text = text;
        }

        public string Caption => _caption.text;

        string SandboxCaption()
        {
            if (_ctx.Guide.Step != GuideStep.Sandbox) return _ctx.Content.Captions.For(_ctx.Guide.Step);
            var held = _ctx.Workspace != null ? _ctx.Workspace.HeldModel : null;
            if (held != null) return SandboxHelp.Held(_ctx, held);
            var next = _ctx.Hints?.Next;
            if (next == null) return _ctx.Content.Captions.For(GuideStep.Sandbox);
            int index = 0;
            foreach (var s in _ctx.Hints.Skills) { index++; if (s == next.Value) break; }
            if (_hintShown != next)
            {
                _hintShown = next;
                _hintSince = Time.unscaledTime;
            }
            var more = SandboxHelp.More(next.Value, HintLevel);
            return SandboxHelp.Hint(next.Value) + (more != null ? $"\n<size=80%>{more}</size>" : "") +
                   $"\n<size=75%>Tip {index} of {_ctx.Hints.Skills.Count}. Palm up: Hide hints to turn these off.</size>";
        }

        // F09: how much help the current tip shows, rising the longer it stays undone.
        HintSkill? _hintShown;
        float _hintSince;
        public int HintLevel => _hintShown == null ? 1
            : Mathf.Min(SandboxHelp.Levels, 1 + (int)((Time.unscaledTime - _hintSince) / Mathf.Max(0.01f, SandboxHelp.LevelSeconds)));

        // The held model changes without an application event, so the sandbox caption is checked a few times a second.
        float _nextCheck;
        void Update()
        {
            if (_ctx.Experiments?.Current != null || _ctx.Guide.Step != GuideStep.Sandbox || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.2f;
            var text = SandboxCaption();
            if (text != _caption.text) _caption.text = text;
        }

        void OnCompleted(string id) =>
            SetStatus(_ctx.Experiments.ProgressProblem ?? "Saved to your progress. Palm up: Experiments for the next one, or keep exploring.");

        public void SetStatus(string text) => _status.text = text ?? "";
        public string Status => _status.text;

        public void Edit(GraphCommand command)
        {
            var result = _ctx.Editor.Apply(command, _ctx.Editor.Current.Revision);
            if (!result.Ok) SetStatus(result.Detail);
            else SetStatus("");
        }
    }
}
