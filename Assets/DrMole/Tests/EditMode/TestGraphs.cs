using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;

namespace DrMole.Tests
{
    static class TestGraphs
    {
        public static MolecularGraph Water(string o = "O1", string h1 = "H1", string h2 = "H2") =>
            new MolecularGraph(
                new[] { new Atom(o, Element.O), new Atom(h1, Element.H), new Atom(h2, Element.H) },
                new[] { new Bond("OH1", o, h1), new Bond("OH2", o, h2) });

        public static CompoundDefinition WaterCompound(ReviewState state = ReviewState.Verified) =>
            new CompoundDefinition("water", "Water", Water(),
                new Conformer("angstrom", new Dictionary<string, Vec3>
                {
                    ["O1"] = new Vec3(0, 0, 0),
                    ["H1"] = new Vec3(0.7574, -0.5867, 0),
                    ["H2"] = new Vec3(-0.7574, -0.5867, 0),
                }),
                "water-lv", new[] { "S15" }, state);

        public static BehaviorProfile WaterProfile(ReviewState state = ReviewState.Verified) =>
            new BehaviorProfile("water-lv", 1, BehaviorProfile.LiquidVaporKind, 283.15, 383.15, 101325, 373.17, 0.5,
                new Dictionary<string, Conditions> { ["room"] = new Conditions(298.15, 101325) },
                null, new[] { "S14" }, state);

        // Adds atoms through the editor and returns their ids.
        public static string[] AddAtoms(GraphEditor editor, params Element[] elements)
        {
            var ids = new string[elements.Length];
            for (int i = 0; i < elements.Length; i++)
                ids[i] = editor.Apply(new GraphCommand.AddAtom(elements[i]), editor.Current.Revision).CreatedIds[0];
            return ids;
        }

        // Adds atoms in explicit charge states (CHEM11 ions) and returns their ids.
        public static string[] AddIons(GraphEditor editor, params (Element element, int charge)[] atoms)
        {
            var ids = new string[atoms.Length];
            for (int i = 0; i < atoms.Length; i++)
                ids[i] = editor.Apply(new GraphCommand.AddAtom(atoms[i].element, atoms[i].charge), editor.Current.Revision).CreatedIds[0];
            return ids;
        }

        public static EditResult Bond(GraphEditor editor, string a, string b) =>
            editor.Apply(new GraphCommand.AddBond(a, b), editor.Current.Revision);

        public static ModelSnapshot BuildWater(GraphEditor editor)
        {
            var ids = AddAtoms(editor, Element.O, Element.H, Element.H);
            Bond(editor, ids[0], ids[1]);
            Bond(editor, ids[0], ids[2]);
            return editor.Current.ComponentOf(ids[0]);
        }

        public static SampleService Samples(ContentPolicy policy = null, ReviewState state = ReviewState.Verified) =>
            new SampleService(new CompoundCatalog(new[] { WaterCompound(state) }), new[] { WaterProfile(state) },
                policy ?? new ContentPolicy(allowDraft: false));
    }
}
