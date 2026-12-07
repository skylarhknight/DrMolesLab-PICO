using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // The introduction belongs to Dr. Mole. Sandbox keeps only silent lab notices
    // and objectives from an experiment the player has chosen to run.
    public sealed class GuidePanel : MonoBehaviour
    {
        LabContext _ctx;
        TextMeshPro _caption;
        TextMeshPro _status;
        DrMoleSpeechBubble _speech;
        DrMoleCharacter _character;
        float _attentionUntil;
        string _objectiveKey;
        GameObject _helpActions;
        GuideCue _helpCue;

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
            panel._speech.SpeechChanged += panel.OnSpeechChanged;
            panel._speech.CloseButton.Pressed += panel.OnClosePressed;

            ctx.Guide.GuidanceStepChanged += panel.Show;
            if (ctx.Experiments != null)
            {
                ctx.Experiments.Changed += panel.Refresh;
                ctx.Experiments.ExperimentCompleted += panel.OnCompleted;
            }
            panel.BuildHelpActions();
            panel.Refresh();
            return panel;
        }

        void OnDestroy()
        {
            if (_ctx == null) return;
            if (_speech != null)
            {
                _speech.VisibilityChanged -= OnSpeechVisibility;
                _speech.SpeechChanged -= OnSpeechChanged;
            }
            _ctx.Guide.GuidanceStepChanged -= Show;
            if (_ctx.Experiments != null)
            {
                _ctx.Experiments.Changed -= Refresh;
                _ctx.Experiments.ExperimentCompleted -= OnCompleted;
            }
        }

        void Show(GuideStep step)
        {
            EndHelp();
            Refresh();
        }

        // The X during the tutorial (first run or a replay) ends it; the lab carries on in free play.
        void OnClosePressed()
        {
            if (_ctx.Guide.IsTutorial && _ctx.Experiments?.Current == null) _ctx.Guide.Skip();
        }

        void OnSpeechChanged(string line)
        {
            if (_character == null) return;
            if (line == null) _character.StopTalking();
            else _character.SpeakLine(line);
        }

        void OnSpeechVisibility(bool open)
        {
            if (!open) EndHelp();
            _attentionUntil = open ? Time.unscaledTime + 3f : 0;
            // Only Close dismisses the invitation. Status refreshes, stowing the guide and
            // interrupted speech never emit a dismissal. A persistent status can stay readable.
            if (!open && _ctx.Guide.Step == GuideStep.Explore && Caption == _ctx.Content.Captions.For(GuideStep.Explore))
                _ctx.Guide.Skip();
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
            bool quiet = _ctx.Guide.QuietSandbox || _ctx.Guide.Step == GuideStep.PlaceBench;
            _speech.SetQuiet(quiet);
            if (experiment == null)
            {
                if (quiet) _speech.SetCaption("");
                else
                {
                    string line = _ctx.Content.Captions.For(_ctx.Guide.Step);
                    if (line != Caption || changed) _speech.Speak(line);
                }
                return;
            }
            if (run.IsComplete)
            {
                _speech.SetCaption($"<b>{experiment.Title}: done!</b>\n<size=75%>{experiment.Explanation}</size>", changed);
                return;
            }
            var text = $"<b>{experiment.Title}</b> <size=75%>step {run.ObjectiveIndex + 1} of {experiment.Objectives.Count}</size>\n" +
                       run.Objective.Text;
            var hint = run.Hint;
            text += hint != null
                ? $"\n<size=75%><b>Hint {run.HintLevel} of {ExperimentObjective.HintLevels}:</b> {hint}</size>"
                : "\n<size=75%>Open the hand menu and choose Hint if you are stuck.</size>";
            _speech.SetCaption(text, changed);
        }

        void BuildHelpActions()
        {
            _helpActions = Shapes.Empty("Help Actions", transform, new Vector3(0, -.32f, -.20f));
            bool samples = _ctx.Guide.SampleSteps;
            var topics = samples ? new[] { GuideStep.PullAtom, GuideStep.BreakBond, GuideStep.TryLens, GuideStep.TryMaker }
                : new[] { GuideStep.PullAtom, GuideStep.BreakBond, GuideStep.TryLens };
            var labels = new[] { "Take atoms", "Take apart", "Inspect", "Make a sample" };
            for (int i = 0; i < topics.Length; i++)
            {
                var topic = topics[i];
                var button = VillageUI.Button("Help " + topic, _helpActions.transform,
                    new Vector3((i - (topics.Length - 1) / 2f) * .103f, 0, 0), new Vector2(.097f, .035f), labels[i], _ctx.Theme);
                button.Pressed += () => Explain(topic);
            }
            _helpActions.SetActive(false);
        }

        public void Ask()
        {
            if (!_ctx.Guide.QuietSandbox)
            {
                _speech.Open();
                return;
            }
            Explain(_ctx.Editor.Current.IsEmpty ? GuideStep.PullAtom
                : _ctx.Editor.Current.Bonds.Count > 0 ? GuideStep.BreakBond : GuideStep.MakeBond);
        }

        void Explain(GuideStep topic)
        {
            string line;
            switch (topic)
            {
                case GuideStep.PullAtom:
                    _ctx.Toolkit.Ensure(ToolId.PeriodicTable);
                    line = LabInput.Pick("Pinch a tile, pull the atom clear and release. Pick it up to join it to another atom.",
                        "Point at a tile, hold grip, pull the atom clear and release. Pick it up to join it to another atom.");
                    break;
                case GuideStep.BreakBond when _ctx.Toolkit.Get(ToolId.Cradle) == null:
                    line = LabInput.Pick("Hold a molecule in one hand. Pinch an atom with the other hand and pull until its bond turns red, then let go. A quick pinch on a bond changes its order. Undo brings your last edit back.",
                        "Hold a molecule with one controller. Grip an atom with the other and pull until its bond turns red, then let go. A quick grip on a bond changes its order. Undo brings your last edit back.");
                    break;
                case GuideStep.BreakBond:
                    _ctx.Toolkit.Ensure(ToolId.Cradle);
                    line = LabInput.Pick("Rest a molecule on the cradle. Pull one atom until its bond turns red, then release. A quick pinch on a bond changes its order. Undo brings your last edit back.",
                        "Rest a molecule on the cradle. Grip one atom and pull until its bond turns red, then release. A quick grip on a bond changes its order. Undo brings your last edit back.");
                    break;
                case GuideStep.TryLens:
                    _ctx.Toolkit.Ensure(ToolId.WhyLens);
                    line = "Pick up the Why Lens and bring it near a model. The highlight shows your target. Choose Details to read the evidence.";
                    break;
                case GuideStep.TryMaker:
                    _ctx.Toolkit.Ensure(ToolId.ThermalChamber);
                    line = "Rest a recognized model on the sample chamber's pad. The vessel shows your sample. Its label tells you which conditions you can change.";
                    break;
                default:
                    _ctx.Toolkit.Ensure(ToolId.PeriodicTable);
                    line = "Pick up an atom and bring it near a compatible atom. Release at the dashed connector. The molecule stays editable.";
                    break;
            }
            _helpActions.SetActive(true);
            _speech.Speak(line);
            if (_helpCue == null) _helpCue = _ctx.LabRoot.GetComponentInChildren<GuideCue>(true);
            _helpCue?.Demonstrate(topic);
        }

        void EndHelp()
        {
            if (_helpActions == null || !_helpActions.activeSelf) return;
            _helpActions.SetActive(false);
            _helpCue?.StopDemonstration();
        }

        void OnDisable() => EndHelp();

        public string Caption => _caption.text;

        void Update() => _character.SetAttention(_speech.IsOpen && (_speech.IsSpeaking || Time.unscaledTime < _attentionUntil));

        void OnCompleted(string id) =>
            SetStatus(_ctx.Experiments.ProgressProblem ?? "Saved to your progress. Hand menu: Experiments for the next one, or keep exploring.");

        public void SetStatus(string text) => _speech.SetStatus(text);
        public string Status => _status.text;

        public bool Edit(GraphCommand command)
        {
            var result = _ctx.Editor.Apply(command, _ctx.Editor.Current.Revision);
            if (!result.Ok) { SetStatus(result.Detail); _speech.Open(); }
            else SetStatus("");
            return result.Ok;
        }
    }
}
