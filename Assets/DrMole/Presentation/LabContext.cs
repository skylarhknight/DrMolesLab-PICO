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
        public Toolkit Toolkit { get; set; }
        public BubbleTrash Trash { get; set; }
        public DiscoveryService Discoveries { get; set; }
        public ExperimentRunner Experiments { get; set; }
        public ReactionService Reactions { get; set; }
        public SandboxHints Hints { get; set; }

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

    // Lost objects return here, or in front of the user while the tray is put away; never under
    // furniture (EXPERIENCE <failure_and_comfort>). "Lost" is measured from the workspace frame.
    public sealed class RecoveryTray : MonoBehaviour
    {
        const float MaxDistanceFromFrame = 1.5f;
        const float MaxDropBelowFrame = 0.5f;

        LabContext _ctx;
        int _slot;

        public static RecoveryTray Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Recovery Tray", parent);
            var tray = Shapes.Primitive(PrimitiveType.Cube, "Tray", go.transform, new Vector3(0, 0.005f, 0), new Vector3(0.18f, 0.01f, 0.12f), ctx.Theme.enamel, keepCollider: true);
            tray.GetComponent<MeshRenderer>().enabled = false;
            ChemistryToolAssets.Create("RecoveryTray", go.transform);
            Tooltip.Add(tray, "<b>Recovery tray</b>\nAtoms dropped out of reach come back here.");
            var recovery = go.AddComponent<RecoveryTray>();
            recovery._ctx = ctx;
            return recovery;
        }

        public bool IsLost(Vector3 worldPos)
        {
            var local = _ctx.Toolkit.Frame.InverseTransformPoint(worldPos);
            return local.magnitude > MaxDistanceFromFrame || local.y < -MaxDropBelowFrame;
        }

        public Vector3 NextSlot()
        {
            float x = ((_slot++ % 3) - 1) * 0.05f;
            if (gameObject.activeInHierarchy) return transform.TransformPoint(new Vector3(x, 0.05f, 0));
            var spawn = _ctx.Toolkit.SpawnPoint();
            return spawn + Vector3.up * 0.1f + _ctx.Toolkit.FacingUser(spawn) * new Vector3(x, 0, 0);
        }
    }
}
