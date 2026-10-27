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
        public event Action<GuideStep> GuidanceStepChanged;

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
            MoveTo(_discoveries != null && _discoveries.IntroCompleted ? GuideStep.Sandbox : GuideStep.TakeAtom);
        }

        // Start screen New Lab / Load Lab: the introduction from its first step, or free play.
        public void Begin(bool intro)
        {
            _benchPlaced = true;
            MoveTo(intro ? GuideStep.TakeAtom : GuideStep.Sandbox);
        }

        // Back to the start screen: the lab waits (PlaceBench) until it is begun again.
        public void Suspend() => MoveTo(GuideStep.PlaceBench);

        public void NotifyLensInspected()
        {
            if (Step == GuideStep.InspectLens) MoveTo(_comparisonIds.Length > 0 ? GuideStep.Compare : AfterCompare);
        }

        public void Skip() => MoveTo(GuideStep.Sandbox);

        // Replays the introduction; a bench that is already placed is not placed again.
        public void Replay()
        {
            MoveTo(_benchPlaced ? GuideStep.TakeAtom : GuideStep.PlaceBench);
        }

        void OnWorkspaceChanged(int revision)
        {
            var ws = _editor.Current;
            if (Step == GuideStep.TakeAtom && !ws.IsEmpty) MoveTo(GuideStep.BuildWater);
            if (Step == GuideStep.BuildWater)
            {
                foreach (var model in ws.Components())
                {
                    var recognition = _catalog.Recognize(model);
                    if (recognition.Status == RecognitionStatus.Recognized && recognition.Compound.Id == _targetCompoundId)
                    {
                        MoveTo(GuideStep.MakeSample);
                        break;
                    }
                }
            }
        }

        void OnSampleChanged(string sampleId)
        {
            if (Step == GuideStep.Compare && HasAllComparisonSamples())
            {
                MoveTo(AfterCompare);
                return;
            }
            var sample = _samples.Find(sampleId);
            if (sample == null || sample.CompoundId != _targetCompoundId) return;
            if (Step == GuideStep.MakeSample)
            {
                MoveTo(GuideStep.ChangeTemperature);
                return;
            }
            if (Step == GuideStep.ChangeTemperature && sample.BehaviorState.Phase != Phase.Liquid)
                MoveTo(GuideStep.InspectLens);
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
            if (Step == GuideStep.SaveDiscovery) MoveTo(GuideStep.Sandbox);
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
