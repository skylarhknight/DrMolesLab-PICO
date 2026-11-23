using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    public enum ReviewState { Draft, Verified }

    // StereoUnspecified: the constitution matches only configuration-specific entries and the model leaves
    // their stereo unspecified, so which isomer it is cannot be named yet.
    public enum RecognitionStatus { Incomplete, Recognized, Unsupported, StereoUnspecified }

    public readonly struct Vec3
    {
        public readonly double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
    }

    // Geometry for display. Positions are keyed by catalog atom id; Unit is explicit (e.g. "angstrom").
    public sealed class Conformer
    {
        // CHEM08: ionic formula units carry an authored arrangement in angstrom-like units, not a measured geometry.
        public const string IllustrationUnit = "illustration";

        public string Unit { get; }
        public bool IsIllustration => Unit == IllustrationUnit;
        public IReadOnlyDictionary<string, Vec3> Positions { get; }

        public Conformer(string unit, IDictionary<string, Vec3> positions)
        {
            if (string.IsNullOrEmpty(unit)) throw new ArgumentException("Conformer unit required.", nameof(unit));
            Unit = unit;
            Positions = new Dictionary<string, Vec3>(positions);
        }
    }

    public sealed class Verification
    {
        public string VerifiedBy { get; }
        public string VerifiedUtc { get; }
        public Verification(string by, string utc) { VerifiedBy = by; VerifiedUtc = utc; }
    }

    public sealed class CompoundDefinition
    {
        public string Id { get; }
        public string DisplayName { get; }
        public MolecularGraph Graph { get; }
        public Conformer Conformer { get; }
        public string BehaviorProfileId { get; }
        public IReadOnlyList<string> SourceRefs { get; }
        public ReviewState ReviewState { get; }
        public Verification Verification { get; }

        public CompoundDefinition(string id, string displayName, MolecularGraph graph, Conformer conformer,
            string behaviorProfileId, IReadOnlyList<string> sourceRefs, ReviewState reviewState,
            Verification verification = null)
        {
            Id = id;
            DisplayName = displayName;
            Graph = graph;
            Conformer = conformer;
            BehaviorProfileId = behaviorProfileId;
            SourceRefs = sourceRefs ?? Array.Empty<string>();
            ReviewState = reviewState;
            Verification = verification;
        }
    }

    public sealed class Recognition
    {
        public RecognitionStatus Status { get; }
        public CompoundDefinition Compound { get; }
        // Runtime atom id -> catalog atom id.
        public IReadOnlyDictionary<string, string> AtomMapping { get; }

        public Recognition(RecognitionStatus status, CompoundDefinition compound = null,
            IReadOnlyDictionary<string, string> mapping = null)
        {
            Status = status;
            Compound = compound;
            AtomMapping = mapping ?? new Dictionary<string, string>();
        }
    }

    // CHEM02: recognition by labeled connectivity (elements, bonds and bond orders), never formula alone.
    // CHEM08 ionic formula units are matched the same way: every catalog ionic unit has one connectivity.
    // CHEM11 G3: an entry that specifies stereo matches only models specifying the same configuration; an entry
    // without stereo names the constitution whatever its configuration. Specific entries are tried first.
    public sealed class CompoundCatalog
    {
        readonly List<CompoundDefinition> _compounds;
        readonly List<CompoundDefinition> _matchOrder;

        public CompoundCatalog(IEnumerable<CompoundDefinition> compounds)
        {
            _compounds = new List<CompoundDefinition>(compounds);
            // Most specified stereo units first; ties keep content order.
            _matchOrder = new List<CompoundDefinition>();
            int most = 0;
            foreach (var c in _compounds) most = Math.Max(most, c.Graph.Stereo.Count);
            for (int units = most; units >= 0; units--)
                foreach (var c in _compounds)
                    if (c.Graph.Stereo.Count == units) _matchOrder.Add(c);
        }

        public IReadOnlyList<CompoundDefinition> Compounds => _compounds;

        public CompoundDefinition Find(string id) => _compounds.Find(c => c.Id == id);

        public Recognition Recognize(ModelSnapshot model)
        {
            if (model == null || model.IsEmpty) return new Recognition(RecognitionStatus.Incomplete);

            bool stereoOpen = false;
            foreach (var compound in _matchOrder)
            {
                var mapping = GraphMatcher.FindStereoMatch(model, compound.Graph, out bool open);
                if (mapping != null) return new Recognition(RecognitionStatus.Recognized, compound, mapping);
                stereoOpen |= open;
            }
            if (stereoOpen) return new Recognition(RecognitionStatus.StereoUnspecified);

            // An unrecognized graph is not called impossible or unstable; open sites mean it can still grow.
            return new Recognition(model.HasFreeConnections ? RecognitionStatus.Incomplete : RecognitionStatus.Unsupported);
        }
    }

    // Labeled graph isomorphism by backtracking. Catalog molecules are small.
    public static class GraphMatcher
    {
        public static Dictionary<string, string> FindIsomorphism(MolecularGraph from, MolecularGraph to) =>
            Find(from, to, null);

        // An isomorphism under which every configuration `to` specifies is specified the same way in `from`.
        // Symmetric molecules have several isomorphisms that place stereo units differently, so all are tried.
        // `open` reports a constitution match that fails only because `from` leaves such a unit unspecified.
        public static Dictionary<string, string> FindStereoMatch(MolecularGraph from, MolecularGraph to, out bool open)
        {
            bool anyOpen = false;
            var map = to.Stereo.Count == 0 ? Find(from, to, null) : Find(from, to, m =>
            {
                var fit = StereoRules.Compare(from, to, m);
                if (fit == StereoFit.Open) anyOpen = true;
                return fit == StereoFit.Match;
            });
            open = map == null && anyOpen;
            return map;
        }

        static Dictionary<string, string> Find(MolecularGraph from, MolecularGraph to, Func<Dictionary<string, string>, bool> accept)
        {
            if (from.Atoms.Count != to.Atoms.Count || from.Bonds.Count != to.Bonds.Count) return null;

            var signatureCounts = new Dictionary<(Element, int, int), int>();
            foreach (var a in from.Atoms) Bump(signatureCounts, (a.Element, a.Charge, from.Degree(a.Id)), 1);
            foreach (var a in to.Atoms) Bump(signatureCounts, (a.Element, a.Charge, to.Degree(a.Id)), -1);
            foreach (var count in signatureCounts.Values) if (count != 0) return null;

            var map = new Dictionary<string, string>();
            var used = new HashSet<string>();
            return Extend(from, to, 0, map, used, accept) ? map : null;
        }

        static void Bump(Dictionary<(Element, int, int), int> counts, (Element, int, int) key, int delta)
        {
            counts.TryGetValue(key, out var value);
            counts[key] = value + delta;
        }

        static bool Extend(MolecularGraph from, MolecularGraph to, int index,
            Dictionary<string, string> map, HashSet<string> used, Func<Dictionary<string, string>, bool> accept)
        {
            if (index == from.Atoms.Count) return accept == null || accept(map);
            var atom = from.Atoms[index];
            foreach (var candidate in to.Atoms)
            {
                if (used.Contains(candidate.Id)) continue;
                if (candidate.Element != atom.Element || candidate.Charge != atom.Charge) continue;
                if (from.Degree(atom.Id) != to.Degree(candidate.Id)) continue;
                if (!Consistent(from, to, atom.Id, candidate.Id, map)) continue;

                map[atom.Id] = candidate.Id;
                used.Add(candidate.Id);
                if (Extend(from, to, index + 1, map, used, accept)) return true;
                map.Remove(atom.Id);
                used.Remove(candidate.Id);
            }
            return false;
        }

        static bool Consistent(MolecularGraph from, MolecularGraph to, string a, string b,
            Dictionary<string, string> map)
        {
            foreach (var pair in map)
            {
                // CHEM07: bond order is part of the labeled connectivity; CHEM11 adds bond kind and atom charge.
                if (Edge(from.FindBondBetween(a, pair.Key)) != Edge(to.FindBondBetween(b, pair.Value))) return false;
            }
            return true;
        }

        // 0 = not bonded, 1-3 = covalent order, -1 = ionic association.
        static int Edge(Bond bond) => bond == null ? 0 : bond.Kind == BondKind.Ionic ? -1 : bond.Kind == BondKind.Coordinate ? -2 : bond.Order;
    }
}
