using System.Collections.Generic;

namespace DrMole.Domain
{
    public enum StructureRelation
    {
        Identical,          // same atoms, connections and specified arrangement
        MirrorImages,       // enantiomers: every stereocenter inverted, and not superimposable
        Stereoisomers,      // same connections, different arrangement that is not a mirror image (e.g. cis/trans)
        StructuralIsomers,  // same formula, different connections
        Different,          // different formulas
    }

    // F07: how two structures relate, from labeled connectivity and specified stereo only (never poses or names).
    public static class StructureComparison
    {
        public static StructureRelation Relate(ModelSnapshot a, ModelSnapshot b)
        {
            if (a.Formula() != b.Formula() || Charge(a) != Charge(b)) return StructureRelation.Different;
            if (GraphMatcher.FindIsomorphism(a, b) == null) return StructureRelation.StructuralIsomers;
            if (Same(a, b)) return StructureRelation.Identical;
            // Only tetrahedral centers change handedness in a mirror; a C=C keeps its cis/trans arrangement.
            var mirrored = MirrorImage(b);
            if (mirrored.Stereo.Count > 0 && HasCenter(b) && Same(a, mirrored)) return StructureRelation.MirrorImages;
            return StructureRelation.Stereoisomers;
        }

        // Both directions, so neither graph's specified stereo goes unchecked.
        static bool Same(MolecularGraph a, MolecularGraph b) =>
            a.Stereo.Count == b.Stereo.Count && GraphMatcher.FindStereoMatch(a, b, out _) != null && GraphMatcher.FindStereoMatch(b, a, out _) != null;

        static bool HasCenter(MolecularGraph graph)
        {
            foreach (var spec in graph.Stereo) if (spec.Kind == StereoKind.Tetrahedral) return true;
            return false;
        }

        static int Charge(MolecularGraph graph)
        {
            int charge = 0;
            foreach (var atom in graph.Atoms) charge += atom.Charge;
            return charge;
        }

        // The mirror image: the same atoms and bonds with every tetrahedral center inverted.
        public static ModelSnapshot MirrorImage(MolecularGraph graph)
        {
            var stereo = new List<StereoSpec>();
            foreach (var spec in graph.Stereo) stereo.Add(spec.Kind == StereoKind.Tetrahedral ? spec.Mirrored() : spec);
            return new ModelSnapshot(graph.Atoms, graph.Bonds, stereo);
        }

        public static string Describe(StructureRelation relation)
        {
            switch (relation)
            {
                case StructureRelation.Identical: return "The same compound.";
                case StructureRelation.MirrorImages:
                    return "Mirror images (enantiomers): the same atoms and connections, opposite handedness. They cannot be laid on top of each other.";
                case StructureRelation.Stereoisomers:
                    return "Stereoisomers: the same atoms and connections, arranged differently in space.";
                case StructureRelation.StructuralIsomers:
                    return "Structural isomers: the same atoms, connected differently.";
                default: return "Different formulas: different atoms.";
            }
        }
    }
}
