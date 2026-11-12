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
        DrMoleSpeechBubble _speech;
        DrMoleCharacter _character;
        float _attentionUntil;
        string _objectiveKey;

        public DrMoleSpeechBubble Speech => _speech;
        public DrMoleCharacter Character => _character;

        public static GuidePanel Create(LabContext ctx, Transform parent, string contentBadge)
        {
            var go = Shapes.Empty("Guide Panel", parent);
            var panel = go.AddComponent<GuidePanel>();
            panel._ctx = ctx;
            panel._character = DrMoleCharacter.Create(ctx, go.transform);
            panel._character.transform.localPosition = new Vector3(0, -.23f, 0);
            panel._character.transform.localScale = Vector3.one * .36f;
            panel._speech = DrMoleSpeechBubble.Create(ctx, go.transform, contentBadge);
            panel._caption = panel._speech.Caption;
            panel._status = panel._speech.Status;
            panel._speech.VisibilityChanged += panel.OnSpeechVisibility;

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
            if (_speech != null) _speech.VisibilityChanged -= OnSpeechVisibility;
            _ctx.Guide.GuidanceStepChanged -= Show;
            if (_ctx.Hints != null) _ctx.Hints.Changed -= Refresh;
            if (_ctx.Experiments != null)
            {
                _ctx.Experiments.Changed -= Refresh;
                _ctx.Experiments.ExperimentCompleted -= OnCompleted;
            }
        }

        void Show(GuideStep step)
        {
            Refresh();
            _speech.Open();
        }

        void OnSpeechVisibility(bool open)
        {
            _attentionUntil = open ? Time.unscaledTime + 3f : 0;
        }

        // F10: a running experiment replaces the step caption with its objective and any requested hint;
        // a finished one shows its explanation until it is closed.
        void Refresh()
        {
            var run = _ctx.Experiments;
            var experiment = run?.Current;
            string objective = experiment == null ? null : experiment.Id + ":" + run.ObjectiveIndex + ":" + run.IsComplete + ":" + run.HintLevel;
            bool changed = objective != _objectiveKey;
            _objectiveKey = objective;
            if (experiment == null)
            {
                SetCaption(SandboxCaption(), changed);
                return;
            }
            if (run.IsComplete)
            {
                SetCaption($"<b>{experiment.Title}: done!</b>\n<size=75%>{experiment.Explanation}</size>", changed);
                return;
            }
            var text = $"<b>{experiment.Title}</b> <size=75%>step {run.ObjectiveIndex + 1} of {experiment.Objectives.Count}</size>\n" +
                       run.Objective.Text;
            var hint = run.Hint;
            text += hint != null
                ? $"\n<size=75%><b>Hint {run.HintLevel} of {ExperimentObjective.HintLevels}:</b> {hint}</size>"
                : "\n<size=75%>Open the hand menu and choose Hint if you are stuck.</size>";
            SetCaption(text, changed);
        }

        void SetCaption(string text, bool reopen = false)
        {
            bool fresh = text != _caption.text;
            _speech.SetCaption(text, reopen);
            if (fresh && _speech.IsOpen) _attentionUntil = Time.unscaledTime + 3f;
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
                   $"\n<size=75%>Tip {index} of {_ctx.Hints.Skills.Count}. Hand menu: Hide hints to turn these off.</size>";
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
            _character.SetAttention(_speech.IsOpen && Time.unscaledTime < _attentionUntil);
            if (_ctx.Experiments?.Current != null || _ctx.Guide.Step != GuideStep.Sandbox || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.2f;
            var text = SandboxCaption();
            if (text != _caption.text) SetCaption(text);
        }

        void OnCompleted(string id) =>
            SetStatus(_ctx.Experiments.ProgressProblem ?? "Saved to your progress. Hand menu: Experiments for the next one, or keep exploring.");

        public void SetStatus(string text) => _speech.SetStatus(text);
        public string Status => _status.text;

        public void Edit(GraphCommand command)
        {
            var result = _ctx.Editor.Apply(command, _ctx.Editor.Current.Revision);
            if (!result.Ok) { SetStatus(result.Detail); _speech.Open(); }
            else SetStatus("");
        }
    }
}
