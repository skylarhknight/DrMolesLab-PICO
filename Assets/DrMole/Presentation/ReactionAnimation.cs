using System.Collections.Generic;
using DrMole.Domain;
using UnityEngine;

namespace DrMole.Presentation
{
    // F11: a cosmetic replay of an authored reaction, played over the graph edit that already happened. The
    // reactants' bonds split, each atom travels to an atom of the same element in the products, and the products'
    // bonds grow before the real product models appear. Atom pairing is the nearest same-element atom: it shows
    // conservation (every atom is reused), not a reaction mechanism, which the station never claims. Reduced motion
    // skips it. The real models stay hidden (renderers only) while it plays, so their interaction is untouched.
    public sealed class ReactionAnimation : MonoBehaviour
    {
        public const float BreakSeconds = 0.45f;
        public const float TravelSeconds = 0.9f;
        public const float FormSeconds = 0.45f;
        public static float Duration => BreakSeconds + TravelSeconds + FormSeconds;

        public struct AtomPose
        {
            public string Id;
            public Element Element;
            public Vector3 Position;
        }

        sealed class Ghost
        {
            public Transform View;
            public Vector3 From, To;
        }

        sealed class Link
        {
            public Transform View;
            public int A, B;
        }

        LabContext _ctx;
        readonly List<Ghost> _ghosts = new List<Ghost>();
        readonly List<Link> _breaking = new List<Link>();
        readonly List<Link> _forming = new List<Link>();
        readonly HashSet<string> _hiddenAtoms = new HashSet<string>();
        readonly List<Renderer> _hidden = new List<Renderer>();
        float _elapsed;
        int _revision;

        public bool Playing { get; private set; }
        public int GhostCount => _ghosts.Count;

        public static ReactionAnimation Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Reaction Animation", parent);
            var animation = go.AddComponent<ReactionAnimation>();
            animation._ctx = ctx;
            return animation;
        }

        public void Play(IReadOnlyList<AtomPose> reactants, IReadOnlyList<(string a, string b)> reactantBonds,
            IReadOnlyList<AtomPose> products, IReadOnlyList<(string a, string b)> productBonds)
        {
            Stop();
            if (LabMotion.Reduced || reactants.Count == 0 || products.Count == 0) return;
            var target = Pair(reactants, products);
            var index = new Dictionary<string, int>();
            for (int i = 0; i < reactants.Count; i++)
            {
                index[reactants[i].Id] = i;
                var view = Shapes.Primitive(PrimitiveType.Sphere, "Ghost " + reactants[i].Element, transform, Vector3.zero,
                    Vector3.one * LabMetrics.AtomRadius(reactants[i].Element) * 2f, _ctx.Theme.Atom(reactants[i].Element)).transform;
                view.position = reactants[i].Position;
                _ghosts.Add(new Ghost { View = view, From = reactants[i].Position, To = target[i] });
            }
            foreach (var (a, b) in reactantBonds)
                if (index.TryGetValue(a, out var ia) && index.TryGetValue(b, out var ib)) _breaking.Add(NewLink(ia, ib));
            // Product bonds join the ghosts that land on their atoms.
            var landing = new Dictionary<string, int>();
            for (int p = 0; p < products.Count; p++)
                for (int g = 0; g < _ghosts.Count; g++)
                    if (!landing.ContainsValue(g) && (_ghosts[g].To - products[p].Position).sqrMagnitude < 1e-8f)
                    {
                        landing[products[p].Id] = g;
                        break;
                    }
            foreach (var (a, b) in productBonds)
                if (landing.TryGetValue(a, out var ga) && landing.TryGetValue(b, out var gb))
                {
                    var link = NewLink(ga, gb);
                    link.View.gameObject.SetActive(false);
                    _forming.Add(link);
                }
            foreach (var p in products) _hiddenAtoms.Add(p.Id);
            _elapsed = 0f;
            _revision = _ctx.Editor.Current.Revision;
            Playing = true;
            Animate();
        }

        // Each reactant atom lands on the nearest unused product atom of its element (atoms are conserved, so one
        // always exists for a balanced reaction); anything left over stays where it is.
        static Vector3[] Pair(IReadOnlyList<AtomPose> from, IReadOnlyList<AtomPose> to)
        {
            var result = new Vector3[from.Count];
            var used = new bool[to.Count];
            for (int i = 0; i < from.Count; i++)
            {
                int best = -1;
                float bestDistance = float.MaxValue;
                for (int j = 0; j < to.Count; j++)
                {
                    if (used[j] || to[j].Element != from[i].Element) continue;
                    float d = (to[j].Position - from[i].Position).sqrMagnitude;
                    if (d < bestDistance) { bestDistance = d; best = j; }
                }
                if (best >= 0) used[best] = true;
                result[i] = best >= 0 ? to[best].Position : from[i].Position;
            }
            return result;
        }

        Link NewLink(int a, int b)
        {
            var view = Shapes.Primitive(PrimitiveType.Cylinder, "Ghost Bond", transform, Vector3.zero, Vector3.one, _ctx.Theme.bond).transform;
            return new Link { View = view, A = a, B = b };
        }

        void LateUpdate()
        {
            if (!Playing) return;
            // Undo or any other edit during the replay: the real models take over at once.
            if (_ctx.Editor.Current.Revision != _revision) { Stop(); return; }
            _elapsed += Time.deltaTime;
            if (_elapsed >= Duration)
            {
                var last = _ghosts.Count > 0 ? _ghosts[0].To : transform.position;
                Stop();
                LabAudio.Play(SoundCue.Join, last);
                return;
            }
            Animate();
            HideProducts();
        }

        void Animate()
        {
            float travel = Mathf.Clamp01((_elapsed - BreakSeconds) / TravelSeconds);
            float eased = travel * travel * (3f - 2f * travel);
            foreach (var g in _ghosts) g.View.position = Vector3.Lerp(g.From, g.To, eased);

            // Breaking: each bond retracts toward its two atoms, leaving a gap in the middle.
            float split = Mathf.Clamp01(_elapsed / BreakSeconds);
            foreach (var link in _breaking)
            {
                link.View.gameObject.SetActive(split < 1f);
                if (split < 1f) Place(link.View, _ghosts[link.A].View.position, _ghosts[link.B].View.position, 1f - split);
            }
            // Forming: product bonds grow from the middle once the atoms have arrived.
            float grow = Mathf.Clamp01((_elapsed - BreakSeconds - TravelSeconds) / FormSeconds);
            foreach (var link in _forming)
            {
                link.View.gameObject.SetActive(grow > 0f);
                if (grow > 0f) Place(link.View, _ghosts[link.A].View.position, _ghosts[link.B].View.position, grow);
            }
        }

        // Two half-bonds would need two meshes; one centered cylinder scaled by `fraction` reads the same at this size.
        static void Place(Transform bond, Vector3 a, Vector3 b, float fraction)
        {
            var d = b - a;
            bond.position = (a + b) / 2f;
            bond.rotation = d.sqrMagnitude > 1e-10f ? Quaternion.FromToRotation(Vector3.up, d.normalized) : Quaternion.identity;
            bond.localScale = new Vector3(LabMetrics.BondRadius * 2f, d.magnitude / 2f * fraction, LabMetrics.BondRadius * 2f);
        }

        // Models can be rebuilt by any later edit, so the products' renderers are looked up every frame.
        void HideProducts()
        {
            foreach (var model in _ctx.Workspace.Models)
            {
                if (model == null || model.Atoms.Count == 0 || !_hiddenAtoms.Contains(model.Atoms[0].AtomId)) continue;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    if (r.enabled)
                    {
                        r.enabled = false;
                        _hidden.Add(r);
                    }
            }
        }

        public void Stop()
        {
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
            _hiddenAtoms.Clear();
            foreach (var g in _ghosts) Destroy(g.View.gameObject);
            foreach (var l in _breaking) Destroy(l.View.gameObject);
            foreach (var l in _forming) Destroy(l.View.gameObject);
            _ghosts.Clear();
            _breaking.Clear();
            _forming.Clear();
            Playing = false;
        }

        void OnDisable() => Stop();
    }
}
