using System;
using System.Collections.Generic;
using DrMole.Domain;

namespace DrMole.Application
{
    // Atom and charge accounting for one side of a reaction, from the catalog graphs.
    public sealed class ReactionSide
    {
        // Element -> atom count, in first-seen order of the terms.
        public IReadOnlyDictionary<Element, int> Atoms { get; }
        public IReadOnlyList<Element> Order { get; }
        public int Charge { get; }

        public ReactionSide(IReadOnlyDictionary<Element, int> atoms, IReadOnlyList<Element> order, int charge)
        {
            Atoms = atoms;
            Order = order;
            Charge = charge;
        }

        public int Count(Element element) => Atoms.TryGetValue(element, out var n) ? n : 0;
    }

    public static class ReactionLedger
    {
        // The bundled font's static atlas has no arrow glyph; dynamic fallback glyphs can drop out at runtime.
        public const string Arrow = "\u2014\u203a";

        public static ReactionSide Tally(IReadOnlyList<ReactionTerm> terms, CompoundCatalog catalog)
        {
            var atoms = new Dictionary<Element, int>();
            var order = new List<Element>();
            int charge = 0;
            foreach (var term in terms)
            {
                var compound = catalog.Find(term.CompoundId);
                if (compound == null) continue;
                foreach (var atom in compound.Graph.Atoms)
                {
                    if (!atoms.ContainsKey(atom.Element))
                    {
                        atoms[atom.Element] = 0;
                        order.Add(atom.Element);
                    }
                    atoms[atom.Element] += term.Count;
                }
                charge += compound.Graph.NetCharge * term.Count;
            }
            return new ReactionSide(atoms, order, charge);
        }

        // Every element and the total charge match on both sides (conservation of matter).
        public static bool Balanced(Reaction reaction, CompoundCatalog catalog, out string detail)
        {
            var left = Tally(reaction.Reactants, catalog);
            var right = Tally(reaction.Products, catalog);
            foreach (var element in Union(left, right))
                if (left.Count(element) != right.Count(element))
                {
                    detail = $"{element}: {left.Count(element)} in reactants, {right.Count(element)} in products.";
                    return false;
                }
            if (left.Charge != right.Charge)
            {
                detail = $"charge {left.Charge} in reactants, {right.Charge} in products.";
                return false;
            }
            detail = null;
            return true;
        }

        public static List<Element> Union(ReactionSide left, ReactionSide right)
        {
            var all = new List<Element>(left.Order);
            foreach (var e in right.Order) if (!all.Contains(e)) all.Add(e);
            return all;
        }

        // "2 H<sub>2</sub> + O<sub>2</sub> —› 2 H<sub>2</sub>O" (TMP rich text)
        public static string Equation(Reaction reaction, CompoundCatalog catalog) =>
            Side(reaction.Reactants, catalog) + " " + Arrow + " " + Side(reaction.Products, catalog);

        static string Side(IReadOnlyList<ReactionTerm> terms, CompoundCatalog catalog)
        {
            var parts = new List<string>();
            foreach (var term in terms)
            {
                var compound = catalog.Find(term.CompoundId);
                var formula = compound != null ? Formula(compound) : term.CompoundId;
                parts.Add(term.Count > 1 ? term.Count + " " + formula : formula);
            }
            return string.Join(" + ", parts);
        }

        // Conventional formulas for the authored equations. Graph formulas remain canonical Hill-order identities.
        public static string Formula(CompoundDefinition compound)
        {
            if (compound == null) return "";
            string formula;
            switch (compound.Id)
            {
                case "ammonia": formula = "NH3"; break;
                case "sodium-hydroxide": formula = "NaOH"; break;
                case "hydrogen-chloride": formula = "HCl"; break;
                case "sodium-chloride": formula = "NaCl"; break;
                default: formula = new ModelSnapshot(compound.Graph.Atoms, compound.Graph.Bonds).Formula(); break;
            }
            return Subscripts(formula);
        }

        // TMP rich text: the bundled font has no Unicode subscript digits.
        public static string Subscripts(string formula) =>
            System.Text.RegularExpressions.Regex.Replace(formula, "[0-9]+", "<sub>$0</sub>");
    }

    public sealed class ReactionOutcome
    {
        public bool Ok { get; }
        public string Detail { get; }
        // Product compounds in the order they were added, with each one's source -> workspace atom ids.
        public IReadOnlyList<CompoundDefinition> Products { get; }
        public IReadOnlyList<IReadOnlyDictionary<string, string>> IdMaps { get; }

        public ReactionOutcome(bool ok, string detail, IReadOnlyList<CompoundDefinition> products = null,
            IReadOnlyList<IReadOnlyDictionary<string, string>> idMaps = null)
        {
            Ok = ok;
            Detail = detail;
            Products = products ?? new CompoundDefinition[0];
            IdMaps = idMaps ?? new IReadOnlyDictionary<string, string>[0];
        }
    }

    // F11: runs authored reactions on recognized workspace models. Reactants are removed and new product
    // models added in one graph revision (one Undo). Samples are independent and are never changed.
    public sealed class ReactionService
    {
        readonly GraphEditor _editor;
        readonly LabContent _content;

        public event Action<string> ReactionRun;

        public ReactionService(GraphEditor editor, LabContent content)
        {
            _editor = editor;
            _content = content;
        }

        // Picks exactly each reactant's count from the recognized candidates; extra models are left alone.
        // Returns false with the shortfall (compound id -> how many more) when something is missing.
        public bool Match(Reaction reaction, IEnumerable<ModelSnapshot> candidates, out List<ModelSnapshot> chosen,
            out Dictionary<string, int> missing)
        {
            var byCompound = new Dictionary<string, List<ModelSnapshot>>();
            foreach (var model in candidates)
            {
                var recognition = _content.Catalog.Recognize(model);
                if (recognition.Status != RecognitionStatus.Recognized) continue;
                if (!byCompound.TryGetValue(recognition.Compound.Id, out var list))
                    byCompound[recognition.Compound.Id] = list = new List<ModelSnapshot>();
                list.Add(model);
            }
            chosen = new List<ModelSnapshot>();
            missing = new Dictionary<string, int>();
            foreach (var term in reaction.Reactants)
            {
                byCompound.TryGetValue(term.CompoundId, out var list);
                int have = list?.Count ?? 0;
                for (int i = 0; i < Math.Min(have, term.Count); i++) chosen.Add(list[i]);
                if (have < term.Count) missing[term.CompoundId] = term.Count - have;
            }
            return missing.Count == 0;
        }

        // "1 more oxygen, 2 more hydrogen"
        public string Describe(Dictionary<string, int> missing)
        {
            var parts = new List<string>();
            foreach (var pair in missing)
            {
                var name = _content.Catalog.Find(pair.Key)?.DisplayName ?? pair.Key;
                parts.Add($"{pair.Value} more {name.ToLowerInvariant()}");
            }
            return string.Join(", ", parts);
        }

        public ReactionOutcome Run(Reaction reaction, IEnumerable<ModelSnapshot> candidates)
        {
            if (reaction == null) return new ReactionOutcome(false, "No reaction selected.");
            if (!Match(reaction, candidates, out var chosen, out var missing))
                return new ReactionOutcome(false, "Needs " + Describe(missing) + ".");

            var remove = new List<string>();
            foreach (var model in chosen)
                foreach (var atom in model.Atoms) remove.Add(atom.Id);
            var products = new List<CompoundDefinition>();
            var graphs = new List<MolecularGraph>();
            foreach (var term in reaction.Products)
            {
                var compound = _content.Catalog.Find(term.CompoundId);
                if (compound == null) return new ReactionOutcome(false, $"Missing content: {term.CompoundId}.");
                for (int i = 0; i < term.Count; i++)
                {
                    products.Add(compound);
                    graphs.Add(compound.Graph);
                }
            }
            var result = _editor.Apply(new GraphCommand.Replace(remove, graphs), _editor.Current.Revision);
            if (!result.Ok) return new ReactionOutcome(false, result.Detail);
            ReactionRun?.Invoke(reaction.Id);
            return new ReactionOutcome(true, null, products, result.IdMaps);
        }
    }
}
