# Generative chemistry model and implementation plan

<summary>
Decision 2026-10-30: chemistry generates sandbox behavior; the catalog identifies structures,
supplies verified facts, and validates the model. A supported structure must build and relax
without a catalog entry. This is the planned replacement for catalog-driven settling, not an
implemented solver or a claim of universal chemical simulation. FEATURES owns product scope;
CONTRACTS owns data/transactions; BUILD_AND_TEST owns evidence.
</summary>

## Product behavior

The primary loop is take → connect → manipulate → separate/recombine → inspect → keep building.
Users can save or compare any editable structure, including unfinished and uncatalogued work.
Samples, conditions, the Why Lens, reactions and guidance are optional tools within that loop.
No catalog match, lesson, sample or discovery unlock is required to manipulate a structure.

The core computes allowed edits, available connection sites, local shape and relaxed geometry.
Recognition runs independently after graph edits and supplies one name/formula label per
connected structure. The catalog may supply measured properties and reference conformers for
comparison; it must never select the live solver, set its targets, or enable geometry. Unknown
names/properties remain unknown. Presets supply graphs to the same construction path.

## Scientific rules and required interactions

These are reusable atom/bond/environment rules, not special cases keyed by compound ID or
formula. A geometry estimate is neither proof of stability nor a prediction of synthesis.
Scientific sources are registered as C01-C08 in [SOURCES.xml](SOURCES.xml).

| Concern | Model rule | Required behavior |
| --- | --- | --- |
| Connectivity | Explicit atom identities, covalent bond orders 1–3, formal charge and supported stereochemical constraints. A double/triple bond uses two/three valence units but one neighbor direction. | Preview and commit use the same validation. Editing order recalculates local geometry; moving or stretching alone never changes connectivity. |
| Electron bookkeeping | For a specified Lewis state: nonbonding electrons = valence electrons − formal charge − sum of covalent bond orders. Sum atomic formal charges to obtain net charge. [C02](SOURCES.xml) | Derive lone pairs only for supported complete local states with a consistent electron count. Do not infer partial charge, spin, or stability from this bookkeeping. |
| Incomplete construction | A partially built site is a construction state, not an automatically assigned radical or ion. Explicit hydrogens remain explicit. | Offer provisional open sites from compatible local states; do not silently add H, electrons, bonds or charge. Label shape estimates as provisional when completion is ambiguous. |
| Local geometry | Use neighbor count plus lone pairs for VSEPR: 2 domains linear (180°), 3 trigonal planar (120°), 4 tetrahedral (about 109.47°). AX3E is pyramidal; AX2E2 is bent. These are ideal classes, not exact angles. [C01](SOURCES.xml) | Water-like sites bend, ammonia-like sites become pyramidal, saturated carbon sites become tetrahedral, and triple-bond carbon sites become linear without recognition. Show lone pairs only in the inspection overlay. |
| Angles and lengths | Environment parameters refine ideal geometry; do not assign all O centers water's angle or all heavier group-16 centers tetrahedral angles. Water's observed angle differs from the ideal tetrahedron. [C07](SOURCES.xml) | Estimate from typed local environments with explicit provenance/quality. Readouts distinguish the model's angle from a measured reference value. Display scale never changes either value. |
| Conformation | Bond/angle terms constrain local geometry; torsion and out-of-plane terms control rotation and planarity. [C03](SOURCES.xml) | Supported single-bond torsions can change conformation; double-bond regions retain planarity and do not freely rotate; a ring relaxes as a closed component. Conformational change does not rename the compound. |
| Stereochemistry | Store specified stereochemical constraints independently of pose. | Preserve a specified stereocenter/alkene configuration during relaxation. Creating or changing that identity is an explicit edit; do not assign R/S from a noisy frame or reflect a model during alignment. Unspecified stereochemistry stays unspecified. |
| Ionic structures | CHEM08 formula-unit links are an educational assembly representation, not covalent bonds or an ionic crystal simulation. | Keep ionic associations distinct from covalent edges, label formula units honestly, preserve ionic charge on separation, and never pass ionic link order to a covalent angle solver. |
| Polarity and attractions | Bond polarity and geometry jointly inform molecular polarity. [C01](SOURCES.xml) Dispersion, dipolar interaction and hydrogen bonding are distinct effects. [C08](SOURCES.xml) | Use qualified qualitative overlays; hydrogen-bond eligibility needs typed donor/acceptor environments, not just an N/O/F presence test. Formal charge is not a partial charge. Any numeric dipole/partial-charge output needs a separately validated parameter model. |
| Electron view (F19) | Per atom: total = Z − formal charge; core = Z − valence-shell electrons. A covalent bond of order k is one sigma pair plus k − 1 pi pairs, one electron from each atom per order [C02](SOURCES.xml), [C18](SOURCES.xml); a coordinate bond's pair comes from its donor [C06](SOURCES.xml); an ionic association holds none. Remaining valence electrons are nonbonding; an unfinished atom shows one per open valence unit as its Lewis symbol does [S21](SOURCES.xml). | Counts derive from LocalStates only and are conserved for every graph; finished atoms' lone pairs equal the analysis. Open-site electrons are labeled available for bonding, never radicals or spin states. d/f-block nonbonding electrons stay in one diffuse group (no Lewis pairing claimed). Domain directions come from VSEPR repulsion; polar pairs are drawn toward the more electronegative atom by a fixed display offset (no partial charge). No resonance/delocalization until those patterns are added and tested. Edits animate electrons between groups by the same bookkeeping. |
| Conditions and reactions | Phase/property profiles and authored transformations retain their verified conditions and conservation checks. | Heating a water sample preserves H2O; increasing hand displacement is not heating. Nearby models never automatically react. Authored reactions remain explicitly chosen demonstrations, not predictions by the geometry solver. |

### Coverage and capability policy

Start from the existing 21 buildable elements and all shipped graphs; do not reset the sandbox
to water/H/C/O. Add capability by local chemical environment, never by catalog membership.
Construction support, geometry support, identification and property availability are separate.

1. **Neutral covalent baseline:** retain existing valence budgets for legacy edits (H/halogens 1;
   C/Si/Ge 4; N/P/As/B 3; O/S/Se/Te 2), but treat these as restricted model states. Specify
   reusable states with element, charge, bond-order sum, coordination, nonbonding electrons and
   geometry class. B with three bonds is electron deficient; the octet is not universal. [C06](SOURCES.xml)
   Single/multiple bonds, hydrides/halides, rings and all existing catalog environments need an
   explicit coverage row and regression result. A Lewis diagram alone does not model O2's spin.
2. **Charge and delocalization:** introduce explicit local states such as N(+1) with four
   single bonds/no lone pair and O(−1) with one bond/three lone pairs. These are state examples,
   not permission to accept every combination. Charge is chosen/retained explicitly, never
   invented to make a rejected join succeed. Add tested local delocalization patterns before
   exposing resonance geometry or equivalence; resonance contributors describe one structure,
   not bonds oscillating between drawings. [C02](SOURCES.xml)
3. **Ions and stereo:** migrate the existing ionic representation without losing charge;
   preserve the chiral-pair release requirement with explicit identity and geometry constraints.
   Expanded-octet, radical, transition-metal and other environments require their own verified
   state/parameter coverage before the app claims a prediction. This is a fidelity boundary,
   not a permanent ban on expanding the sandbox.

Record coverage with the parameter data: environment key, allowed states, geometry quality,
sources, fixtures and model version. Return `Supported`, `Approximate`, or `Unsupported` with
reasons; return construction completeness separately. A missing geometry parameter must not
disable a valid graph edit or erase a model. Keep its last finite pose, use only explicitly
qualified generic placement, and explain the limitation on inspection. Uncatalogued does not
mean unsupported. Do not present incomplete sites as chemical instability or explosion risks.
New ionic assembly uses explicitly selected ion states; adding/removing an association does
not transfer electrons. Legacy assemblies migrate as documented in CONTRACTS. Reactions use
their separate atom/charge ledger, not association creation as a reaction mechanism.
`Supported` means the model meets its declared qualitative validation tolerance for that
environment; it never means a measured structure or a proven stable compound. Mark any
out-of-tolerance environment `Approximate`/`Unsupported` until fixed. Shipped reference cases
must pass their agreed gates; relabeling a failure cannot count as completing G3.

## Implementation in the existing code

### One small domain model and one solver

Keep plain C# in `Assets/DrMole/Domain/` and the current assembly boundaries. Extend
`Graph.cs`/`GraphEditor.cs` for state-aware validation. Add a concrete chemistry analysis type
and a concrete geometry solver there; no plugin framework, rule language, service locator or
second graph library. `ElectronShells.cs` remains a Bohr-card visualization helper, not the
source of molecular valence or orbital geometry. `Catalog.cs` continues recognition.

Use a compact versioned table of local atom states and bond/angle/torsion parameters loaded
through `ContentLoader`. Key parameters by chemical environment and bond order, not compound.
Scientific target values need sources; numerical solver weights and animation timing are
documented implementation tuning, never measured constants. Keep a single parameter family
with explicit fallback precedence; reject duplicate/ambiguous keys and missing units.

Implement a **qualitative constrained geometry minimizer**, not molecular dynamics:

1. On a graph/state edit, analyze the affected connected components and cache adjacency,
   local states, open-site directions, parameter lookup and constraints by revision/version.
2. Seed positions from the previous finite geometry. Place a new neighbor at an available
   local direction; orient equivalent sites to minimize movement. Use deterministic tie-breaks
   for coincident atoms and symmetry. Recompute a connected component when a ring closes.
3. Minimize a normalized objective: bond-length residuals + angle residuals + supported torsion
   preferences + planarity/chirality constraints + short-range nonbonded overlap penalties.
   Use bounded gradient steps with backtracking, reusable buffers, a displacement clamp and
   fixed iteration limits. Test derivatives against finite differences. Exclude directly bonded
   and angle-connected pairs from generic overlap repulsion; define/test 1–4 treatment in the
   parameter version. Do not mix physical force-field energy units with this illustrative score.
   Reject steps that invert specified stereo or violate hard pins; conflicting constraints
   return a failure/status rather than being silently relaxed. Near-linear torsions need a
   defined degeneracy path, not division by a vanishing cross product.
4. In a whole-model move, transform the root without solving. In a deformation/rotation tool,
   constrain the selected atom(s) and relax the rest. During a detach preview, render the pull
   and connector strain separately so the minimizer cannot fight the gesture or pre-break a bond.
5. After a commit, publish only finite, revision-matching geometry; smoothly interpolate views
   toward it while preserving the grabbed anchor. Release temporary constraints on cancellation.
   If solving fails or reaches its budget, preserve usable geometry and report its status.

Standard molecular mechanics motivates the separate geometric terms [C03](SOURCES.xml), but
this minimizer does not claim a temperature, energy, reaction rate, equilibrium distribution or
physical timestep. An energy-calibrated force field is a later model upgrade only if a concrete
feature needs it. UFF/MMFF tools explicitly expose missing-parameter checks [C04](SOURCES.xml);
do not assume adopting one solves coverage. No RDKit, OpenMM or LAMMPS runtime dependency is
selected by this plan. Reactive models need system-specific validation [C05](SOURCES.xml) and
are not prerequisites for the requested interaction behavior.

### Application and presentation integration

Application owns analysis/geometry lifetime and bounded scheduling. `WorkspacePresenter.Sync`
requests geometry for every component; replace `Settle`'s recognition/conformer dependency.
Keep `AddNameTag` driven by recognition independently. Join assistance consumes the same cached
state analysis that `GraphEditor` validates, so preview and release cannot disagree about charge
or valence. Revalidate the expected revision on commit. Run recognition only after identity edits.
Allow deliberate closure of compatible sites within one component through the same validator;
the current presenter only searches other components. Provide a docked select-bond/remove
action for rings, where the existing bridge-based pull gesture cannot identify a unique cut.
Preview the exact edge and preserve atom inventory/Undo; do not make ambiguous pulls cut rings.

One transform owner composes root pose, model coordinates and cosmetic previews. Molecular
coordinates use Å; convert to display meters exactly once with the existing spacing scale.
Keep connector length, grab rings, dashed previews, red strain, pop/formation animation and
audio consistent with EXPERIENCE. Gesture thresholds remain input settings, never chemistry
parameters. The model's shape must not jump when its name becomes recognized.

### Performance and failure policy

Initial engineering targets, to measure on both headsets: solve active/dirty components at up
to 30 Hz; p95 chemistry work ≤1 ms per rendered frame and a 2 ms scheduling budget. Held-object
tracking still updates at XR render cadence. No catch-up burst, catalog scan per frame, recurring
steady-state allocations, or all-workspace solve after a local edit. Sleep converged components.
Bound inner work as well as iterations; pause/resume at term batches and publish coherent
iterations only. Deterministic work units are independent of wall-clock scheduling.

Start with cached nonbonded pair lists for small components. Add a spatial index only after
profiling demonstrates a need. Do not introduce threads, Jobs/Burst, GPU compute or ECS without
measured evidence; a later worker must discard stale revision results. Benchmark 128 workspace
atoms across several models, a 64-atom component, and larger stress cases; these are test loads,
not arbitrary product caps. Never drop atoms to meet a budget. Degrade relaxation frequency
before input responsiveness, preserving undo/save and clear feedback. A missed target remains
an unresolved performance issue, not a passed gate.

## Delivery order and acceptance

The dates in ROADMAP remain delivery targets; these steps are dependencies, not extra products.
All are planned until STATUS records implementation and fresh evidence.

| Step | Concrete change | Exit evidence |
| --- | --- | --- |
| G1: identity and analysis | Extend existing graph/validation, local-state table, coverage report and save migrations; preserve old enum IDs and transactions. | Legacy fixtures retain identity; partial construction, supported charge edits and ionic separation have explicit semantics; invalid edits change nothing. |
| G2: catalog-independent geometry | Add local geometry and bounded minimizer; integrate preview/settling and anchor preservation. | Catalog removed in tests: supported unnamed models still join, bend, relax, detach and save. Catalog match never changes targets. |
| G3: broader geometry and explanation | Complete shipped-environment parameters, ring/torsion behavior, stereo constraints and required polarity/attraction overlays. | Held-out structures generalize; reference errors and unsupported cases are recorded; isomers/stereoisomers remain distinct. |
| G4: interaction and target qualification | Tune budget, two-hand/one-hand/controller behavior, reduced motion and save/resume on PICO and Quest. | T1/T2/T5/T7/T9/T10/T12/T14 evidence, separately by target; no claim from Editor tests alone. |

Reference validation compares internal distances/angles and stereo, not raw world poses.
Initial qualitative-quality gates for the agreed small-molecule fixture set: correct shape
class, bond-length error ≤10%, bond-angle error ≤10°, and preserved specified stereo. These
are engineering tolerances, not scientific measurement uncertainty or universal accuracy.
Before parameter implementation, freeze sourced expected values and separate calibration from
held-out validation cases. Include CH4/NH3/H2O, CO2, ethene/acetylene, ethanol/dimethyl ether,
a ring, a chiral pair, charged states, ionic units and heavier-element counterexamples.
Do not tune molecule-specific branches to pass. If an environment misses its gate, fix the
shared model or expose its approximation/limitation; do not silently substitute catalog coordinates.

## Senior engineering review

**Recommendation: proceed with the bounded model above.** The main architectural gain is removing
catalog recognition from the geometry path, not building a comprehensive chemistry engine.

| Risk found in the previous direction | Resolution required by this plan |
| --- | --- |
| Catalog expansion masquerades as sandbox depth. | Test unnamed graphs and disable recognition during geometry tests; adding a compound must require no solver code. |
| A valence ceiling or VSEPR sketch is mistaken for chemical truth. | Separate graph validity, completeness, geometry support, recognition and measured facts. Local parameters refine geometry; no stability claims. |
| A generic solver becomes a custom force-field research project. | Ship the qualitative objective with explicit tolerances and compact data tables. Add higher-fidelity terms only to satisfy a tested behavior. |
| The 21-element baseline hides difficult heavier-element/ring cases. | Inventory every shipped local environment in G1; test these before broad content expansion, and surface failures instead of using universal tetrahedral defaults. |
| Physics and hands compete for transforms or silently change identity. | One pose owner, explicit pinning, separate detach preview, revisioned edits and stereo constraints. |
| Ionic charge disappears on bond removal in the old link-derived model. | Store charges explicitly before extending ionic manipulation; migrate and test legacy association semantics. |
| General geometry is assumed to predict boiling points or reactions. | Retain verified property profiles and explicitly authored transformations; the solver never invents those results. |
| Scope grows through supporting tools while the primary interaction stays unfinished. | Put G1/G2 and interaction validation ahead of new catalog/station work; keep tools contextual and optional for users. Preserve full release commitments and report schedule risk honestly. |

The 11-04 core deadline is at risk until G1 coverage and G2 timing are measured; the new model
is substantive work, not a documentation-only completion. Record a missed date and its impact
in STATUS rather than weakening the model's accuracy, device evidence or full sandbox goal.
