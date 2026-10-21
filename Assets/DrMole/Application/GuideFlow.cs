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
        Sandbox,
    }

    // Advances only from committed application events, never from poses or timers (ARCHITECTURE).
    public sealed class GuideFlow
    {
        readonly GraphEditor _editor;
        readonly SampleService _samples;
        readonly CompoundCatalog _catalog;
        readonly string _targetCompoundId;

        public GuideStep Step { get; private set; } = GuideStep.PlaceBench;
        public event Action<GuideStep> GuidanceStepChanged;

        public GuideFlow(GraphEditor editor, SampleService samples, CompoundCatalog catalog, string targetCompoundId)
        {
            _editor = editor;
            _samples = samples;
            _catalog = catalog;
            _targetCompoundId = targetCompoundId;
            _editor.WorkspaceChanged += OnWorkspaceChanged;
            _samples.SampleChanged += OnSampleChanged;
        }

        public void Dispose()
        {
            _editor.WorkspaceChanged -= OnWorkspaceChanged;
            _samples.SampleChanged -= OnSampleChanged;
        }

        public void NotifyBenchPlaced()
        {
            if (Step == GuideStep.PlaceBench) MoveTo(GuideStep.TakeAtom);
        }

        public void NotifyLensInspected()
        {
            if (Step == GuideStep.InspectLens) MoveTo(GuideStep.Sandbox);
        }

        public void Skip() => MoveTo(GuideStep.Sandbox);

        public void Replay()
        {
            MoveTo(GuideStep.PlaceBench);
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
            var sample = _samples.Find(sampleId);
            if (sample == null) return;
            if (Step == GuideStep.MakeSample)
            {
                MoveTo(GuideStep.ChangeTemperature);
                return;
            }
            if (Step == GuideStep.ChangeTemperature && sample.BehaviorState.Phase != Phase.Liquid)
                MoveTo(GuideStep.InspectLens);
        }

        void MoveTo(GuideStep step)
        {
            if (Step == step) return;
            Step = step;
            GuidanceStepChanged?.Invoke(step);
        }
    }
}
