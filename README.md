# Dr. Mole's Miraculous Laboratory

<summary>
A complete, polished, hands-first XR chemistry laboratory: build molecules, experiment with
materials, reveal molecular behavior, and collect discoveries. PICO is the primary delivery
target; Meta Quest has a separate supported build and device-validation path.
</summary>

## Product

Deliver an inviting laboratory with mixed-reality and immersive VR modes, a substantial
verified chemistry catalog, guided experiments and open exploration, expressive Dr. Mole
guidance, finished art and audio, accessible interaction, and dependable saved discoveries.
The water loop and five-minute introduction are the opening experience, not the whole app.

[FEATURES.md](docs/FEATURES.md) defines the full release scope and completion criteria.
[EXPERIENCE.md](docs/EXPERIENCE.md) defines interaction, comfort, and presentation quality.
The competition build is a milestone; its schedule does not shrink the finished product.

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
