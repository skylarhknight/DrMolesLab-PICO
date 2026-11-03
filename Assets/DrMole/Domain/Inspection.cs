using System;
using System.Collections.Generic;

namespace DrMole.Domain
{
    public enum BondPolarity { Nonpolar, Polar, Ionic, Unknown }
    public enum MolecularPolarity { Nonpolar, Polar, Unknown }

    // F06 Why Lens: model-derived explanation of one connected structure, independent of naming (CHEMISTRY
    // "Electron bookkeeping", "Local geometry", "Polarity and attractions"). Everything here is qualitative:
    // no partial charges, dipole magnitudes or energies are produced.
    public sealed class Inspection
    {
        public sealed class Center
        {
            public string AtomId;
            public ShapeClass Shape;
            public int LonePairs;
            public GeometrySupport Support;
            // Neighbor pairs (a, b) about this center and the angle a-center-b measured on the pose, in degrees.
            public List<(string a, string b, double degrees)> Angles = new List<(string, string, double)>();
        }

        public sealed class BondInfo
        {
            public string BondId;
            public BondPolarity Polarity;
            // Electronegativity difference, or NaN when a value is missing.
            public double Difference;
            // The more electronegative end of a polar bond (the delta-minus atom); null otherwise.
            public string NegativeEnd;
        }

        public List<Center> Centers { get; } = new List<Center>();
        public List<BondInfo> Bonds { get; } = new List<BondInfo>();
        // Unit directions of each atom's lone pairs, for complete atoms with a supported shape.
        public Dictionary<string, List<Vec3>> LonePairDirections { get; } = new Dictionary<string, List<Vec3>>();
        public MolecularPolarity Polarity { get; internal set; }
        // Why polarity is Unknown; empty otherwise.
        public string PolarityReason { get; internal set; } = "";
        // Attractions this structure can take part in (CHEMISTRY "Polarity and attractions", C08).
        public bool Dispersion { get; internal set; }
        public bool DipoleDipole { get; internal set; }
        public List<string> HydrogenBondDonors { get; } = new List<string>();
        // Donor H -> the N/O/F atom it is bonded to (needed for the donor-H...acceptor angle).
        public Dictionary<string, string> DonorOf { get; } = new Dictionary<string, string>();
        public List<string> HydrogenBondAcceptors { get; } = new List<string>();
    }

    public static class ModelInspection
    {
        // A group of like vectors cancels when its sum is below this fraction of its count (unit vectors).
        const double CancelTolerance = 0.1;

        // pose: atom id -> position (any consistent length unit). electronegativity: Pauling value, negative when
        // unknown. settled: false while the geometry is still being solved; shape-dependent results are then Unknown.
        public static Inspection Inspect(MolecularGraph graph, IReadOnlyDictionary<string, Vec3> pose,
            Func<Element, double> electronegativity, GeometryParameters parameters, bool settled)
        {
            var result = new Inspection();
            var analysis = ChemistryAnalysis.Analyze(graph);
            bool ionic = false;

            foreach (var atom in graph.Atoms)
            {
                var info = analysis.Atom(atom.Id);
                var neighbors = Covalent(graph, atom.Id);
                if (neighbors.Count >= 2)
                {
                    var center = new Inspection.Center
                    {
                        AtomId = atom.Id, Shape = info.Shape, LonePairs = Math.Max(0, info.LonePairs), Support = info.Support,
                    };
                    for (int i = 0; i < neighbors.Count; i++)
                        for (int j = i + 1; j < neighbors.Count; j++)
                            center.Angles.Add((neighbors[i], neighbors[j], Angle(pose, neighbors[i], atom.Id, neighbors[j])));
                    result.Centers.Add(center);
                }
                if (info.Complete && info.LonePairs > 0 && info.Support != GeometrySupport.Unsupported)
                    result.LonePairDirections[atom.Id] = LonePairs(pose, atom.Id, neighbors, info.LonePairs);
            }

            bool missing = false;
            foreach (var bond in graph.Bonds)
            {
                var b = new Inspection.BondInfo { BondId = bond.Id, Difference = double.NaN };
                if (bond.Kind == BondKind.Ionic)
                {
                    b.Polarity = BondPolarity.Ionic;
                    ionic = true;
                }
                else
                {
                    var ea = electronegativity(graph.FindAtom(bond.AtomA).Element);
                    var eb = electronegativity(graph.FindAtom(bond.AtomB).Element);
                    if (!(ea >= 0) || !(eb >= 0)) { b.Polarity = BondPolarity.Unknown; missing = true; }
                    else
                    {
                        b.Difference = Math.Abs(ea - eb);
                        b.Polarity = b.Difference >= parameters.PolarBondDifference ? BondPolarity.Polar : BondPolarity.Nonpolar;
                        if (b.Polarity == BondPolarity.Polar) b.NegativeEnd = ea > eb ? bond.AtomA : bond.AtomB;
                    }
                }
                result.Bonds.Add(b);
            }

            result.Dispersion = !ionic;
            if (ionic) result.PolarityReason = "Ionic formula unit: molecular polarity does not apply.";
            else if (!settled) result.PolarityReason = "Shape still settling.";
            else if (!analysis.Complete) result.PolarityReason = "Open connection sites: the structure is not finished.";
            else if (analysis.Support == GeometrySupport.Unsupported) result.PolarityReason = "Shape not covered by the model.";
            else if (missing) result.PolarityReason = "An electronegativity value is missing.";
            result.Polarity = result.PolarityReason.Length > 0 ? MolecularPolarity.Unknown : Polarity(graph, pose, result);
            result.DipoleDipole = result.Polarity == MolecularPolarity.Polar;

            if (!ionic)
                foreach (var atom in graph.Atoms)
                {
                    var info = analysis.Atom(atom.Id);
                    if (atom.Element == Element.H)
                    {
                        var n = Covalent(graph, atom.Id);
                        if (n.Count == 1 && HydrogenBondPartner(graph.FindAtom(n[0]).Element))
                        {
                            result.HydrogenBondDonors.Add(atom.Id);
                            result.DonorOf[atom.Id] = n[0];
                        }
                    }
                    else if (HydrogenBondPartner(atom.Element) && info.Complete && info.LonePairs > 0)
                        result.HydrogenBondAcceptors.Add(atom.Id);
                }
            return result;
        }

        // Geometric hydrogen-bond test for an eligible donor D-H and acceptor A (one shared frame, angstrom): H...A
        // shorter than the sum of their van der Waals radii [C12] and angle D-H...A at least the minimum [C13].
        public static bool HydrogenBond(Vec3 donor, Vec3 hydrogen, Vec3 acceptor, Element acceptorElement,
            GeometryParameters parameters, out double distance, out double angle)
        {
            distance = Length(Sub(acceptor, hydrogen));
            var pose = new Dictionary<string, Vec3> { ["d"] = donor, ["h"] = hydrogen, ["a"] = acceptor };
            angle = Angle(pose, "d", "h", "a");
            double limit = parameters.VanDerWaalsRadius(Element.H) + parameters.VanDerWaalsRadius(acceptorElement);
            return distance < limit && angle >= parameters.HydrogenBondMinAngle;
        }

        // C08: hydrogen bonds form between H bonded to N, O or F and a lone pair on N, O or F.
        static bool HydrogenBondPartner(Element e) => e == Element.N || e == Element.O || e == Element.F;

        // Qualitative symmetry test [C01]: polar bonds (positive to negative end, grouped by element pair) and lone
        // pairs (grouped by host element) are unit vectors; a molecule is nonpolar only if every group cancels.
        // Magnitudes are never estimated, so weak polarity from nearly nonpolar bonds can be missed.
        static MolecularPolarity Polarity(MolecularGraph graph, IReadOnlyDictionary<string, Vec3> pose, Inspection inspection)
        {
            var groups = new Dictionary<string, (Vec3 sum, int count)>();
            void Add(string key, Vec3 v)
            {
                groups.TryGetValue(key, out var g);
                groups[key] = (new Vec3(g.sum.X + v.X, g.sum.Y + v.Y, g.sum.Z + v.Z), g.count + 1);
            }
            foreach (var b in inspection.Bonds)
            {
                if (b.Polarity != BondPolarity.Polar) continue;
                var bond = graph.FindBond(b.BondId);
                var negative = b.NegativeEnd;
                var positive = bond.Other(negative);
                var v = Unit(Sub(pose[negative], pose[positive]));
                Add("b:" + graph.FindAtom(positive).Element + ">" + graph.FindAtom(negative).Element, v);
            }
            foreach (var pair in inspection.LonePairDirections)
                foreach (var d in pair.Value) Add("e:" + graph.FindAtom(pair.Key).Element, d);
            foreach (var g in groups.Values)
                if (Length(g.sum) > CancelTolerance * g.count) return MolecularPolarity.Polar;
            return MolecularPolarity.Nonpolar;
        }

        // Lone pairs occupy the remaining local domain directions (same VSEPR placement as the solver's free sites).
        static List<Vec3> LonePairs(IReadOnlyDictionary<string, Vec3> pose, string atomId, List<string> neighbors, int lonePairs)
        {
            var x = pose[atomId];
            var directions = new List<Vec3>();
            foreach (var n in neighbors) directions.Add(Unit(Sub(pose[n], x)));
            int domains = neighbors.Count + lonePairs;
            var found = new List<Vec3>();
            for (int i = 0; i < lonePairs; i++)
            {
                var site = Unit(GeometryParameters.FreeSite(directions, domains, new Vec3(0, 1, 0)));
                found.Add(site);
                directions.Add(site);
            }
            return found;
        }

        // Angle a-x-b in degrees; NaN when an atom is missing or coincident.
        public static double Angle(IReadOnlyDictionary<string, Vec3> pose, string a, string x, string b)
        {
            if (!pose.TryGetValue(a, out var pa) || !pose.TryGetValue(x, out var px) || !pose.TryGetValue(b, out var pb)) return double.NaN;
            var u = Sub(pa, px);
            var v = Sub(pb, px);
            double norm = Length(u) * Length(v);
            if (norm < 1e-12) return double.NaN;
            double c = Math.Max(-1, Math.Min(1, (u.X * v.X + u.Y * v.Y + u.Z * v.Z) / norm));
            return Math.Acos(c) * 180 / Math.PI;
        }

        static List<string> Covalent(MolecularGraph graph, string atomId)
        {
            var list = new List<string>();
            foreach (var bond in graph.Bonds)
                if (bond.Kind == BondKind.Covalent && bond.Touches(atomId)) list.Add(bond.Other(atomId));
            list.Sort(string.CompareOrdinal);
            return list;
        }

        static Vec3 Sub(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static double Length(Vec3 v) => Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        static Vec3 Unit(Vec3 v)
        {
            double l = Length(v);
            return l < 1e-12 ? new Vec3(0, 0, 0) : new Vec3(v.X / l, v.Y / l, v.Z / l);
        }
    }
}
