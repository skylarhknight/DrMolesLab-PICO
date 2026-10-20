# Dr. Mole's Miraculous Laboratory

<summary>
Hands-first XR chemistry workshop: PICO is primary, Meta Quest is the secondary build target.
Use the team's custom CLI and existing repository stack. This pack contains specifications,
not application code, a CLI implementation, installed SDKs, or compiled APKs.
</summary>

## Product

Build a molecular model, generate a material sample, manipulate conditions, and reveal
molecular behavior. Prioritize understandable hands and curated chemistry over breadth.

## Use this pack

Merge `AGENTS.md`, this README, and `docs/` into the repository; preserve existing code,
commands, configuration, and progress. [AGENTS.md](AGENTS.md) routes tasks to their canonical
specification. [STATUS.md](docs/STATUS.md) distinguishes confirmed platform decisions from
provisional product details and unverified implementation.

The revision removes mandatory Unity/C#/Meta-stack assumptions. It does not mandate a new
engine. [INTEGRATIONS.md](docs/INTEGRATIONS.md) owns platform boundaries;
[BUILD_AND_TEST.md](docs/BUILD_AND_TEST.md) owns CLI discovery, separate build profiles, and
release-specific requirements. OpenXR is a preferred portability path when compatible with
the existing stack, not an instruction to replace it.

## First agent task

```xml
<task>
  <goal>Assess and complete S0 from docs/STATUS.md.</goal>
  <scope>Existing CLI and stack; PICO smoke test; Quest build-isolation check.</scope>
  <exclude>Engine migration, new CLI, new chemistry features, category changes.</exclude>
  <deliver>Actual command mapping, target evidence, changed files, blockers.</deliver>
</task>
```

Unspecified CLI syntax, versions, and headset models remain unresolved until inspected.
The Meta competition checklist is conditional release guidance, not a PICO runtime dependency.
