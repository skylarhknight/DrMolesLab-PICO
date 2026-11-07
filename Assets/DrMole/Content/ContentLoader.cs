using System;
using System.Collections.Generic;
using DrMole.Application;
using DrMole.Domain;
using UnityEngine;

namespace DrMole.Content
{
    public sealed class ContentException : Exception
    {
        public ContentException(string message) : base(message) { }
    }

    // Parses bundled JSON into immutable domain definitions and rejects anything malformed.
    public static class ContentLoader
    {
        public const string ResourcePath = "DrMoleContent/lab-content";
        public const string PeriodicTablePath = "DrMoleContent/periodic-table";
        public const string GeometryPath = "DrMoleContent/geometry-parameters";
        // Geometry parameter file schema (CHEM11 G2); the parameter set's own version is GeometryParameters.Version.
        public const int GeometrySchema = 1;
        // Periodic table schema.
        public const int SupportedSchema = 1;
        // Content schema 2 (CHEM11): explicit atom charges and bond kinds. Schema 1 content stores ionic links as
        // metal bonds whose order is the charge transferred and is migrated on load like a legacy save.
        public const int ContentSchema = 2;
        public const int LegacyContentSchema = 1;

        public static LabContent LoadBundled()
        {
            return Parse(LoadText(ResourcePath), LoadText(PeriodicTablePath), LoadText(GeometryPath));
        }

        static string LoadText(string path)
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null) throw new ContentException($"Missing content resource '{path}'.");
            return asset.text;
        }

        public static LabContent Parse(string json, string periodicTableJson = null, string geometryJson = null)
        {
            ContentFile file;
            try { file = JsonUtility.FromJson<ContentFile>(json); }
            catch (ArgumentException e) { throw new ContentException("Content JSON is malformed: " + e.Message); }
            if (file == null) throw new ContentException("Content JSON is empty.");
            if (file.schemaVersion != ContentSchema && file.schemaVersion != LegacyContentSchema)
                throw new ContentException($"Unsupported content schema {file.schemaVersion}.");
            bool legacy = file.schemaVersion == LegacyContentSchema;

            var elements = new List<ElementCard>();
            foreach (var e in file.elements ?? new ElementDto[0])
                elements.Add(new ElementCard(ParseElement(e.symbol), e.name, e.atomicNumber, e.atomicMass,
                    RequireSource(e.sourceRef, "element " + e.symbol)));

            var profiles = new List<BehaviorProfile>();
            foreach (var p in file.profiles ?? new ProfileDto[0]) profiles.Add(ToProfile(p));

            var compounds = new List<CompoundDefinition>();
            foreach (var c in file.compounds ?? new CompoundDto[0]) compounds.Add(ToCompound(c, profiles, legacy));

            var captions = new Dictionary<GuideStep, string>();
            foreach (var cap in file.captions ?? new CaptionDto[0])
            {
                if (!Enum.TryParse(cap.step, out GuideStep step))
                    throw new ContentException($"Unknown guide step '{cap.step}'.");
                captions[step] = cap.text;
            }

            var catalog = new CompoundCatalog(compounds);
            var reactions = ToReactions(file.reactions ?? new ReactionDto[0], catalog);
            var experiments = ToExperiments(file.experiments ?? new ExperimentDto[0], compounds, reactions);

            var table = periodicTableJson == null ? null : ParsePeriodicTable(periodicTableJson);
            var geometry = geometryJson == null ? null : ParseGeometry(geometryJson);
            var dataFiles = new List<(string, ReviewState)>();
            if (periodicTableJson != null) dataFiles.Add(("periodic-table", FileReview(periodicTableJson, "periodic-table")));
            if (geometryJson != null) dataFiles.Add(("geometry-parameters", FileReview(geometryJson, "geometry-parameters")));
            return new LabContent(elements, catalog, profiles, new CaptionSet(captions), table,
                experiments, reactions, geometry, dataFiles);
        }

        // CHEMISTRY "Implementation": one parameter family, explicit units, no duplicate or missing keys.
        public static GeometryParameters ParseGeometry(string json)
        {
            GeometryFile file;
            try { file = JsonUtility.FromJson<GeometryFile>(json); }
            catch (ArgumentException e) { throw new ContentException("Geometry JSON is malformed: " + e.Message); }
            if (file == null) throw new ContentException("Geometry JSON is empty.");
            if (file.schemaVersion != GeometrySchema)
                throw new ContentException($"Unsupported geometry schema {file.schemaVersion}.");
            if (file.radiusUnit != "pm") throw new ContentException($"Covalent radii need unit 'pm', not '{file.radiusUnit}'.");
            if (file.associationUnit != "illustration")
                throw new ContentException($"Association length needs unit 'illustration', not '{file.associationUnit}'.");
            RequireSource(file.radiusSourceRef, "Covalent radii");
            RequireSource(file.polaritySourceRef, "Polar bond difference");
            RequireSource(file.vanDerWaalsSourceRef, "Van der Waals radii");
            RequireSource(file.hydrogenBondSourceRef, "Hydrogen-bond angle");
            if (file.vanDerWaalsUnit != "pm") throw new ContentException($"Van der Waals radii need unit 'pm', not '{file.vanDerWaalsUnit}'.");
            var vanDerWaals = new Dictionary<Element, double>();
            foreach (var w in file.vanDerWaalsRadii ?? new VanDerWaalsDto[0])
            {
                var element = ParseElement(w.symbol);
                if (vanDerWaals.ContainsKey(element)) throw new ContentException($"Van der Waals radius for {w.symbol} is listed twice.");
                vanDerWaals[element] = w.radius / 100.0;
            }
            var radii = new Dictionary<Element, (double, double, double)>();
            foreach (var r in file.radii ?? new RadiusDto[0])
            {
                var element = ParseElement(r.symbol);
                if (radii.ContainsKey(element)) throw new ContentException($"Covalent radius for {r.symbol} is listed twice.");
                radii[element] = (r.singleBond / 100.0, r.doubleBond / 100.0, r.tripleBond / 100.0);
            }
            try { return new GeometryParameters(file.parameterVersion, radii, file.associationLength, file.overlapFactor, file.polarBondDifference,
                vanDerWaals, file.hydrogenBondMinAngle); }
            catch (ArgumentException e) { throw new ContentException("Geometry parameters: " + e.Message); }
        }

        // F10: IDs are stable and unique, every compound and prerequisite exists, and each objective has its
        // three hint levels. Explanations cite sources like any other teaching claim.
        static List<Experiment> ToExperiments(ExperimentDto[] dtos, List<CompoundDefinition> compounds,
            List<Reaction> reactions)
        {
            var ids = new HashSet<string>();
            foreach (var e in dtos)
                if (string.IsNullOrEmpty(e.id) || !ids.Add(e.id))
                    throw new ContentException($"Experiment id '{e.id}' is missing or duplicated.");

            var experiments = new List<Experiment>();
            foreach (var e in dtos)
            {
                foreach (var pre in e.prerequisites ?? new string[0])
                    if (!ids.Contains(pre) || pre == e.id)
                        throw new ContentException($"Experiment {e.id}: unknown prerequisite '{pre}'.");
                if (e.objectives == null || e.objectives.Length == 0)
                    throw new ContentException($"Experiment {e.id} has no objectives.");
                if (e.sourceRefs == null || e.sourceRefs.Length == 0)
                    throw new ContentException($"Experiment {e.id} has no source references.");

                var objectiveIds = new HashSet<string>();
                var objectives = new List<ExperimentObjective>();
                foreach (var o in e.objectives)
                {
                    if (string.IsNullOrEmpty(o.id) || !objectiveIds.Add(o.id))
                        throw new ContentException($"Experiment {e.id}: objective id '{o.id}' is missing or duplicated.");
                    if (!Enum.TryParse(o.kind, out ObjectiveKind kind))
                        throw new ContentException($"Experiment {e.id} objective {o.id}: unknown kind '{o.kind}'.");
                    var listed = o.compounds ?? new string[0];
                    string reaction = null;
                    if (kind == ObjectiveKind.React)
                    {
                        if (reactions.Find(r => r.Id == o.reaction) == null)
                            throw new ContentException($"Experiment {e.id} objective {o.id}: unknown reaction '{o.reaction}'.");
                        reaction = o.reaction;
                    }
                    else if (!string.IsNullOrEmpty(o.reaction))
                        throw new ContentException($"Experiment {e.id} objective {o.id}: only React objectives name a reaction.");
                    if (kind != ObjectiveKind.Save && kind != ObjectiveKind.React && listed.Length == 0)
                        throw new ContentException($"Experiment {e.id} objective {o.id} names no compound.");
                    foreach (var id in listed)
                        if (compounds.Find(c => c.Id == id) == null)
                            throw new ContentException($"Experiment {e.id} objective {o.id}: unknown compound '{id}'.");
                    Phase? phase = null;
                    if (!string.IsNullOrEmpty(o.phase))
                    {
                        if (kind != ObjectiveKind.Sample || !Enum.TryParse(o.phase, out Phase parsed))
                            throw new ContentException($"Experiment {e.id} objective {o.id}: invalid phase '{o.phase}'.");
                        phase = parsed;
                    }
                    if (string.IsNullOrEmpty(o.text))
                        throw new ContentException($"Experiment {e.id} objective {o.id} has no text.");
                    if (o.hints == null || o.hints.Length != ExperimentObjective.HintLevels)
                        throw new ContentException(
                            $"Experiment {e.id} objective {o.id} needs {ExperimentObjective.HintLevels} hints.");
                    objectives.Add(new ExperimentObjective(o.id, kind, listed, phase, o.text, o.hints, reaction));
                }

                var state = ParseReview(e.reviewState, e.id);
                experiments.Add(new Experiment(e.id, e.title, e.question, e.prerequisites, e.challenge, objectives,
                    e.explanation, e.sourceRefs, state, Verification(state, e.verifiedBy, e.verifiedUtc, e.id)));
            }
            return experiments;
        }

        // F11: every reaction names known compounds with positive counts, cites sources, and conserves
        // atoms of each element and total ion charge (FEATURES "Chemical change").
        static List<Reaction> ToReactions(ReactionDto[] dtos, CompoundCatalog catalog)
        {
            var ids = new HashSet<string>();
            var reactions = new List<Reaction>();
            foreach (var r in dtos)
            {
                if (string.IsNullOrEmpty(r.id) || !ids.Add(r.id))
                    throw new ContentException($"Reaction id '{r.id}' is missing or duplicated.");
                if (string.IsNullOrEmpty(r.title))
                    throw new ContentException($"Reaction {r.id} has no title.");
                if (r.sourceRefs == null || r.sourceRefs.Length == 0)
                    throw new ContentException($"Reaction {r.id} has no source references.");
                var reactants = ToTerms(r.reactants, r.id, "reactants", catalog);
                var products = ToTerms(r.products, r.id, "products", catalog);
                var state = ParseReview(r.reviewState, r.id);
                var reaction = new Reaction(r.id, r.title, reactants, products, r.explanation, r.sourceRefs, state,
                    Verification(state, r.verifiedBy, r.verifiedUtc, r.id));
                if (!ReactionLedger.Balanced(reaction, catalog, out var detail))
                    throw new ContentException($"Reaction {r.id} is not balanced: {detail}");
                reactions.Add(reaction);
            }
            return reactions;
        }

        static List<ReactionTerm> ToTerms(TermDto[] dtos, string reactionId, string side, CompoundCatalog catalog)
        {
            if (dtos == null || dtos.Length == 0)
                throw new ContentException($"Reaction {reactionId} has no {side}.");
            var terms = new List<ReactionTerm>();
            foreach (var t in dtos)
            {
                if (catalog.Find(t.compound) == null)
                    throw new ContentException($"Reaction {reactionId}: unknown compound '{t.compound}'.");
                if (t.count < 1)
                    throw new ContentException($"Reaction {reactionId}: {t.compound} count must be at least 1.");
                terms.Add(new ReactionTerm(t.compound, t.count));
            }
            return terms;
        }

        public static List<ReferenceElement> ParsePeriodicTable(string json)
        {
            TableFile file;
            try { file = JsonUtility.FromJson<TableFile>(json); }
            catch (ArgumentException e) { throw new ContentException("Periodic table JSON is malformed: " + e.Message); }
            if (file == null || file.elements == null) throw new ContentException("Periodic table JSON is empty.");
            if (file.schemaVersion != SupportedSchema)
                throw new ContentException($"Unsupported periodic table schema {file.schemaVersion}.");
            var source = RequireSource(file.sourceRef, "periodic table");

            var table = new List<ReferenceElement>();
            var numbers = new HashSet<int>();
            var cells = new HashSet<int>();
            foreach (var e in file.elements)
            {
                if (string.IsNullOrEmpty(e.symbol) || e.atomicNumber < 1 || !numbers.Add(e.atomicNumber))
                    throw new ContentException($"Periodic table entry {e.atomicNumber} is missing or duplicated.");
                if (!cells.Add(e.row * 100 + e.column))
                    throw new ContentException($"Periodic table cell {e.row},{e.column} is used twice.");
                // The panel's Bohr model needs one electron per proton; a configuration that disagrees is a content error.
                var shells = string.IsNullOrEmpty(e.electronConfiguration)
                    ? ElectronShells.FromAtomicNumber(e.atomicNumber)
                    : ElectronShells.FromConfiguration(e.electronConfiguration);
                if (shells == null || ElectronShells.Sum(shells) != e.atomicNumber)
                    throw new ContentException($"Periodic table entry {e.symbol}: electron configuration '{e.electronConfiguration}' does not hold {e.atomicNumber} electrons.");
                var facts = new ElementFacts(e.electronConfiguration, shells, e.electronegativity, e.meltingPointK,
                    e.boilingPointK, e.density, e.oxidationStates, e.yearDiscovered);
                table.Add(new ReferenceElement(e.atomicNumber, e.symbol, e.name, e.atomicMass, e.category, e.standardState,
                    e.period, e.group, e.row, e.column, source, facts));
            }
            return table;
        }

        static CompoundDefinition ToCompound(CompoundDto c, List<BehaviorProfile> profiles, bool legacy)
        {
            if (string.IsNullOrEmpty(c.id)) throw new ContentException("Compound without id.");
            var atoms = new List<Atom>();
            var positions = new Dictionary<string, Vec3>();
            foreach (var a in c.atoms ?? new AtomDto[0])
            {
                atoms.Add(new Atom(a.id, ParseElement(a.element), legacy ? 0 : a.charge));
                positions[a.id] = new Vec3(a.x, a.y, a.z);
            }
            var bonds = new List<Bond>();
            foreach (var b in c.bonds ?? new BondDto[0])
            {
                // A missing kind is covalent; a missing covalent order (JsonUtility reads 0) is a single bond.
                var kind = BondKind.Covalent;
                if (!legacy && !string.IsNullOrEmpty(b.kind) && (!Enum.TryParse(b.kind, out kind) || !Enum.IsDefined(typeof(BondKind), kind)))
                    throw new ContentException($"Compound {c.id}: unknown bond kind '{b.kind}'.");
                bonds.Add(kind == BondKind.Ionic ? Bond.Association(b.id, b.a, b.b) : new Bond(b.id, b.a, b.b, b.order == 0 ? 1 : b.order));
            }

            var graph = new MolecularGraph(atoms, bonds);
            if (legacy) graph = LegacyIonic.Migrate(graph);
            if (graph.IsEmpty) throw new ContentException($"Compound {c.id} has no atoms.");
            if (GraphEditor.ValidateGraph(graph, out var detail) != ErrorCode.None)
                throw new ContentException($"Compound {c.id}: {detail}");
            // Shipped structures must use supported local states; legacy-only partial ions are for old saves.
            foreach (var atom in graph.Atoms)
                if (LocalStates.Find(atom.Element, atom.Charge) == null)
                    throw new ContentException($"Compound {c.id}: atom {atom.Id} has no supported local state.");
            if (graph.Components().Count != 1)
                throw new ContentException($"Compound {c.id} must be one connected component.");
            if (!string.IsNullOrEmpty(c.behaviorProfileId) && profiles.Find(p => p.Id == c.behaviorProfileId) == null)
                throw new ContentException($"Compound {c.id} references unknown profile {c.behaviorProfileId}.");
            if (c.sourceRefs == null || c.sourceRefs.Length == 0)
                throw new ContentException($"Compound {c.id} has no source references.");

            // CHEM08: ionic formula units have no molecular geometry. Their layout is an authored arrangement,
            // marked "illustration"; molecules need a sourced conformer in real units.
            bool illustration = c.conformerUnit == Conformer.IllustrationUnit;
            if (graph.HasIonic != illustration)
                throw new ContentException(graph.HasIonic
                    ? $"Compound {c.id} is an ionic formula unit; its layout unit must be '{Conformer.IllustrationUnit}'."
                    : $"Compound {c.id} is a molecule; it needs a sourced conformer, not an illustration.");
            var conformer = new Conformer(c.conformerUnit, positions);
            graph = WithStereo(c, graph, conformer);

            var state = ParseReview(c.reviewState, c.id);
            return new CompoundDefinition(c.id, c.displayName, graph, conformer,
                string.IsNullOrEmpty(c.behaviorProfileId) ? null : c.behaviorProfileId, c.sourceRefs, state,
                Verification(state, c.verifiedBy, c.verifiedUtc, c.id));
        }

        static BehaviorProfile ToProfile(ProfileDto p)
        {
            var presets = new Dictionary<string, Conditions>();
            foreach (var preset in p.presets ?? new PresetDto[0])
                presets[preset.id] = new Conditions(preset.temperatureK, preset.pressurePa);

            var facts = new List<Fact>();
            foreach (var f in p.facts ?? new FactDto[0])
            {
                if (!Enum.TryParse(f.kind, out FactKind kind))
                    throw new ContentException($"Profile {p.id} fact {f.key}: unknown kind '{f.kind}'.");
                // Measured values and teaching claims must cite a source; illustration parameters are labeled instead.
                if (kind != FactKind.Illustration) RequireSource(f.sourceRef, $"profile {p.id} fact {f.key}");
                double? value = string.IsNullOrEmpty(f.unit) ? (double?)null : f.value;
                facts.Add(new Fact(f.key, kind, value, f.unit, f.text, f.conditions, f.sourceRef));
            }

            // CHEM09: a reference profile is solid below its melting point, so the phase it shows comes only from
            // sourced transitions. A melting point needs a phase change above it (boiling or sublimation).
            if (p.kind == BehaviorProfile.ReferencePhaseKind)
            {
                var melting = facts.Find(f => f.Key == "melting-point");
                if (melting?.Value != null && melting.Value.Value >= p.transitionTemperatureK)
                    throw new ContentException($"Profile {p.id}: melting point must be below its boiling point.");
            }

            var state = ParseReview(p.reviewState, p.id);
            try
            {
                PressureRange pressure = null;
                // JsonUtility fills an absent object with defaults: no fits means a fixed-pressure profile.
                if (p.pressure != null && p.pressure.antoine != null && p.pressure.antoine.Length > 0)
                {
                    RequireSource(p.pressure.sourceRef, $"profile {p.id} pressure fits");
                    var fits = new List<AntoineFit>();
                    foreach (var f in p.pressure.antoine) fits.Add(new AntoineFit(f.minK, f.maxK, f.a, f.b, f.c));
                    pressure = new PressureRange(p.pressure.minPa, p.pressure.maxPa, fits);
                }
                return new BehaviorProfile(p.id, p.version, p.kind, p.minTemperatureK, p.maxTemperatureK, p.pressurePa,
                    p.transitionTemperatureK, p.transitionBandK, presets, facts, p.sourceRefs, state,
                    Verification(state, p.verifiedBy, p.verifiedUtc, p.id), pressure);
            }
            catch (ArgumentException e)
            {
                throw new ContentException($"Profile {p.id}: {e.Message}");
            }
        }

        // Each stereo entry must name a stereo unit of the compound once, and the sourced conformer must show it.
        static MolecularGraph WithStereo(CompoundDto c, MolecularGraph graph, Conformer conformer)
        {
            if (c.stereo == null || c.stereo.Length == 0) return graph;
            var specs = new List<StereoSpec>();
            foreach (var s in c.stereo)
            {
                if (!Enum.TryParse(s.kind, out StereoKind kind) || !Enum.IsDefined(typeof(StereoKind), kind)
                    || s.atoms == null || s.atoms.Length != 4 || (s.sign != 1 && s.sign != -1))
                    throw new ContentException($"Compound {c.id}: malformed stereo entry.");
                specs.Add(new StereoSpec(kind, s.atoms, s.sign));
            }
            var stereo = new MolecularGraph(graph.Atoms, graph.Bonds, specs);
            if (stereo.Stereo.Count != specs.Count)
                throw new ContentException($"Compound {c.id}: a stereo entry is not a distinct stereo unit of the structure.");
            foreach (var spec in specs)
                if (StereoRules.Measure(spec, conformer.Positions) != spec.Sign)
                    throw new ContentException($"Compound {c.id}: conformer does not show stereo unit {spec.Key}.");
            return stereo;
        }

        static Verification Verification(ReviewState state, string by, string utc, string id)
        {
            if (state != ReviewState.Verified) return null;
            if (string.IsNullOrEmpty(by) || string.IsNullOrEmpty(utc))
                throw new ContentException($"{id} is Verified but has no verifiedBy/verifiedUtc record.");
            return new Verification(by, utc);
        }

        // Whole-file review state for the periodic table and geometry parameters (CONTRACTS <content_verification>:
        // reusable parameters are verified like entries). A file without one is Draft.
        static ReviewState FileReview(string json, string id)
        {
            var file = JsonUtility.FromJson<FileReviewDto>(json);
            if (file == null || string.IsNullOrEmpty(file.reviewState)) return ReviewState.Draft;
            var state = ParseReview(file.reviewState, id);
            Verification(state, file.verifiedBy, file.verifiedUtc, id);
            return state;
        }

        static ReviewState ParseReview(string value, string id)
        {
            if (Enum.TryParse(value, out ReviewState state)) return state;
            throw new ContentException($"{id}: unknown reviewState '{value}'.");
        }

        static Element ParseElement(string symbol)
        {
            if (Enum.TryParse(symbol, out Element element)) return element;
            throw new ContentException($"Element '{symbol}' is not in the buildable set.");
        }

        static string RequireSource(string sourceRef, string what)
        {
            if (string.IsNullOrEmpty(sourceRef)) throw new ContentException($"{what} has no source reference.");
            return sourceRef;
        }

#pragma warning disable 0649 // Assigned by JsonUtility.
        [Serializable] class ContentFile
        {
            public int schemaVersion;
            public ElementDto[] elements;
            public CompoundDto[] compounds;
            public ProfileDto[] profiles;
            public CaptionDto[] captions;
            public ExperimentDto[] experiments;
            public ReactionDto[] reactions;
        }

        [Serializable] class GeometryFile
        {
            public int schemaVersion, parameterVersion;
            public string radiusUnit, radiusSourceRef, associationUnit, polaritySourceRef;
            public string vanDerWaalsUnit, vanDerWaalsSourceRef, hydrogenBondSourceRef;
            public double associationLength, overlapFactor, polarBondDifference, hydrogenBondMinAngle;
            public RadiusDto[] radii;
            public VanDerWaalsDto[] vanDerWaalsRadii;
        }

        [Serializable] class FileReviewDto { public string reviewState, verifiedBy, verifiedUtc; }

        [Serializable] class VanDerWaalsDto { public string symbol; public double radius; }

        // Pyykko covalent radii in pm; 0 = no listed value for that bond order.
        [Serializable] class RadiusDto { public string symbol; public double singleBond, doubleBond, tripleBond; }

        [Serializable] class TableFile
        {
            public int schemaVersion;
            public string sourceRef;
            public TableElementDto[] elements;
        }

        [Serializable] class TableElementDto
        {
            public string symbol, name, category, standardState, electronConfiguration, oxidationStates;
            public int atomicNumber, period, group, row, column;
            // Element panel facts; the merge script writes -1 for values PubChem leaves blank.
            public double atomicMass, electronegativity, meltingPointK, boilingPointK, density;
            public int yearDiscovered;
        }

        [Serializable] class ElementDto { public string symbol, name, sourceRef; public int atomicNumber; public double atomicMass; }
        // charge, kind: content schema 2.
        [Serializable] class AtomDto { public string id, element; public int charge; public double x, y, z; }
        [Serializable] class BondDto { public string id, a, b, kind; public int order; }

        [Serializable] class CompoundDto
        {
            public string id, displayName, conformerUnit, behaviorProfileId, reviewState, verifiedBy, verifiedUtc;
            public AtomDto[] atoms;
            public BondDto[] bonds;
            public string[] sourceRefs;
            public StereoDto[] stereo;
        }

        // CHEM11 G3: optional specified stereo, in StereoSpec atom order; absent means configuration-free.
        [Serializable] class StereoDto { public string kind; public string[] atoms; public int sign; }

        [Serializable] class PresetDto { public string id; public double temperatureK, pressurePa; }
        [Serializable] class FactDto { public string key, kind, unit, text, conditions, sourceRef; public double value; }

        [Serializable] class ProfileDto
        {
            public string id, kind, reviewState, verifiedBy, verifiedUtc;
            public int version;
            public double minTemperatureK, maxTemperatureK, pressurePa, transitionTemperatureK, transitionBandK;
            public PresetDto[] presets;
            public FactDto[] facts;
            public string[] sourceRefs;
            // F05 (optional): sourced vapor-pressure fits over a pressure range.
            public PressureDto pressure;
        }

        [Serializable] class PressureDto { public double minPa, maxPa; public string sourceRef; public AntoineDto[] antoine; }
        [Serializable] class AntoineDto { public double minK, maxK, a, b, c; }

        [Serializable] class CaptionDto { public string step, text; }

        [Serializable] class ObjectiveDto
        {
            public string id, kind, phase, reaction, text;
            public string[] compounds, hints;
        }

        [Serializable] class ExperimentDto
        {
            public string id, title, question, explanation, reviewState, verifiedBy, verifiedUtc;
            public bool challenge;
            public string[] prerequisites, sourceRefs;
            public ObjectiveDto[] objectives;
        }
        [Serializable] class TermDto { public string compound; public int count; }

        [Serializable] class ReactionDto
        {
            public string id, title, explanation, reviewState, verifiedBy, verifiedUtc;
            public TermDto[] reactants, products;
            public string[] sourceRefs;
        }
#pragma warning restore 0649
    }
}
