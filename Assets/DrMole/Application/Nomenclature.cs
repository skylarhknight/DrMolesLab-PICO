using System;
using System.Collections.Generic;
using System.Linq;
using DrMole.Domain;

namespace DrMole.Application
{
    // Names a finished model the catalog does not know, from naming rules alone (no sourced facts come with it):
    // binary ionic compounds and binary molecular AXn compounds [C15], and coordination complexes [C14]. When an
    // assembly's charges do not balance, Suggestion says which choice would make it neutral.
    public sealed class SystematicName
    {
        public string Name { get; internal set; }
        public string Suggestion { get; internal set; }
    }

    public static class Nomenclature
    {
        static readonly string[] Prefixes = { "", "mono", "di", "tri", "tetra", "penta", "hexa", "hepta", "octa", "nona", "deca" };

        // Anion and ligand names: -ide [C15], ligand -o forms and neutral ligands [C14].
        static readonly Dictionary<Element, string> Ide = new Dictionary<Element, string>
        {
            [Element.H] = "hydride", [Element.C] = "carbide", [Element.N] = "nitride", [Element.P] = "phosphide",
            [Element.O] = "oxide", [Element.S] = "sulfide", [Element.Se] = "selenide", [Element.Te] = "telluride",
            [Element.F] = "fluoride", [Element.Cl] = "chloride", [Element.Br] = "bromide", [Element.I] = "iodide",
            [Element.At] = "astatide",
        };

        static readonly Dictionary<Element, string> AnionLigand = new Dictionary<Element, string>
        {
            [Element.F] = "fluoro", [Element.Cl] = "chloro", [Element.Br] = "bromo", [Element.I] = "iodo", [Element.O] = "oxo",
        };

        // Anionic complexes use the metal stem with -ate; Latin stems as in C14 (ferrate, plumbate, stannate, argentate).
        static readonly Dictionary<Element, string> LatinAte = new Dictionary<Element, string>
        {
            [Element.Fe] = "ferrate", [Element.Pb] = "plumbate", [Element.Sn] = "stannate", [Element.Ag] = "argentate",
            [Element.Cu] = "cuprate", [Element.Au] = "aurate",
        };

        // Nonmetals from more metallic to more nonmetallic: the later element is named second with -ide [C15].
        static readonly Element[] NonmetalOrder =
        {
            Element.B, Element.Si, Element.C, Element.Sb, Element.As, Element.P, Element.N, Element.H, Element.Te,
            Element.Se, Element.S, Element.At, Element.I, Element.Br, Element.Cl, Element.O, Element.F,
        };

        public static SystematicName Name(ModelSnapshot model, Func<Element, string> elementName)
        {
            if (model == null || model.Atoms.Count < 2) return null;
            var analysis = ChemistryAnalysis.Analyze(model);
            if (!analysis.Complete) return null;
            bool coordinate = model.Bonds.Any(b => b.Kind == BondKind.Coordinate);
            bool ionic = model.Bonds.Any(b => b.Kind == BondKind.Ionic);
            if (coordinate) return Complex(model, elementName);
            if (ionic) return Ionic(model, elementName);
            return Molecular(model, elementName);
        }

        // Cation then anion with -ide; a metal with more than one cation in this lab takes its charge as a Roman
        // numeral (iron(III) chloride) [C15].
        static SystematicName Ionic(ModelSnapshot model, Func<Element, string> elementName)
        {
            if (model.Bonds.Any(b => b.Kind != BondKind.Ionic)) return null;
            var cations = model.Atoms.Where(a => a.Charge > 0).ToList();
            var anions = model.Atoms.Where(a => a.Charge < 0).ToList();
            if (cations.Count == 0 || anions.Count == 0) return null;
            if (cations.Select(a => (a.Element, a.Charge)).Distinct().Count() != 1) return null;
            if (anions.Select(a => (a.Element, a.Charge)).Distinct().Count() != 1) return null;
            var cation = cations[0];
            var anion = anions[0];
            if (!Ide.TryGetValue(anion.Element, out var anionName)) return null;
            int net = model.NetCharge;
            if (net != 0) return new SystematicName { Suggestion = Balance(cation, cations.Count, anion, net) };
            return new SystematicName { Name = CationName(cation, elementName) + " " + anionName };
        }

        static string CationName(Atom cation, Func<Element, string> elementName)
        {
            string name = elementName(cation.Element).ToLowerInvariant();
            return LocalStates.Charges(cation.Element).Count(c => c > 0) > 1 ? name + "(" + Roman(cation.Charge) + ")" : name;
        }

        // Which cation charge, or how many more or fewer anions, would make the assembly neutral.
        static string Balance(Atom cation, int cationCount, Atom anion, int net)
        {
            string label = LocalStates.Label(cation.Element, cation.Charge);
            int target = cation.Charge - net / Math.Max(1, cationCount);
            if (net % Math.Max(1, cationCount) == 0 && target > 0 && target != cation.Charge
                && LocalStates.Charges(cation.Element).Contains(target))
                return $"Net charge {Signed(net)}: as {LocalStates.Label(cation.Element, target)} it would be neutral (choose it on the element panel), or add or remove {LocalStates.Label(anion.Element, anion.Charge)}.";
            if (net % anion.Charge == 0)
            {
                int change = net / -anion.Charge;
                string anionLabel = LocalStates.Label(anion.Element, anion.Charge);
                return change > 0
                    ? $"Net charge {Signed(net)}: add {change} more {anionLabel} to balance {label}."
                    : $"Net charge {Signed(net)}: remove {-change} {anionLabel}, or add another {label}.";
            }
            return $"Net charge {Signed(net)}: the charges do not balance yet.";
        }

        // AXn with one central atom bonded to n identical terminal atoms: the more metallic element first, the second
        // with a prefix and -ide; mono- is dropped for the first element and "monooxide" becomes "monoxide" [C15].
        static SystematicName Molecular(ModelSnapshot model, Func<Element, string> elementName)
        {
            var elements = model.Atoms.Select(a => a.Element).Distinct().ToList();
            if (elements.Count != 2 || model.Atoms.Any(a => a.Charge != 0) || elements.Contains(Element.H)) return null;
            Atom center = null;
            foreach (var atom in model.Atoms)
                if (model.Neighbors(atom.Id).Count() == model.Atoms.Count - 1) center = atom;
            if (center == null || model.Atoms.Count(a => a.Element == center.Element) != 1) return null;
            var terminal = elements.First(e => e != center.Element);
            int n = model.Atoms.Count - 1;
            if (n > 10) return null;
            bool centerFirst = MoreMetallic(center.Element, terminal);
            var first = centerFirst ? center.Element : terminal;
            var second = centerFirst ? terminal : center.Element;
            int firstCount = centerFirst ? 1 : n, secondCount = centerFirst ? n : 1;
            if (!Ide.TryGetValue(second, out var ide)) return null;
            string firstName = (firstCount > 1 ? Prefixes[firstCount] : "") + elementName(first).ToLowerInvariant();
            string secondName = Prefixes[secondCount] + ide;
            if (secondName.StartsWith("monoo", StringComparison.Ordinal)) secondName = "mon" + secondName.Substring(4);
            return new SystematicName { Name = firstName + " " + secondName };
        }

        static bool MoreMetallic(Element a, Element b)
        {
            int ia = Array.IndexOf(NonmetalOrder, a), ib = Array.IndexOf(NonmetalOrder, b);
            if (ia >= 0 && ib >= 0) return ia < ib;
            if (ia < 0 && ib >= 0) return true;
            if (ib < 0 && ia >= 0) return false;
            // Two elements outside the list (metals, metalloids, noble gases): farther left, then farther down.
            int ga = ElementData.Group(a), gb = ElementData.Group(b);
            return ga != gb ? ga < gb : ElementData.Period(a) > ElementData.Period(b);
        }

        // One metal center with coordinate-bonded ligands [C14]: ligands alphabetically with multiplying prefixes,
        // then the metal (-ate when the complex is an anion) with its oxidation state; "ion" when charged. A neutral
        // metal halide built from halide ligands alone is named as a binary compound (iron(III) chloride).
        static SystematicName Complex(ModelSnapshot model, Func<Element, string> elementName)
        {
            var centers = model.Atoms.Where(a => model.Accepted(a.Id) > 0 && ConnectionRules.IsMetal(a.Element)).ToList();
            if (centers.Count != 1 || model.Bonds.Any(b => b.Kind == BondKind.Ionic)) return null;
            var metal = centers[0];
            var ligands = new Dictionary<string, int>();
            bool onlyHalide = true;
            Element halide = default;
            foreach (var bond in model.Bonds.Where(b => b.Kind == BondKind.Coordinate && b.AtomB == metal.Id))
            {
                var fragment = Fragment(model, bond.AtomA, metal.Id);
                string ligand = LigandName(model, fragment, bond.AtomA, out bool isHalide);
                if (ligand == null) return null;
                ligands.TryGetValue(ligand, out var count);
                ligands[ligand] = count + 1;
                var donor = model.FindAtom(bond.AtomA).Element;
                if (!isHalide || (onlyHalide && halide != default && halide != donor)) onlyHalide = false;
                halide = donor;
            }
            int net = model.NetCharge;
            if (onlyHalide && net != 0)
                return new SystematicName { Suggestion = HalideBalance(metal, net, ligands.Values.Sum()) };
            if (onlyHalide && Ide.TryGetValue(halide, out var ide))
                return new SystematicName { Name = elementName(metal.Element).ToLowerInvariant() + "(" + Roman(metal.Charge) + ") " + ide };
            var parts = ligands.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (p.Value > 1 ? Prefixes[p.Value] : "") + p.Key);
            string metalName = elementName(metal.Element).ToLowerInvariant();
            if (net < 0) metalName = LatinAte.TryGetValue(metal.Element, out var latin) ? latin : Ate(metalName);
            string name = string.Concat(parts) + metalName + "(" + Roman(metal.Charge) + ")";
            return new SystematicName { Name = net == 0 ? name : name + " ion" };
        }

        static string HalideBalance(Atom metal, int net, int halides)
        {
            int target = metal.Charge - net;
            if (target > 0 && LocalStates.Charges(metal.Element).Contains(target))
                return $"Net charge {Signed(net)}: with {LocalStates.Label(metal.Element, target)} and {halides} halides it would be a neutral halide; or keep it as a complex ion.";
            return $"Net charge {Signed(net)}: a complex ion (no name for charged halide complexes yet).";
        }

        // Atoms of a ligand: the donor and everything reached from it without passing the metal.
        static HashSet<string> Fragment(ModelSnapshot model, string donor, string metal)
        {
            var seen = new HashSet<string> { donor };
            var stack = new Stack<string>();
            stack.Push(donor);
            while (stack.Count > 0)
                foreach (var n in model.Neighbors(stack.Pop()))
                    if (n != metal && seen.Add(n)) stack.Push(n);
            return seen;
        }

        // Ligands this lab names [C14]: halides and oxide (-o), hydroxo, cyano, ammine, aqua, carbonyl.
        static string LigandName(ModelSnapshot model, HashSet<string> fragment, string donorId, out bool halide)
        {
            halide = false;
            var donor = model.FindAtom(donorId);
            var atoms = fragment.Select(model.FindAtom).ToList();
            string formula = string.Concat(atoms.Select(a => a.Element.ToString()).OrderBy(x => x, StringComparer.Ordinal));
            int charge = atoms.Sum(a => a.Charge);
            if (atoms.Count == 1 && AnionLigand.TryGetValue(donor.Element, out var anion) && charge < 0)
            {
                halide = donor.Element != Element.O;
                return anion;
            }
            if (formula == "HO" && charge == -1 && donor.Element == Element.O) return "hydroxo";
            if (formula == "CN" && charge == -1 && donor.Element == Element.C) return "cyano";
            if (formula == "HHHN" && charge == 0 && donor.Element == Element.N) return "ammine";
            if (formula == "HHO" && charge == 0 && donor.Element == Element.O) return "aqua";
            if (formula == "CO" && charge == 0 && donor.Element == Element.C) return "carbonyl";
            return null;
        }

        static string Ate(string metal)
        {
            if (metal.EndsWith("ium", StringComparison.Ordinal)) return metal.Substring(0, metal.Length - 3) + "ate";
            if (metal.EndsWith("um", StringComparison.Ordinal)) return metal.Substring(0, metal.Length - 2) + "ate";
            if (metal.EndsWith("ese", StringComparison.Ordinal)) return metal.Substring(0, metal.Length - 3) + "ate";
            return metal + "ate";
        }

        static string Signed(int value) => value > 0 ? "+" + value : value.ToString();

        public static string Roman(int value)
        {
            if (value == 0) return "0";
            string sign = value < 0 ? "-" : "";
            value = Math.Abs(value);
            string[] numerals = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
            return sign + (value < numerals.Length ? numerals[value] : value.ToString());
        }
    }
}
