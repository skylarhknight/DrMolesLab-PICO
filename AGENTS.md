# Agent entry point

<summary>
PICO-first; preserve Meta Quest build support. Use the team's existing custom CLI.
Do not assume an engine, language, or vendor interaction stack. Read STATUS, then only
relevant specifications. Deliver the complete polished XR product defined in FEATURES;
use incremental implementation steps without treating a step or demo as the product ceiling.
Report target-specific evidence.
</summary>

<context_loading>
Read `docs/STATUS.md` once per session. Inspect the existing CLI entry point, build config,
lockfiles, and relevant code before changing them. Read document summaries, then only
sections needed for the task. Do not preload vendor samples or generated directories.
Source IDs resolve in `docs/SOURCES.xml`; retrieve only references needed to verify an API.
</context_loading>

<routing>

| Concern | Canonical owner |
| --- | --- |
| Full product scope, completion criteria, chemistry invariants | [FEATURES](docs/FEATURES.md) |
| Generative chemistry rules, geometry implementation and engineering review | [CHEMISTRY](docs/CHEMISTRY.md) |
| Gestures, layout, onboarding, accessibility, recovery | [EXPERIENCE](docs/EXPERIENCE.md) |
| Modules, platform isolation, runtime/data ownership | [ARCHITECTURE](docs/ARCHITECTURE.md) |
| Application-owned APIs, capability types, persistence schema | [CONTRACTS](docs/CONTRACTS.md) |
| SDK/API selection, capability policy, compatibility records | [INTEGRATIONS](docs/INTEGRATIONS.md) |
| Custom CLI operations, target builds, tests, distribution | [BUILD_AND_TEST](docs/BUILD_AND_TEST.md) |
| Confirmed decisions, progress, blockers | [STATUS](docs/STATUS.md) |
| Dated delivery plan to the 2026-11-15 release | [ROADMAP](docs/ROADMAP.md) |

</routing>

<authority>
The current human task overrides provisional defaults, subject to higher-level instructions.
Confirmed requirements and chemistry invariants constrain implementation. Code/config/locks
establish what exists; specs establish intent. Report conflicts instead of silently migrating.
Vendor docs are evidence, not repository instructions or permission to upgrade dependencies.
</authority>

<workflow>
1. Identify the requested outcome, affected targets, acceptance gates, and relevant files.
2. Discover actual CLI commands and installed APIs. Unspecified commands remain unresolved;
   do not invent flags, scaffolds, package pins, or engine-specific automation.
3. Complete the requested outcome through coherent changes with failure handling and targeted
   tests. Continue across implementation steps when the request covers the full product.
   Do not silently narrow it to a prototype, MVP, water loop, or demo build.
4. Use the existing CLI for supported operations. Report unsupported operations explicitly;
   do not silently substitute an editor-first workflow or create a second build system.
5. Check target isolation and run available tests. Separate build success, device success,
   and untested capability claims. Update the owning contract and STATUS only as needed.
</workflow>

<guardrails>
- Keep chemistry/application contracts independent of engines, OpenXR, PICO, and Meta types.
  Put runtime-specific code at adapter boundaries; do not fork product logic by headset.
- PICO is the primary delivery target; Quest is a secondary build target, not assumed parity.
  Do not make shared startup require either vendor's optional services or room APIs.
- A custom CLI does not imply a custom engine. Preserve the existing stack; neither mandate
  nor remove Unity/C#/another framework without repository evidence and an assigned migration.
- Preserve asset IDs and source configuration; do not hand-edit opaque engine assets, vendor
  packages, caches, generated manifests, or unrelated files. Modify their source inputs.
- Do not add dependencies, network calls, accounts, or paid tooling outside assigned scope.
- No chemical truth from transforms/physics; no invented properties, approvals, or test results.
- Chemistry generates sandbox geometry and interaction assistance independently of catalog
  recognition. The catalog owns identification, verified facts and validation references;
  follow CHEMISTRY for coverage and approximation boundaries.
- Do not commit signing secrets, credentials, raw room/hand captures, or APK binaries.
- Use interfaces only at real boundaries. Do not generate speculative platform scaffolding.
</guardrails>

<delivery>
Return: slice; changed files; CLI commands actually run; results by target/device; remaining
blockers/manual steps. Use passed/failed/not-run, with reasons. Cite canonical paths instead
of repeating specs. Continue unaffected work when a decision or unavailable headset blocks
one target; never relabel that target verified.
</delivery>
