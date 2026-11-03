# Dr. Mole's Miraculous Laboratory

<summary>
A complete, polished, hands-first XR molecule sandbox: build, grab, reshape, take apart and
recombine structures through satisfying, chemistry-informed interactions. PICO is the primary delivery
target; Meta Quest has a separate supported build and device-validation path.
</summary>

## Product

The sandbox is the primary experience in mixed reality and immersive VR. The chemistry model
generates bonding assistance and molecular geometry; the catalog supplies identification,
verified facts and validation references. Supported uncatalogued structures remain fully
editable. Inspection tools, samples, conditions and optional Dr. Mole guidance support free
exploration. Finished art/audio, accessible interaction and dependable saves complete the app.
Onboarding teaches the interaction vocabulary and immediately opens free play.

[FEATURES.md](docs/FEATURES.md) defines the full release scope and completion criteria.
[EXPERIENCE.md](docs/EXPERIENCE.md) defines interaction, comfort, and presentation quality.
[CHEMISTRY.md](docs/CHEMISTRY.md) specifies the generative model, scientific coverage,
implementation sequence and senior engineering review; G1-G3 are implemented with shared tests, device tuning (G4) is not.
The complete, polished app is due 2026-11-15; [ROADMAP.md](docs/ROADMAP.md) schedules it.

## Development

The repository contains a Unity/C# application under `Assets/DrMole/`, target build entry
points under `Assets/Editor/Build/`, and SDK configuration/locks under `Packages/`.
Preserve the team's existing `pico-cli` / `unity` CLI workflow and target isolation.
[BUILD_AND_TEST.md](docs/BUILD_AND_TEST.md) records commands and release gates;
[INTEGRATIONS.md](docs/INTEGRATIONS.md) records target capabilities and compatibility.

Read [AGENTS.md](AGENTS.md), then [STATUS.md](docs/STATUS.md), before making changes.
STATUS separates implemented behavior, build evidence, device evidence, and planned work.
Expanded scope is a delivery requirement, not a claim that the features already exist.
Complete requested work in verifiable increments while retaining the full product goal.
