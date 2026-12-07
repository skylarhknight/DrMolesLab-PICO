using System;
using DrMole.Domain;

namespace DrMole.Application
{
    public enum GuideStep
    {
        PlaceBench,
        TakeAtom,
        BuildWater,
        MakeSample,
        ChangeTemperature,
        InspectLens,
        Compare,
        SaveDiscovery,
        Sandbox,
        WelcomeMenu,
        OpenToolkit,
        OpenTable,
        PullAtom,
        ReadElement,
        MakeBond,
        BreakBond,
        MakeWater,
        TrashAtom,
        TryLens,
        TryMaker,
        TryChamber,
        Explore,
    }

    // Advances only from committed application events, never from poses or timers (ARCHITECTURE).
    public sealed class GuideFlow
    {
        readonly GraphEditor _editor;
        readonly SampleService _samples;
        readonly CompoundCatalog _catalog;
        readonly DiscoveryService _discoveries;
        readonly string _targetCompoundId;
        readonly string[] _comparisonIds;
        bool _benchPlaced;

        public GuideStep Step { get; private set; } = GuideStep.PlaceBench;
        // False when the lab has no Matter Maker or sample chamber: the tutorial goes from the Why Lens straight
        // to free exploration, and the sample-based water tour is not offered.
        public bool SampleSteps { get; set; } = true;
        public bool IsTutorial => IsTutorialStep(Step);
        public bool QuietSandbox => Step == GuideStep.Sandbox;
        public event Action<GuideStep> GuidanceStepChanged;
        // Raised when the user completes a step by doing it (not when it is skipped, replayed or restored).
        public event Action<GuideStep> StepCompleted;

        // Compare and SaveDiscovery apply only when comparison compounds and discovery storage are given.
        public GuideFlow(GraphEditor editor, SampleService samples, CompoundCatalog catalog, string targetCompoundId,
            DiscoveryService discoveries = null, params string[] comparisonIds)
        {
            _editor = editor;
            _samples = samples;
            _catalog = catalog;
            _targetCompoundId = targetCompoundId;
            _discoveries = discoveries;
            _comparisonIds = comparisonIds ?? new string[0];
            _editor.WorkspaceChanged += OnWorkspaceChanged;
            _samples.SampleChanged += OnSampleChanged;
            if (_discoveries != null) _discoveries.DiscoverySaved += OnDiscoverySaved;
        }

        public void Dispose()
        {
            _editor.WorkspaceChanged -= OnWorkspaceChanged;
            _samples.SampleChanged -= OnSampleChanged;
            if (_discoveries != null) _discoveries.DiscoverySaved -= OnDiscoverySaved;
        }

        // Returning users who finished the intro once go straight to free play (ARCHITECTURE <state_and_flow>).
        public void NotifyBenchPlaced()
        {
            _benchPlaced = true;
            if (Step != GuideStep.PlaceBench) return;
            MoveTo(!SampleSteps || (_discoveries != null && _discoveries.IntroCompleted) ? GuideStep.Sandbox : GuideStep.TakeAtom);
        }

        // Start screen New Lab / Load Lab: the introduction from its first step, or free play.
        public void Begin(bool intro)
        {
            _benchPlaced = true;
            MoveTo(intro && SampleSteps ? GuideStep.TakeAtom : GuideStep.Sandbox);
        }

        public void BeginTutorial()
        {
            _benchPlaced = true;
            MoveTo(GuideStep.WelcomeMenu);
        }

        public void ResumeTutorial(string checkpoint)
        {
            _benchPlaced = true;
            var resume = Enum.TryParse<GuideStep>(checkpoint, out var step) && step.ToString() == checkpoint
                && IsTutorialStep(step) ? step : GuideStep.Sandbox;
            if (!SampleSteps && (resume == GuideStep.TryMaker || resume == GuideStep.TryChamber)) resume = GuideStep.Explore;
            MoveTo(resume);
        }

        static bool IsTutorialStep(GuideStep step) =>
            step >= GuideStep.WelcomeMenu && step <= GuideStep.Explore;

        void Advance(GuideStep from, GuideStep to)
        {
            if (Step == from) Complete(to);
        }

        // The user finished the current step by doing it; moves on and reports the finished step.
        void Complete(GuideStep next)
        {
            var finished = Step;
            if (finished == next) return;
            MoveTo(next);
            StepCompleted?.Invoke(finished);
        }

        public void NotifyMenuOpened() => Advance(GuideStep.WelcomeMenu, GuideStep.OpenToolkit);
        public void NotifyToolkitOpened() => Advance(GuideStep.OpenToolkit, GuideStep.OpenTable);
        public void NotifyTableTaken() => Advance(GuideStep.OpenTable, GuideStep.PullAtom);
        public void NotifyElementInspected() => Advance(GuideStep.ReadElement, GuideStep.MakeBond);
        public void NotifyModelTrashed() => Advance(GuideStep.TrashAtom, GuideStep.TryLens);
        public void NotifyModelInspected() => Advance(GuideStep.TryLens, SampleSteps ? GuideStep.TryMaker : GuideStep.Explore);

        public void NotifySampleMade(string id)
        {
            if (Step == GuideStep.TryMaker && _samples.Find(id)?.CompoundId == _targetCompoundId)
                Complete(GuideStep.TryChamber);
        }

        public void NotifyTemperatureChanged(string id)
        {
            if (Step == GuideStep.TryChamber && _samples.Find(id)?.CompoundId == _targetCompoundId)
                Complete(GuideStep.Explore);
        }

        // Back to the start screen: the lab waits (PlaceBench) until it is begun again.
        public void Suspend() => MoveTo(GuideStep.PlaceBench);

        public void NotifyLensInspected()
        {
            if (Step == GuideStep.InspectLens) Complete(_comparisonIds.Length > 0 ? GuideStep.Compare : AfterCompare);
        }

        public void Skip() => MoveTo(GuideStep.Sandbox);

        // Replays the introduction; a bench that is already placed is not placed again.
        public void Replay()
        {
            if (!SampleSteps) { MoveTo(GuideStep.Sandbox); return; }
            MoveTo(_benchPlaced ? GuideStep.TakeAtom : GuideStep.PlaceBench);
        }

        void OnWorkspaceChanged(int revision)
        {
            var ws = _editor.Current;
            if (IsTutorial)
            {
                switch (Step)
                {
                    case GuideStep.PullAtom when _editor.LastCommand is GraphCommand.AddAtom:
                        Complete(GuideStep.ReadElement);
                        break;
                    case GuideStep.MakeBond when _editor.LastCommand is GraphCommand.AddBond:
                        Complete(GuideStep.BreakBond);
                        break;
                    case GuideStep.BreakBond when _editor.LastCommand is GraphCommand.RemoveBond:
                        Complete(GuideStep.MakeWater);
                        break;
                    case GuideStep.MakeWater when _editor.LastCommand is GraphCommand.AddBond join:
                        var product = _catalog.Recognize(ws.ComponentOf(join.AtomA));
                        if (product.Status == RecognitionStatus.Recognized && product.Compound.Id == _targetCompoundId)
                            Complete(GuideStep.TrashAtom);
                        break;
                }
                return;
            }
            if (Step == GuideStep.TakeAtom && !ws.IsEmpty) Complete(GuideStep.BuildWater);
            if (Step == GuideStep.BuildWater)
            {
                foreach (var model in ws.Components())
                {
                    var recognition = _catalog.Recognize(model);
                    if (recognition.Status == RecognitionStatus.Recognized && recognition.Compound.Id == _targetCompoundId)
                    {
                        Complete(GuideStep.MakeSample);
                        break;
                    }
                }
            }
        }

        void OnSampleChanged(string sampleId)
        {
            if (Step == GuideStep.Compare && HasAllComparisonSamples())
            {
                Complete(AfterCompare);
                return;
            }
            var sample = _samples.Find(sampleId);
            if (sample == null || sample.CompoundId != _targetCompoundId) return;
            if (Step == GuideStep.MakeSample)
            {
                Complete(GuideStep.ChangeTemperature);
                return;
            }
            if (Step == GuideStep.ChangeTemperature && sample.BehaviorState.Phase != Phase.Liquid)
                Complete(GuideStep.InspectLens);
        }

        GuideStep AfterCompare => _discoveries != null ? GuideStep.SaveDiscovery : GuideStep.Sandbox;

        bool HasAllComparisonSamples()
        {
            foreach (var id in _comparisonIds)
            {
                bool found = false;
                foreach (var s in _samples.Samples)
                    if (s.CompoundId == id) { found = true; break; }
                if (!found) return false;
            }
            return true;
        }

        void OnDiscoverySaved(string entryId)
        {
            if (Step == GuideStep.SaveDiscovery) Complete(GuideStep.Sandbox);
        }

        void MoveTo(GuideStep step)
        {
            if (Step == step) return;
            Step = step;
            if (step == GuideStep.Sandbox) _discoveries?.MarkIntroCompleted();
            GuidanceStepChanged?.Invoke(step);
        }
    }
}
