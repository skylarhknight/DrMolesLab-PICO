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
    // furniture (EXPERIENCE <failure_and_comfort>). The reachable area around the user also
    // counts as safe, so walking away from the original workspace cannot create a return loop.
    public sealed class RecoveryTray : MonoBehaviour
    {
        const float MaxDistanceFromFrame = 1.5f;
        const float MaxDropBelowFrame = 0.5f;

        LabContext _ctx;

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
            if (IsReachable(worldPos)) return false;
            var local = _ctx.Toolkit.Frame.InverseTransformPoint(worldPos);
            return local.magnitude > MaxDistanceFromFrame || local.y < -MaxDropBelowFrame;
        }

        bool IsReachable(Vector3 worldPos, bool requireInFront = false)
        {
            var head = Camera.main;
            if (head == null) return false;
            var fromHead = worldPos - head.transform.position;
            var forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .001f) forward = _ctx.Toolkit.Frame.forward;
            float reach = _ctx.Toolkit.ShortReach ? .65f : .85f;
            return fromHead.y >= -.65f && fromHead.y <= .05f
                && Vector3.ProjectOnPlane(fromHead, Vector3.up).magnitude <= reach
                && (!requireInFront || Vector3.Dot(fromHead, forward) >= .12f);
        }

        public bool TryNextSlot(ModelView returning, out Vector3 destination)
        {
            var center = _ctx.Toolkit.SpawnPoint() + Vector3.up * .1f;
            var head = Camera.main;
            if (head != null && !IsReachable(center, true))
            {
                var forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .001f) forward = _ctx.Toolkit.Frame.forward;
                center = head.transform.position + forward * .4f + Vector3.down * .25f;
            }
            var trayCenter = transform.TransformPoint(new Vector3(0, .05f, 0));
            if (gameObject.activeInHierarchy && IsReachable(trayCenter, true)) center = trayCenter;
            var rotation = _ctx.Toolkit.FacingUser(center);
            var radius = Radius(returning);
            // Find a free place among the existing models instead of wrapping through three slots.
            // Search near working height, including upper/lower rows for a busy workspace.
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 48; i++)
            {
                float angle = i * 2.39996323f;
                float distance = .065f * Mathf.Sqrt(i);
                float height = row == 0 ? 0 : row == 1 ? .14f : -.14f;
                var offset = new Vector3(Mathf.Cos(angle) * distance, height, Mathf.Sin(angle) * distance);
                var candidate = center + rotation * offset;
                if (head != null && !IsReachable(candidate, true)) continue;
                if (head == null && IsLost(candidate)) continue;
                float clearance = float.PositiveInfinity;
                if (_ctx.Workspace != null)
                    foreach (var other in _ctx.Workspace.Models)
                    {
                        if (other == returning) continue;
                        clearance = Mathf.Min(clearance, Vector3.Distance(candidate, other.Centroid()) - radius - Radius(other));
                    }
                if (clearance >= .025f)
                {
                    destination = candidate;
                    return true;
                }
            }
            destination = default;
            return false;
        }

        static float Radius(ModelView model)
        {
            if (model == null) return .04f;
            var center = model.Centroid();
            float radius = .025f;
            foreach (var atom in model.Atoms)
                radius = Mathf.Max(radius, Vector3.Distance(center, atom.transform.position) + LabMetrics.AtomRadius(atom.Element));
            return radius;
        }
    }
}
