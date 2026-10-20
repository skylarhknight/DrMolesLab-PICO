# Status and decisions

<summary>
Revised 2026-10-20. Confirmed: custom CLI, PICO primary, Meta Quest build compatibility.
No application source, CLI definition, or device evidence was supplied for this revision.
Implementation is UNASSESSED, not presumed unstarted; preserve existing repository progress.
</summary>

<confirmed>
Dr. Mole's Miraculous Laboratory is a playful, educational XR chemistry sandbox emphasizing
intuitive hands, element inspection, and molecular construction/separation. Use the team's
custom CLI workflow. Deliver on PICO first while maintaining a separate Quest build path.
The team previously preferred avoiding Gaming; no category has been selected.
</confirmed>

<baseline>
Provisional product: tabletop MR, offline single-user, curated chemistry, water-first
vertical slice, then structural comparison. Engine, language, renderer, exact PICO/Quest
models, and SDK pins are not specified. Keep an existing implementation; use language-neutral
contracts. OpenXR is a candidate shared XR boundary, subject to S0 and actual stack support.
Build profiles and capability requirements are owned by INTEGRATIONS and BUILD_AND_TEST.
</baseline>

<delivery_order>

| Slice | Scope | Gate from BUILD_AND_TEST | Evidence state |
| --- | --- | --- | --- |
| S0 | Discover CLI/stack; record target profiles; one hands interactable | PICO T0; T9 configuration/build isolation; record Quest T0 gaps | UNASSESSED |
| S1 | F01-F03: placement and water construction | Shared T1; PICO T2/T6; repeat T9 after platform changes | UNASSESSED |
| S2 | F04-F06: sample, thermal behavior, lens | T3; PICO T6/T7; Quest build regression | UNASSESSED |
| S3 | F07-F09: comparison, notebook, guidance | T4/T5; PICO T6; Quest build regression | UNASSESSED |
| S4 | Content freeze, portability, usability, release | T0-T9 for each advertised target; conditional submission checks | UNASSESSED |

</delivery_order>

<open_decisions>

| ID | Decision | Resolution needed |
| --- | --- | --- |
| D01 | Competition participation, category, division | Confirm current submission intent/history; apply only the relevant release checklist. |
| D02 | Existing CLI, stack, target identities and pins | Discover command/config paths; fill BUILD_AND_TEST command mapping and INTEGRATIONS compatibility record. |
| D03 | Chemistry content approval | Review data, geometry, and teaching text before experiments are release-ready. |
| D04 | Interaction tuning | Test join/detach thresholds and tracking recovery on each target; do not assume shared thresholds. |
| D05 | Supported hardware and capability floors | Name exact headsets/OS, verify hands/passthrough, choose supported render rates, record surface fallback. |

</open_decisions>

<updates>
States: UNASSESSED, NOT_STARTED, IN_PROGRESS, BLOCKED, VERIFIED. Reconcile with code before
assigning implementation state. Record verification by target/device; one headset cannot
verify the other. Inapplicable optional capabilities are N/A with a reason, not passes.
Append material decisions as `date | ID | decision | evidence/reason`.

2026-10-20 | PLATFORM | Custom CLI; PICO primary; Quest build support; engine unspecified |
Explicit user direction. Earlier Unity/Meta-only defaults are superseded, not migrated code.

2026-10-20 | D02 | Unity 6000.3.25f1, PICO XR SDK (PICO-native loader), URP 17.3.0, XRI 3.4.0, XR Hands 1.7.3, Android IL2CPP ARM64, min SDK 29, app ID `com.drmoleslab.pico`; targets `pico swan`, `pico 4 ultra` |
Source: `.pico-cli/config.json`, `Packages/manifest.json`, `ProjectSettings`. SDK packages track `#main` (unpinned). Quest build path not yet started.

2026-10-20 | S0 | IN_PROGRESS: `Assets/Scenes/LabMain.unity` has XR Origin with VST, controllers, hands, grab broker |
Set up via pico_xr_* MCP tools. Not built or run on a device; PICO T0 unverified.

2026-10-20 | S0 | Editor play-mode smoke test passed (0 errors); `Atom_Placeholder` is grabbable; hand interactors rebuilt (0 missing scripts) |
`LabMain` is the only Build Settings scene. Hand tracking on the PICO-native loader (no XR Hands subsystem in Editor) is unverified until a device run. PICO validator open items: keystore/key unset (deferred by user).

2026-10-20 | D02 | CLI mapping and compatibility record filled in BUILD_AND_TEST and INTEGRATIONS |
Build/test-runner and Quest profile commands remain UNRESOLVED.

2026-10-20 | D05 | PARTIAL: supported PICO targets PICO 4 Ultra and PICO Swan; no physical headset available, emulator only |
User answer. OS/runtime versions and refresh rate not yet named. Emulator results are not device verification, so T0/T2/T6/T7 stay NOT_RUN.

2026-10-20 | QUEST | Intent: separate Quest build profile, kept apart from PICO. Not created |
Unity exposes no public API to create build profiles, and `unity build --create-profile` needs the project closed in the Editor. XR loaders are per build target, not per profile, so a Quest build also needs a pre-build step that switches loader, features and app ID. Meta XR Core SDK and OpenXR packages are installed but unconfigured.

Test evidence belongs under target-separated `artifacts/` paths in BUILD_AND_TEST.
</updates>
