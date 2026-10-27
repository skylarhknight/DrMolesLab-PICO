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

    // Periodic table entry. Only symbols in Element are buildable (CHEM01/CHEM06); the rest are reference-only.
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

        public ReferenceElement(int atomicNumber, string symbol, string name, double atomicMass, string category,
            string standardState, int period, int group, int row, int column, string sourceRef)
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
        }

        public bool TryGetBuildable(out Element element) => Enum.TryParse(Symbol, out element);
    }

    public sealed class CaptionSet
    {
        readonly Dictionary<GuideStep, string> _captions;
        public CaptionSet(IDictionary<GuideStep, string> captions) { _captions = new Dictionary<GuideStep, string>(captions); }
        public string For(GuideStep step) => _captions.TryGetValue(step, out var text) ? text : "";
    }

    // Read-only bundle loaded once at boot.
    public sealed class LabContent
    {
        public IReadOnlyList<ElementCard> Elements { get; }
        public CompoundCatalog Catalog { get; }
        public IReadOnlyList<BehaviorProfile> Profiles { get; }
        public CaptionSet Captions { get; }
        public IReadOnlyList<ReferenceElement> PeriodicTable { get; }

        public LabContent(IReadOnlyList<ElementCard> elements, CompoundCatalog catalog,
            IReadOnlyList<BehaviorProfile> profiles, CaptionSet captions,
            IReadOnlyList<ReferenceElement> periodicTable = null)
        {
            PeriodicTable = periodicTable ?? new ReferenceElement[0];
            Elements = elements;
            Catalog = catalog;
            Profiles = profiles;
            Captions = captions;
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
            return drafts;
        }
    }
}
