using System;
using System.Collections.Generic;
using DrMole.Domain;

namespace DrMole.Application
{
    // F10 experiment library runner. Like GuideFlow it advances only from committed application events
    // (workspace revisions, samples, saved discoveries, lens use), never from poses or timers. Starting an
    // experiment keeps the workspace and samples, so work already on the bench counts toward it.
    public sealed class ExperimentRunner
    {
        readonly GraphEditor _editor;
        readonly SampleService _samples;
        readonly LabContent _content;
        readonly DiscoveryService _discoveries;
        readonly ReactionService _reactions;

        public Experiment Current { get; private set; }
        public int ObjectiveIndex { get; private set; }
        // 0 until help is asked for, then 1..HintLevels, each more detailed.
        public int HintLevel { get; private set; }
        public bool IsRunning => Current != null && !IsComplete;
        // Completed experiments stay shown (explanation, replay) until quit or another is started.
        public bool IsComplete { get; private set; }
        // Set when a completion could not be saved to progress.
        public string ProgressProblem { get; private set; }

        public ExperimentObjective Objective =>
            Current != null && ObjectiveIndex < Current.Objectives.Count ? Current.Objectives[ObjectiveIndex] : null;

        public string Hint => Objective != null && HintLevel > 0 ? Objective.Hints[HintLevel - 1] : null;

        // Any change worth redrawing: start, quit, objective, hint or completion.
        public event Action Changed;
        public event Action<string> ExperimentCompleted;

        public ExperimentRunner(GraphEditor editor, SampleService samples, LabContent content, DiscoveryService discoveries = null,
            ReactionService reactions = null)
        {
            _editor = editor;
            _samples = samples;
            _content = content;
            _discoveries = discoveries;
            _reactions = reactions;
            _editor.WorkspaceChanged += OnWorkspaceChanged;
            _samples.SampleChanged += OnSampleChanged;
            if (_discoveries != null) _discoveries.DiscoverySaved += OnDiscoverySaved;
            if (_reactions != null) _reactions.ReactionRun += OnReactionRun;
        }

        public void Dispose()
        {
            _editor.WorkspaceChanged -= OnWorkspaceChanged;
            _samples.SampleChanged -= OnSampleChanged;
            if (_discoveries != null) _discoveries.DiscoverySaved -= OnDiscoverySaved;
            if (_reactions != null) _reactions.ReactionRun -= OnReactionRun;
        }

        public bool IsCompleted(string id) => _discoveries != null && _discoveries.IsExperimentCompleted(id);

        // False when the lab has no Matter Maker or sample chamber; experiments that need samples are then hidden.
        public bool SamplesAvailable { get; set; } = true;

        public bool IsSupported(Experiment experiment)
        {
            if (experiment == null) return false;
            if (SamplesAvailable) return true;
            foreach (var objective in experiment.Objectives)
                if (objective.Kind == ObjectiveKind.Sample || objective.Kind == ObjectiveKind.Lens) return false;
            return true;
        }

        // Starts (or replays) an experiment from its first objective.
        public bool Start(string id)
        {
            var experiment = _content.FindExperiment(id);
            if (!IsSupported(experiment)) return false;
            Current = experiment;
            ObjectiveIndex = 0;
            HintLevel = 0;
            IsComplete = false;
            ProgressProblem = null;
            AdvanceWhileMet();
            Changed?.Invoke();
            return true;
        }

        public void Quit()
        {
            if (Current == null) return;
            Current = null;
            ObjectiveIndex = 0;
            HintLevel = 0;
            IsComplete = false;
            ProgressProblem = null;
            Changed?.Invoke();
        }

        public void RequestHint()
        {
            if (!IsRunning || HintLevel >= ExperimentObjective.HintLevels) return;
            HintLevel++;
            Changed?.Invoke();
        }

        public void NotifyLensInspected()
        {
            var objective = Objective;
            if (!IsRunning || objective.Kind != ObjectiveKind.Lens || !HasSamples(objective)) return;
            Next();
        }

        void OnWorkspaceChanged(int revision)
        {
            if (IsRunning && AdvanceWhileMet()) Changed?.Invoke();
        }

        void OnSampleChanged(string sampleId)
        {
            if (IsRunning && AdvanceWhileMet()) Changed?.Invoke();
        }

        void OnDiscoverySaved(string entryId)
        {
            if (IsRunning && Objective.Kind == ObjectiveKind.Save) Next();
        }

        // The products' workspace change arrives first and must not skip past this objective.
        void OnReactionRun(string reactionId)
        {
            if (IsRunning && Objective.Kind == ObjectiveKind.React && Objective.Reaction == reactionId) Next();
        }

        void Next()
        {
            ObjectiveIndex++;
            HintLevel = 0;
            AdvanceWhileMet();
            Changed?.Invoke();
        }

        // Moves past every objective the lab already satisfies. Lens, Save and React need their event to
        // happen while they are current, so an old save, an earlier look or an earlier run does not count.
        bool AdvanceWhileMet()
        {
            bool moved = false;
            while (Objective != null && IsMet(Objective))
            {
                ObjectiveIndex++;
                HintLevel = 0;
                moved = true;
            }
            if (Current != null && !IsComplete && Objective == null)
            {
                Complete();
                moved = true;
            }
            return moved;
        }

        bool IsMet(ExperimentObjective objective)
        {
            switch (objective.Kind)
            {
                case ObjectiveKind.Build: return HasModels(objective);
                case ObjectiveKind.Sample:
                case ObjectiveKind.Compare: return HasSamples(objective);
                default: return false;
            }
        }

        // Every listed compound is recognized among the workspace models at the same time.
        bool HasModels(ExperimentObjective objective)
        {
            var built = new HashSet<string>();
            foreach (var model in _editor.Current.Components())
            {
                var recognition = _content.Catalog.Recognize(model);
                if (recognition.Status == RecognitionStatus.Recognized) built.Add(recognition.Compound.Id);
            }
            foreach (var id in objective.Compounds)
                if (!built.Contains(id)) return false;
            return true;
        }

        // Every listed compound has a sample (in the required phase, when one is given).
        bool HasSamples(ExperimentObjective objective)
        {
            foreach (var id in objective.Compounds)
            {
                bool found = false;
                foreach (var s in _samples.Samples)
                    if (s.CompoundId == id && (objective.Phase == null || s.BehaviorState.Phase == objective.Phase))
                    {
                        found = true;
                        break;
                    }
                if (!found) return false;
            }
            return true;
        }

        void Complete()
        {
            IsComplete = true;
            HintLevel = 0;
            if (_discoveries != null && !_discoveries.MarkExperimentCompleted(Current.Id, out var detail))
                ProgressProblem = "Finished, but progress could not be saved" + (string.IsNullOrEmpty(detail) ? "." : ": " + detail);
            ExperimentCompleted?.Invoke(Current.Id);
        }
    }
}
