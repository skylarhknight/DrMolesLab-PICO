using System;
using DrMole.Domain;

namespace DrMole.Interaction
{
    public enum PreviewKind { Join, Detach }

    // A proposed topology edit. Previews never mutate chemistry (EXPERIENCE <state_rules>).
    public sealed class TopologyPreview
    {
        public PreviewKind Kind { get; }
        public string AtomA { get; }
        public string AtomB { get; }
        public string BondId { get; }
        public int WorkspaceRevision { get; }
        public int SpaceRevision { get; }

        internal TopologyPreview(PreviewKind kind, string atomA, string atomB, string bondId, int workspaceRevision, int spaceRevision)
        {
            Kind = kind;
            AtomA = atomA;
            AtomB = atomB;
            BondId = bondId;
            WorkspaceRevision = workspaceRevision;
            SpaceRevision = spaceRevision;
        }

        public GraphCommand ToCommand() =>
            Kind == PreviewKind.Join ? (GraphCommand)new GraphCommand.AddBond(AtomA, AtomB) : new GraphCommand.RemoveBond(BondId);
    }

    // Owns the single active topology preview and the space revision.
    // Focus loss, recenter and tracking loss call InvalidateSpace, which cancels any preview:
    // an origin jump or tracking restore can never commit an old preview.
    public sealed class PreviewGate
    {
        readonly GraphEditor _editor;

        public int SpaceRevision { get; private set; }
        public TopologyPreview Active { get; private set; }

        public event Action<TopologyPreview> PreviewChanged;

        public PreviewGate(GraphEditor editor) { _editor = editor; }

        public TopologyPreview ProposeJoin(string atomA, string atomB)
        {
            if (Active != null && Active.Kind == PreviewKind.Join && Active.WorkspaceRevision == _editor.Current.Revision
                && ((Active.AtomA == atomA && Active.AtomB == atomB) || (Active.AtomA == atomB && Active.AtomB == atomA)))
                return Active;
            if (_editor.Validate(new GraphCommand.AddBond(atomA, atomB)) != ErrorCode.None) return Clear();
            return Set(new TopologyPreview(PreviewKind.Join, atomA, atomB, null, _editor.Current.Revision, SpaceRevision));
        }

        public TopologyPreview ProposeDetach(string bondId)
        {
            if (Active != null && Active.Kind == PreviewKind.Detach && Active.BondId == bondId
                && Active.WorkspaceRevision == _editor.Current.Revision)
                return Active;
            if (_editor.Validate(new GraphCommand.RemoveBond(bondId)) != ErrorCode.None) return Clear();
            return Set(new TopologyPreview(PreviewKind.Detach, null, null, bondId, _editor.Current.Revision, SpaceRevision));
        }

        public bool IsStale(TopologyPreview preview) =>
            preview == null || preview.WorkspaceRevision != _editor.Current.Revision || preview.SpaceRevision != SpaceRevision;

        // Commits only the active, fresh preview. Exactly one commit per workspace revision.
        public EditResult Commit(TopologyPreview preview)
        {
            if (preview == null || preview != Active)
                return EditResult.Fail(ErrorCode.Cancelled, "Preview is no longer active.", _editor.Current);
            if (preview.SpaceRevision != SpaceRevision)
            {
                Clear();
                return EditResult.Fail(ErrorCode.TrackingUnavailable, "Tracking or space changed during preview.", _editor.Current);
            }
            var result = _editor.Apply(preview.ToCommand(), preview.WorkspaceRevision);
            Clear();
            return result;
        }

        public TopologyPreview Cancel() => Clear();

        public void InvalidateSpace()
        {
            SpaceRevision++;
            Clear();
        }

        TopologyPreview Set(TopologyPreview preview)
        {
            Active = preview;
            PreviewChanged?.Invoke(preview);
            return preview;
        }

        TopologyPreview Clear()
        {
            if (Active == null) return null;
            Active = null;
            PreviewChanged?.Invoke(null);
            return null;
        }
    }
}
