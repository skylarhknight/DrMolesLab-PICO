using DrMole.Application;
using DrMole.Domain;
using DrMole.Interaction;
using UnityEngine;

namespace DrMole.Presentation
{
    // Shared services and references handed to every lab component by the composition root.
    public sealed class LabContext
    {
        public LabContent Content { get; }
        public GraphEditor Editor { get; }
        public PreviewGate Gate { get; }
        public SampleService Samples { get; }
        public GuideFlow Guide { get; }
        public ITrackingMonitor Tracking { get; }
        public LabTheme Theme { get; }
        public Transform LabRoot { get; }

        public WorkspacePresenter Workspace { get; set; }
        public RecoveryTray Tray { get; set; }
        public DiscoveryService Discoveries { get; set; }

        public LabContext(LabContent content, GraphEditor editor, PreviewGate gate, SampleService samples,
            GuideFlow guide, ITrackingMonitor tracking, LabTheme theme, Transform labRoot)
        {
            Content = content;
            Editor = editor;
            Gate = gate;
            Samples = samples;
            Guide = guide;
            Tracking = tracking;
            Theme = theme;
            LabRoot = labRoot;
        }
    }

    // Lost objects return here; never under furniture (EXPERIENCE <failure_and_comfort>).
    public sealed class RecoveryTray : MonoBehaviour
    {
        const float MaxDistanceFromBench = 1.5f;
        const float MaxDropBelowBench = 0.5f;

        int _slot;

        public static RecoveryTray Create(LabContext ctx, Transform bench, Vector3 localPos)
        {
            var go = Shapes.Empty("Recovery Tray", bench, localPos);
            Shapes.Primitive(PrimitiveType.Cube, "Tray", go.transform, Vector3.zero, new Vector3(0.18f, 0.01f, 0.12f), ctx.Theme.enamel);
            Shapes.Label("Label", go.transform, new Vector3(0, 0.012f, -0.07f), "Recovery tray", 0.1f, 0.2f)
                .transform.localRotation = Quaternion.Euler(60, 0, 0);
            return go.AddComponent<RecoveryTray>();
        }

        public bool IsLost(Vector3 worldPos)
        {
            var bench = transform.parent;
            var local = bench.InverseTransformPoint(worldPos);
            return local.magnitude > MaxDistanceFromBench || local.y < -MaxDropBelowBench;
        }

        public Vector3 NextSlot()
        {
            float x = ((_slot++ % 3) - 1) * 0.05f;
            return transform.TransformPoint(new Vector3(x, 0.04f, 0));
        }
    }
}
