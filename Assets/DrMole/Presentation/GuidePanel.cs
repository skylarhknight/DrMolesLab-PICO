using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09 subset: short captions driven by GuideFlow, plus a truthful status line. Actions live in the HandMenu.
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
            Shapes.Primitive(PrimitiveType.Cube, "Board", face, new Vector3(0, 0, 0.006f), new Vector3(0.46f, 0.17f, 0.01f), ctx.Theme.enamel);
            Shapes.Label("Title", face, new Vector3(0, 0.08f, 0), "<b>Dr. Mole says</b>", 0.11f, 0.42f);
            panel._caption = Shapes.Label("Caption", face, new Vector3(0, 0.02f, 0), "", 0.1f, 0.42f);
            panel._status = Shapes.Label("Status", face, new Vector3(0, -0.055f, 0), "", 0.08f, 0.42f);
            Shapes.Label("Badge", face, new Vector3(0.17f, -0.07f, 0), contentBadge, 0.06f, 0.12f);

            ctx.Guide.GuidanceStepChanged += panel.Show;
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
                _caption.text = _ctx.Content.Captions.For(_ctx.Guide.Step);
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

        void OnCompleted(string id) =>
            SetStatus(_ctx.Experiments.ProgressProblem ?? "Saved to your progress. Palm up: Experiments for the next one, or keep exploring.");

        public void SetStatus(string text) => _status.text = text ?? "";

        public void Edit(GraphCommand command)
        {
            var result = _ctx.Editor.Apply(command, _ctx.Editor.Current.Revision);
            if (!result.Ok) SetStatus(result.Detail);
            else SetStatus("");
        }
    }
}
