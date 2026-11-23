using System;
using System.Collections.Generic;
using DrMole.Domain;

namespace DrMole.Application
{
    public sealed class ElementCard
    {
        public Element Element { get; }
        public string Name { get; }
        public int AtomicNumber { get; }
        public double AtomicMass { get; }
        public string SourceRef { get; }

        public ElementCard(Element element, string name, int atomicNumber, double atomicMass, string sourceRef)
        {
            Element = element;
            Name = name;
            AtomicNumber = atomicNumber;
            AtomicMass = atomicMass;
            SourceRef = sourceRef;
        }
    }

    // Periodic table entry. Symbols in Element are buildable (now every element); anything else would be reference-only.
    public sealed class ReferenceElement
    {
        public int AtomicNumber { get; }
        public string Symbol { get; }
        public string Name { get; }
        public double AtomicMass { get; }
        public string Category { get; }
        public string StandardState { get; }
        public int Period { get; }
        public int Group { get; }
        public int Row { get; }
        public int Column { get; }
        public string SourceRef { get; }
        public ElementFacts Facts { get; }

        // Most common isotope, approximated from the standard atomic mass (simplified Bohr model).
        public int NeutronCount => Math.Max(0, (int)Math.Round(AtomicMass) - AtomicNumber);

        public ReferenceElement(int atomicNumber, string symbol, string name, double atomicMass, string category,
            string standardState, int period, int group, int row, int column, string sourceRef, ElementFacts facts = null)
        {
            AtomicNumber = atomicNumber;
            Symbol = symbol;
            Name = name;
            AtomicMass = atomicMass;
            Category = category;
            StandardState = standardState;
            Period = period;
            Group = group;
            Row = row;
            Column = column;
            SourceRef = sourceRef;
            Facts = facts ?? new ElementFacts(null, ElectronShells.FromAtomicNumber(atomicNumber), -1, -1, -1, -1, null, -1);
        }

        public bool TryGetBuildable(out Element element) => Enum.TryParse(Symbol, out element);
    }

    // Element panel facts from the same source as the table row. Negative numbers mean unknown;
    // YearDiscovered 0 means known since antiquity.
    public sealed class ElementFacts
    {
        public string ElectronConfiguration { get; }
        public IReadOnlyList<int> Shells { get; }
        public double Electronegativity { get; }
        public double MeltingPointK { get; }
        public double BoilingPointK { get; }
        public double Density { get; }
        public string OxidationStates { get; }
        public int YearDiscovered { get; }

        public ElementFacts(string electronConfiguration, int[] shells, double electronegativity, double meltingPointK,
            double boilingPointK, double density, string oxidationStates, int yearDiscovered)
        {
            ElectronConfiguration = electronConfiguration ?? "";
            Shells = shells;
            Electronegativity = electronegativity;
            MeltingPointK = meltingPointK;
            BoilingPointK = boilingPointK;
            Density = density;
            OxidationStates = oxidationStates ?? "";
            YearDiscovered = yearDiscovered;
        }
    }

    public sealed class CaptionSet
    {
        readonly Dictionary<GuideStep, string> _captions;
        public CaptionSet(IDictionary<GuideStep, string> captions) { _captions = new Dictionary<GuideStep, string>(captions); }
        public string For(GuideStep step) => _captions.TryGetValue(step, out var text) ? text : "";
    }

    // F10 objective kinds; each completes only from a committed application event (CONTRACTS experiment library).
    public enum ObjectiveKind
    {
        Build,   // a workspace model is recognized as the compound
        Sample,  // a sample of the compound exists (optionally in a given phase)
        Compare, // samples of every listed compound exist at once
        Lens,    // the Why Lens is used while a sample of the compound exists
        Save,    // a discovery is saved
        React,   // the objective's reaction is run at the reaction station
    }

    public sealed class ExperimentObjective
    {
        public const int HintLevels = 3;

        public string Id { get; }
        public ObjectiveKind Kind { get; }
        public IReadOnlyList<string> Compounds { get; }
        // Sample objectives only: the sample must be in this phase (heating water to vapor).
        public Phase? Phase { get; }
        // React objectives only: the reaction that must be run.
        public string Reaction { get; }
        public string Text { get; }
        // Progressive help: each level is more detailed than the last.
        public IReadOnlyList<string> Hints { get; }

        public ExperimentObjective(string id, ObjectiveKind kind, IReadOnlyList<string> compounds, Phase? phase,
            string text, IReadOnlyList<string> hints, string reaction = null)
        {
            Id = id;
            Kind = kind;
            Compounds = compounds ?? new string[0];
            Phase = phase;
            Reaction = reaction;
            Text = text;
            Hints = hints ?? new string[0];
        }
    }

    // F10 guided investigation. Prerequisites suggest an order; they never lock an experiment or the sandbox.
    public sealed class Experiment
    {
        public string Id { get; }
        public string Title { get; }
        public string Question { get; }
        public IReadOnlyList<string> Prerequisites { get; }
        public bool Challenge { get; }
        public IReadOnlyList<ExperimentObjective> Objectives { get; }
        public string Explanation { get; }
        public IReadOnlyList<string> SourceRefs { get; }
        public ReviewState ReviewState { get; }
        public Verification Verification { get; }

        public Experiment(string id, string title, string question, IReadOnlyList<string> prerequisites, bool challenge,
            IReadOnlyList<ExperimentObjective> objectives, string explanation, IReadOnlyList<string> sourceRefs,
            ReviewState reviewState, Verification verification = null)
        {
            Id = id;
            Title = title;
            Question = question;
            Prerequisites = prerequisites ?? new string[0];
            Challenge = challenge;
            Objectives = objectives;
            Explanation = explanation;
            SourceRefs = sourceRefs ?? new string[0];
            ReviewState = reviewState;
            Verification = verification;
        }
    }

    public sealed class ReactionTerm
    {
        public string CompoundId { get; }
        public int Count { get; }
        public ReactionTerm(string compoundId, int count)
        {
            CompoundId = compoundId;
            Count = count;
        }
    }

    // F11 authored transformation: explicit reactant and product compounds with counts. The loader proves
    // that atoms of each element and total ion charge are the same on both sides.
    public sealed class Reaction
    {
        public string Id { get; }
        public string Title { get; }
        public IReadOnlyList<ReactionTerm> Reactants { get; }
        public IReadOnlyList<ReactionTerm> Products { get; }
        public string Explanation { get; }
        public IReadOnlyList<string> SourceRefs { get; }
        public ReviewState ReviewState { get; }
        public Verification Verification { get; }

        public Reaction(string id, string title, IReadOnlyList<ReactionTerm> reactants, IReadOnlyList<ReactionTerm> products,
            string explanation, IReadOnlyList<string> sourceRefs, ReviewState reviewState, Verification verification = null)
        {
            Id = id;
            Title = title;
            Reactants = reactants;
            Products = products;
            Explanation = explanation;
            SourceRefs = sourceRefs ?? new string[0];
            ReviewState = reviewState;
            Verification = verification;
        }
    }

    // Read-only bundle loaded once at boot.
    public sealed class LabContent
    {
        public IReadOnlyList<ElementCard> Elements { get; }
        public CompoundCatalog Catalog { get; }
        public IReadOnlyList<BehaviorProfile> Profiles { get; }
        public CaptionSet Captions { get; }
        public IReadOnlyList<ReferenceElement> PeriodicTable { get; }
        public IReadOnlyList<Experiment> Experiments { get; }
        public IReadOnlyList<Reaction> Reactions { get; }
        // Geometry environment parameters (CHEM11 G2); null only for content parsed without a parameter file.
        public GeometryParameters Geometry { get; }
        // Review state of each whole-file data source (periodic table, geometry parameters) parsed with the content.
        public IReadOnlyList<(string file, ReviewState state)> DataFiles { get; }

        public LabContent(IReadOnlyList<ElementCard> elements, CompoundCatalog catalog,
            IReadOnlyList<BehaviorProfile> profiles, CaptionSet captions,
            IReadOnlyList<ReferenceElement> periodicTable = null, IReadOnlyList<Experiment> experiments = null,
            IReadOnlyList<Reaction> reactions = null, GeometryParameters geometry = null,
            IReadOnlyList<(string file, ReviewState state)> dataFiles = null)
        {
            DataFiles = dataFiles ?? new (string, ReviewState)[0];
            Geometry = geometry;
            PeriodicTable = periodicTable ?? new ReferenceElement[0];
            Experiments = experiments ?? new Experiment[0];
            Reactions = reactions ?? new Reaction[0];
            Elements = elements;
            Catalog = catalog;
            Profiles = profiles;
            Captions = captions;
        }

        // Pauling electronegativity from the periodic-table facts (S18); negative when unknown.
        public double Electronegativity(Element element)
        {
            var symbol = element.ToString();
            foreach (var e in PeriodicTable)
                if (e.Symbol == symbol) return e.Facts?.Electronegativity ?? -1;
            return -1;
        }

                public Experiment FindExperiment(string id)
        {
            foreach (var e in Experiments)
                if (e.Id == id) return e;
            return null;
        }

        public Reaction FindReaction(string id)
        {
            foreach (var r in Reactions)
                if (r.Id == id) return r;
            return null;
        }

        public ElementCard Card(Element element)
        {
            foreach (var card in Elements)
                if (card.Element == element) return card;
            return null;
        }

        public BehaviorProfile Profile(string id)
        {
            foreach (var p in Profiles)
                if (p.Id == id) return p;
            return null;
        }

        // Release builds refuse to ship any experiment backed by Draft content.
        public List<string> DraftEntries()
        {
            var drafts = new List<string>();
            foreach (var c in Catalog.Compounds)
                if (c.ReviewState == ReviewState.Draft) drafts.Add("compound:" + c.Id);
            foreach (var p in Profiles)
                if (p.ReviewState == ReviewState.Draft) drafts.Add("profile:" + p.Id);
            foreach (var e in Experiments)
                if (e.ReviewState == ReviewState.Draft) drafts.Add("experiment:" + e.Id);
            foreach (var r in Reactions)
                if (r.ReviewState == ReviewState.Draft) drafts.Add("reaction:" + r.Id);
            foreach (var f in DataFiles)
                if (f.state == ReviewState.Draft) drafts.Add("file:" + f.file);
            return drafts;
        }
    }
}
