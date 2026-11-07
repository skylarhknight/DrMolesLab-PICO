using System;
using System.Collections.Generic;
using DrMole.Domain;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Presentation
{
    // F19 electron view for one model: a translucent cloud per electron group (ElectronLedger) with one small dot per
    // valence electron drifting inside it. Clouds mark where a group's electrons are likely to be; the dots keep the
    // count readable. Counts are exact under the bookkeeping; sizes, the polar offset and the drift are illustration,
    // never measured densities (CHEMISTRY "Electron view"). Core electrons are one faint shell without dots.
    public sealed class ElectronOverlay : MonoBehaviour
    {
        // Atom spheres shrink to this fraction while the view is on, so shared clouds between them stay visible.
        public const float NucleusScale = 0.4f;
        public const float MoveDuration = 0.6f;
        // Profiler marker around Place, read by the development stress run.
        public const string PlaceMarkerName = "ElectronOverlay.Place";
        static readonly ProfilerMarker PlaceMarker = new ProfilerMarker(PlaceMarkerName);
        // Display offset of a polar shared pair toward the more electronegative atom, as a fraction of bond length.
        // Qualitative cue only (two levels: polar / not), not a partial charge.
        const float PolarShift = 0.12f;
        const float DotDiameter = 0.0042f;
        const float DriftSpeed = 0.7f;
        const float OutsideDistance = 0.06f;

        static readonly Color BondColor = new Color(0.35f, 0.8f, 1f, 0.22f);
        static readonly Color LonePairColor = new Color(0.75f, 0.5f, 1f, 0.26f);
        static readonly Color AvailableColor = new Color(0.4f, 1f, 0.5f, 0.26f);
        static readonly Color UnpairedColor = new Color(1f, 0.85f, 0.3f, 0.26f);
        static readonly Color DiffuseColor = new Color(1f, 0.6f, 0.25f, 0.12f);
        static readonly Color CoreColor = new Color(0.85f, 0.85f, 0.9f, 0.12f);
        static readonly Color HighlightColor = new Color(0.4f, 1f, 0.5f, 0.6f);
        static readonly Color DotColor = new Color(1f, 0.93f, 0.35f);

        sealed class Visual
        {
            public ElectronGroup Group;
            public AtomView A, B;
            public Transform Root;
            public readonly List<Transform> Lobes = new List<Transform>();
            public readonly List<Renderer> LobeRenderers = new List<Renderer>();
            public Material Material;
            public Transform[] Dots;
            public Vector3[] Seeds;
            // In-flight electrons: world start point and elapsed time; null when the dot rests in its cloud.
            public Vector3?[] From;
            public float[] Elapsed;
        }

        // Nonbonding directions per atom, model-local, recomputed only when that atom's bond directions change.
        sealed class AtomDomains
        {
            public readonly List<Vector3> Neighbors = new List<Vector3>();
            public List<Vector3> Directions = new List<Vector3>();
            public bool Valid;
        }

        readonly List<Visual> _visuals = new List<Visual>();
        readonly Dictionary<string, Visual> _byKey = new Dictionary<string, Visual>();
        readonly Dictionary<string, List<Visual>> _nonbonding = new Dictionary<string, List<Visual>>();
        readonly Dictionary<string, AtomDomains> _domains = new Dictionary<string, AtomDomains>();
        // Covalent and coordinate neighbors of each atom, ordered (pi planes and domain placement).
        readonly Dictionary<string, List<string>> _neighbors = new Dictionary<string, List<string>>();
        Func<string, AtomView> _atom;
        ModelView _model;
        LabTheme _theme;
        Material _dot, _highlight;
        Visual _highlighted;

        public int DotCount { get; private set; }
        public int CoreShells { get; private set; }
        public int CloudCount => _visuals.Count;
        public int Moving
        {
            get
            {
                int n = 0;
                foreach (var v in _visuals)
                    if (v.From != null) foreach (var f in v.From) if (f.HasValue) n++;
                return n;
            }
        }

        public static ElectronOverlay Create(ModelView model, MolecularGraph component, ElectronLedger ledger,
            Func<string, AtomView> atoms, LabTheme theme, IReadOnlyList<ElectronMove> moves,
            IReadOnlyDictionary<string, Vector3> previousCenters)
        {
            var go = Shapes.Empty("Electrons", model.transform);
            var overlay = go.AddComponent<ElectronOverlay>();
            overlay._model = model;
            overlay._atom = atoms;
            overlay._theme = theme;
            overlay._dot = theme.Tint(theme.atomH, "Electron dot", DotColor);
            overlay._highlight = theme.Tint(theme.glass, "Electron highlight", HighlightColor);

            foreach (var atom in component.Atoms) overlay._neighbors[atom.Id] = new List<string>();
            foreach (var bond in component.Bonds)
            {
                if (bond.Kind == BondKind.Ionic) continue;
                overlay._neighbors[bond.AtomA].Add(bond.AtomB);
                overlay._neighbors[bond.AtomB].Add(bond.AtomA);
            }
            foreach (var list in overlay._neighbors.Values) list.Sort(string.CompareOrdinal);

            foreach (var group in ledger.Groups)
            {
                if (component.FindAtom(group.AtomA) == null) continue;
                overlay.AddVisual(group);
            }
            overlay.StartMoves(moves, previousCenters);
            overlay.Place();
            return overlay;
        }

        Material CloudMaterial(ElectronGroupKind kind)
        {
            switch (kind)
            {
                case ElectronGroupKind.Sigma:
                case ElectronGroupKind.Pi: return _theme.Tint(_theme.glass, "Electron cloud shared", BondColor);
                case ElectronGroupKind.LonePair: return _theme.Tint(_theme.glass, "Electron cloud lone pair", LonePairColor);
                case ElectronGroupKind.Available: return _theme.Tint(_theme.glass, "Electron cloud available", AvailableColor);
                case ElectronGroupKind.Unpaired: return _theme.Tint(_theme.glass, "Electron cloud unpaired", UnpairedColor);
                case ElectronGroupKind.Diffuse: return _theme.Tint(_theme.glass, "Electron cloud d/f", DiffuseColor);
                default: return _theme.Tint(_theme.glass, "Electron cloud core", CoreColor);
            }
        }

        void AddVisual(ElectronGroup group)
        {
            var v = new Visual { Group = group, A = _atom(group.AtomA), B = group.AtomB != null ? _atom(group.AtomB) : null };
            if (v.A == null || (group.IsBond && v.B == null)) return;
            v.Root = Shapes.Empty(group.Key, transform).transform;
            v.Material = CloudMaterial(group.Kind);
            // A pi pair is one orbital with two lobes, on both sides of the sigma axis.
            int lobes = group.Kind == ElectronGroupKind.Pi ? 2 : 1;
            for (int i = 0; i < lobes; i++)
            {
                var lobe = Shapes.Primitive(PrimitiveType.Sphere, "Lobe", v.Root, Vector3.zero, Vector3.one, v.Material);
                var r = lobe.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                v.Lobes.Add(lobe.transform);
                v.LobeRenderers.Add(r);
            }
            if (group.Kind == ElectronGroupKind.Core) CoreShells++;
            else
            {
                int dots = group.Electrons;
                v.Dots = new Transform[dots];
                v.Seeds = new Vector3[dots];
                v.From = new Vector3?[dots];
                v.Elapsed = new float[dots];
                int hash = StableHash(group.Key);
                for (int i = 0; i < dots; i++)
                {
                    var dot = Shapes.Primitive(PrimitiveType.Sphere, "Electron", transform, Vector3.zero, Vector3.one, _dot);
                    var r = dot.GetComponent<Renderer>();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    v.Dots[i] = dot.transform;
                    v.Seeds[i] = new Vector3(Frac(hash * 0.013f + i * 7.31f) * 100f, Frac(hash * 0.029f + i * 3.17f) * 100f,
                        Frac(hash * 0.047f + i * 5.53f) * 100f);
                }
                DotCount += dots;
            }
            _visuals.Add(v);
            _byKey[group.Key] = v;
            if (!group.IsBond && group.Kind != ElectronGroupKind.Core && group.Kind != ElectronGroupKind.Diffuse)
            {
                if (!_nonbonding.TryGetValue(group.AtomA, out var list)) _nonbonding[group.AtomA] = list = new List<Visual>();
                list.Add(v);
            }
        }

        // Electrons that changed group since the last ledger fly from where their old group was drawn.
        void StartMoves(IReadOnlyList<ElectronMove> moves, IReadOnlyDictionary<string, Vector3> previousCenters)
        {
            if (moves == null || LabMotion.Reduced) return;
            foreach (var move in moves)
            {
                if (move.To == null || !_byKey.TryGetValue(move.To, out var v) || v.Dots == null) continue;
                Vector3 start;
                if (move.From != null && previousCenters != null && previousCenters.TryGetValue(move.From, out var c)) start = c;
                else if (move.From == null && _atom(move.AtomId) is AtomView atom && atom != null)
                    start = atom.transform.position + Vector3.up * OutsideDistance;
                else continue;
                for (int i = 0; i < v.From.Length; i++)
                {
                    if (v.From[i].HasValue) continue;
                    v.From[i] = start;
                    v.Elapsed[i] = 0f;
                    break;
                }
            }
        }

        // Where each group is drawn now, for the next overlay's transitions.
        public void CollectCenters(Dictionary<string, Vector3> into)
        {
            foreach (var v in _visuals) if (v.Root != null) into[v.Group.Key] = v.Root.position;
        }

        // Join preview: brighten the electrons the new bond would use (one available electron per atom for a covalent
        // bond, the donor's lone pair for a coordinate bond). Null clears it.
        public void Highlight(string atomId, ElectronGroupKind kind)
        {
            Visual target = null;
            if (atomId != null && _nonbonding.TryGetValue(atomId, out var list))
                foreach (var v in list) if (v.Group.Kind == kind) { target = v; break; }
            if (target == _highlighted) return;
            if (_highlighted != null) foreach (var r in _highlighted.LobeRenderers) if (r != null) r.sharedMaterial = _highlighted.Material;
            _highlighted = target;
            if (target != null) foreach (var r in target.LobeRenderers) r.sharedMaterial = _highlight;
        }

        public bool Highlights(string atomId) => _highlighted != null && _highlighted.Group.AtomA == atomId;

        // Positions every cloud and dot from the current atom poses; called once per frame after the atoms move.
        public void Place()
        {
            using var _ = PlaceMarker.Auto();
            float world = transform.lossyScale.x;
            float inv = world > 1e-6f ? 1f / world : 1f;
            float time = LabMotion.Reduced ? 0f : Time.time * DriftSpeed;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            foreach (var v in _visuals)
            {
                if (v.A == null) continue;
                switch (v.Group.Kind)
                {
                    case ElectronGroupKind.Sigma:
                    case ElectronGroupKind.Pi: PlaceBond(v, inv); break;
                    case ElectronGroupKind.Core: PlaceSphere(v, 1.3f, inv); break;
                    case ElectronGroupKind.Diffuse: PlaceSphere(v, 2.4f, inv); break;
                    default: PlaceNonbonding(v, inv); break;
                }
                if (v.Dots == null) continue;
                for (int i = 0; i < v.Dots.Length; i++)
                {
                    var lobe = v.Lobes[v.Lobes.Count > 1 ? i % v.Lobes.Count : 0];
                    var target = lobe.TransformPoint(Drift(v.Seeds[i], time) * 0.5f);
                    if (v.From[i] is Vector3 from)
                    {
                        v.Elapsed[i] += dt;
                        float t = Mathf.Clamp01(v.Elapsed[i] / MoveDuration);
                        float ease = t * t * (3f - 2f * t);
                        var mid = (from + target) * 0.5f + Vector3.up * 0.25f * Vector3.Distance(from, target);
                        target = Vector3.Lerp(Vector3.Lerp(from, mid, ease), Vector3.Lerp(mid, target, ease), ease);
                        if (t >= 1f) v.From[i] = null;
                    }
                    v.Dots[i].position = target;
                    v.Dots[i].localScale = Vector3.one * DotDiameter * inv;
                }
            }
        }

        void PlaceSphere(Visual v, float diameterInRadii, float inv)
        {
            float r = LabMetrics.AtomRadius(v.A.Element);
            v.Root.SetPositionAndRotation(v.A.transform.position, transform.rotation);
            v.Lobes[0].localScale = Vector3.one * r * diameterInRadii * inv;
        }

        void PlaceBond(Visual v, float inv)
        {
            var a = v.A.transform.position;
            var b = v.B.transform.position;
            var axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-5f) return;
            var dir = axis / length;
            var center = (a + b) * 0.5f;
            if (v.Group.PolarTowards != null)
                center += (v.Group.PolarTowards == v.Group.AtomB ? dir : -dir) * PolarShift * length;
            float width = 0.55f * Mathf.Min(LabMetrics.AtomRadius(v.A.Element), LabMetrics.AtomRadius(v.B.Element)) + 0.004f;
            if (v.Group.Kind == ElectronGroupKind.Sigma)
            {
                v.Root.SetPositionAndRotation(center, Quaternion.LookRotation(dir, Perpendicular(dir)));
                v.Lobes[0].localPosition = Vector3.zero;
                v.Lobes[0].localScale = new Vector3(width, width, 0.55f * length) * inv;
                return;
            }
            var normal = PiNormal(v, a, b, dir);
            if (v.Group.Index % 2 == 1) normal = Vector3.Cross(dir, normal).normalized;
            v.Root.SetPositionAndRotation(center, Quaternion.LookRotation(dir, normal));
            float offset = width * 1.15f;
            v.Lobes[0].localPosition = new Vector3(0, offset, 0) * inv;
            v.Lobes[1].localPosition = new Vector3(0, -offset, 0) * inv;
            var scale = new Vector3(width * 0.9f, width, 0.45f * length) * inv;
            v.Lobes[0].localScale = scale;
            v.Lobes[1].localScale = scale;
        }

        // A pi pair lies perpendicular to the plane of the sigma framework: the plane through the bond and any other
        // substituent of either atom. Linear framework (acetylene, CO2): a fixed perpendicular.
        Vector3 PiNormal(Visual v, Vector3 a, Vector3 b, Vector3 dir)
        {
            foreach (var (id, end) in new[] { (v.Group.AtomA, a), (v.Group.AtomB, b) })
                foreach (var n in _neighbors[id])
                {
                    if (n == v.Group.AtomA || n == v.Group.AtomB) continue;
                    var other = _atom(n);
                    if (other == null) continue;
                    var normal = Vector3.Cross(dir, other.transform.position - end);
                    if (normal.sqrMagnitude > 1e-8f) return normal.normalized;
                }
            return Perpendicular(dir);
        }

        void PlaceNonbonding(Visual v, float inv)
        {
            var atom = v.A;
            var directions = Directions(atom);
            int index = _nonbonding[atom.AtomId].IndexOf(v);
            var local = index >= 0 && index < directions.Count ? directions[index] : Vector3.up;
            var dir = _model.transform.TransformDirection(local).normalized;
            float r = LabMetrics.AtomRadius(atom.Element);
            bool pair = v.Group.Kind == ElectronGroupKind.LonePair;
            float width = (pair ? 0.75f : 0.55f) * r + 0.003f;
            float length = (pair ? 1.25f : 1.0f) * r + 0.004f;
            v.Root.SetPositionAndRotation(atom.transform.position + dir * (NucleusScale * r + length * 0.5f),
                Quaternion.LookRotation(dir, Perpendicular(dir)));
            v.Lobes[0].localPosition = Vector3.zero;
            v.Lobes[0].localScale = new Vector3(width, width, length) * inv;
        }

        // VSEPR placement of the atom's nonbonding groups (ElectronDomains), in model space; cached until a bond
        // direction moves.
        List<Vector3> Directions(AtomView atom)
        {
            if (!_domains.TryGetValue(atom.AtomId, out var cache)) _domains[atom.AtomId] = cache = new AtomDomains();
            var model = _model.transform;
            var center = model.InverseTransformPoint(atom.transform.position);
            var neighbors = _neighbors[atom.AtomId];
            bool changed = !cache.Valid || cache.Neighbors.Count != neighbors.Count;
            for (int i = 0; i < neighbors.Count && !changed; i++)
            {
                var other = _atom(neighbors[i]);
                var d = other != null ? (model.InverseTransformPoint(other.transform.position) - center).normalized : Vector3.zero;
                changed = (d - cache.Neighbors[i]).sqrMagnitude > 4e-4f;
            }
            if (!changed) return cache.Directions;

            cache.Neighbors.Clear();
            var fixedDirections = new List<Vec3>();
            foreach (var id in neighbors)
            {
                var other = _atom(id);
                var d = other != null ? (model.InverseTransformPoint(other.transform.position) - center).normalized : Vector3.zero;
                cache.Neighbors.Add(d);
                fixedDirections.Add(new Vec3(d.x, d.y, d.z));
            }
            int count = _nonbonding.TryGetValue(atom.AtomId, out var list) ? list.Count : 0;
            cache.Directions.Clear();
            foreach (var d in ElectronDomains.Spread(fixedDirections, count, new Vec3(0, 1, 0)))
                cache.Directions.Add(new Vector3((float)d.X, (float)d.Y, (float)d.Z));
            cache.Valid = true;
            return cache.Directions;
        }

        // Smooth pseudo-random point inside the unit sphere: each dot wanders independently, never orbits.
        static Vector3 Drift(Vector3 seed, float time)
        {
            var p = new Vector3(
                Mathf.PerlinNoise(seed.x + time, 0.37f) * 2f - 1f,
                Mathf.PerlinNoise(seed.y + time, 1.91f) * 2f - 1f,
                Mathf.PerlinNoise(seed.z + time, 3.53f) * 2f - 1f) * 1.6f;
            return p.sqrMagnitude > 0.72f ? p.normalized * 0.85f : p;
        }

        static Vector3 Perpendicular(Vector3 u)
        {
            var axis = Mathf.Abs(u.x) <= Mathf.Abs(u.y) && Mathf.Abs(u.x) <= Mathf.Abs(u.z) ? Vector3.right
                : Mathf.Abs(u.y) <= Mathf.Abs(u.z) ? Vector3.up : Vector3.forward;
            return Vector3.Cross(u, axis).normalized;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }
    }
}
