using System;
using System.Collections.Generic;
using DrMole.Domain;

namespace DrMole.Application
{
    // F09: the interaction vocabulary, taught inside the sandbox. Each hint shows until the user has done it
    // once (from a committed edit, or Move from a deliberate release of a grabbed model); hints never gate
    // tools, and the water tour remains optional help.
    public enum HintSkill { Take, Join, Move, Detach, Undo }

    public sealed class SandboxHints
    {
        static readonly HintSkill[] Order = { HintSkill.Take, HintSkill.Join, HintSkill.Move, HintSkill.Detach, HintSkill.Undo };

        readonly GraphEditor _editor;
        int _done;
        bool _enabled = true;

        public event Action Changed;

        // done: bit mask of finished skills (1 << (int)skill), e.g. remembered from a previous launch.
        public SandboxHints(GraphEditor editor, int done = 0)
        {
            _editor = editor;
            _done = done;
            _editor.WorkspaceChanged += OnWorkspaceChanged;
        }

        public void Dispose() => _editor.WorkspaceChanged -= OnWorkspaceChanged;

        public int DoneMask => _done;
        public bool IsDone(HintSkill skill) => (_done & (1 << (int)skill)) != 0;
        public bool AllDone
        {
            get
            {
                foreach (var s in Order) if (!IsDone(s)) return false;
                return true;
            }
        }

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                Changed?.Invoke();
            }
        }

        // The next skill to teach, or null when hints are off or everything has been done.
        public HintSkill? Next
        {
            get
            {
                if (!_enabled) return null;
                foreach (var s in Order) if (!IsDone(s)) return s;
                return null;
            }
        }

        public IReadOnlyList<HintSkill> Skills => Order;

        // A grabbed model was moved and let go on purpose (not a tracking-loss release).
        public void NotifyMoved() => Mark(HintSkill.Move);

        // Replay: every hint shows again.
        public void Reset()
        {
            _done = 0;
            Changed?.Invoke();
        }

        void OnWorkspaceChanged(int revision)
        {
            switch (_editor.LastCommand)
            {
                case GraphCommand.AddAtom _:
                    Mark(HintSkill.Take);
                    break;
                case GraphCommand.AddBond _:
                    Mark(HintSkill.Join);
                    break;
                case GraphCommand.RemoveBond _:
                    Mark(HintSkill.Detach);
                    break;
                case GraphCommand.Undo _:
                    Mark(HintSkill.Undo);
                    break;
            }
        }

        void Mark(HintSkill skill)
        {
            if (IsDone(skill)) return;
            _done |= 1 << (int)skill;
            Changed?.Invoke();
        }
    }
}
