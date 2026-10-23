# Status and decisions

<summary>
Revised 2026-10-20. Confirmed: custom CLI, PICO primary, Meta Quest build compatibility,
Meta VR Start competition entry (Quest judged build due 2026-11-18). Repository has a configured
Unity XR rig, M0-M2 water-loop code, dev and release-config APKs for both targets, emulator smoke
results, and no device evidence.
First vertical slice = S0 close-out + S1 + S2 (water loop), frozen 2026-11-16. See roadmap.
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
| S0 | Discover CLI/stack; record target profiles; one hands interactable | PICO T0; T9 configuration/build isolation; record Quest T0 gaps | IN_PROGRESS: CLI test/build verified, both APKs build, T9 config/package isolation checked; device T0 NOT_RUN |
| S1 | F01-F03: placement and water construction | Shared T1; PICO T2/T6; repeat T9 after platform changes | IN_PROGRESS: implemented; T1 passed (EditMode); T2/T6 NOT_RUN |
| S2 | F04-F06: sample, thermal behavior, lens | T3; PICO T6/T7; Quest build regression | IN_PROGRESS: implemented; T3 unit passed; Quest build passes; device/stereo lens NOT_RUN |
| S3 | F07-F09: comparison, notebook, guidance | T4/T5; PICO T6; Quest build regression | IN_PROGRESS: implemented 2026-10-22; T4/T5 unit tests pass (EditMode 79/79); Editor play-mode checks done; builds and device runs NOT_RUN |
| S4 | Content freeze, portability, usability, release | T0-T9 for each advertised target; conditional submission checks | NOT_STARTED |

Reconciled with code 2026-10-20 (end of day): M0-M2 code exists under `Assets/DrMole/`; 47 EditMode
tests pass. Nothing has run on a headset. Emulator results are in `artifacts/pico/verification.md`.
</delivery_order>

<roadmap>
First vertical slice: place bench → take H/O → build water → generate sample → turn thermal
dial (liquid↔vapor) → Why Lens pluck/return (EXPERIENCE 0:00-2:15). Because of D01, Quest is a
parallel delivery track with device gates, not only a T9 isolation check. PICO stays primary.
Dates are targets; record slips as dated updates.

| Milestone | Window | Scope | Exit gate |
| --- | --- | --- | --- |
| M0 = S0 close-out | 10-20 → 10-23 | Doc fixes; EditMode test runner via CLI; first PICO dev APK via `ProjectBuilder.BuildPico`; emulator install/launch; Quest OpenXR loader + Meta Quest, hand tracking subsystem, hand-tracking aim, passthrough via installed Meta XR Core SDK; first Quest dev APK | One passing test through CLI; both APKs build; merged manifests/libs inspected (T9) |
| M1 = S1 | 10-23 → 11-02 | Domain graph + GraphEditor + CHEM01 + labeled recognition; water definition (Draft); manual bench placement; H/O/C cabinet; join/move/detach/undo/reset with preview/commit | T1 green; PICO build + emulator smoke; Quest build regression + T9 |
| M2 = S2 | 11-02 → 11-11 | Water behavior profile; Matter Maker; thermal dial; Why Lens (verify both eyes); minimal skippable caption guidance (F09 subset, needed for judges) | T3 green; both builds; first Quest device run of full loop (T0/T2) |
| M3 = harden + submit | 11-11 → 11-18 | Quest T0/T2/T6 subset/T7; perf pass; source verification flips water content to Verified; release signing; `Competition` channel upload, access link, <3 min video | Submission frozen 11-16; submitted before 2026-11-18 12:00 PST |

Unity mapping of ARCHITECTURE modules is recorded in ARCHITECTURE `<layout>`.
S3 (F07 comparison, F08 Discovery Cabinet, F09 guidance) joined the competition slice on 2026-10-22 (user decision), so the judged build follows the full EXPERIENCE 0:00-5:00 flow.

Blockers to resolve during the slice:
- Quest hardware: team has a Quest for later testing (2026-10-20). Needed in hand by M2
  (first full-loop Quest run) at the latest; confirm model is Quest 3/3S (judging hardware).
- PICO: local iteration on emulator; device gates run by an external tester with hardware.
  Their results count as device evidence only with headset model/OS, build hash and logs recorded.
- Meta developer account/app for the `Competition` release channel.
- PICO SDK crash (emulator-observed, development builds only): `PXR_Loader` log-level-change
  handler calls `PLog.d` -> `Time.frameCount` off the Unity main thread -> SIGABRT. Triggered when
  the system raises the Unity log level (pre-display diagnostic, bug reports). Release builds skip
  Unity's thread check and survive (2026-10-20). Upstream report draft:
  `artifacts/pico/upstream-plog-crash.md` (one-line fix: `showFrameCount: false`). Package tracks
  `#main`; report upstream or pin a fixed revision. External tester should run release builds.
- PICO emulator: app's VST state never reaches active, so passthrough runs cannot be inspected
  there. Interaction (T2) on the emulator is untested.
- Release keystores by M3 (dev builds use debug signing). Owner: user; created outside the repo
  (BUILD_AND_TEST Package/release row). Quest uploads must keep the same key for every version.
- M3 items needing the user: Quest 3/3S device runs (T0/T2/T6/T7), Meta developer app +
  `Competition` channel upload and access link, <3 min public video, description/track/division.
</roadmap>

<open_decisions>

| ID | Decision | Resolution needed |
| --- | --- | --- |
| D01 | Competition participation, category, division | PARTIAL: entering (2026-10-20). Category/division, eligibility and Meta developer app still to confirm. |
| D02 | Existing CLI, stack, target identities and pins | Discover command/config paths; fill BUILD_AND_TEST command mapping and INTEGRATIONS compatibility record. |
| D03 | Chemistry content approval | RESOLVED 2026-10-20: verify against reliable sources (CONTRACTS `<content_verification>`), no human reviewer. Draft allowed in dev builds; release builds require Verified. |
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

2026-10-20 | D02 | Unity 6000.3.25f1, PICO XR SDK (PICO-native loader), URP 17.3.0, XRI 3.4.0, XR Hands 1.7.3, Android IL2CPP ARM64, min SDK 32 (corrected from 29 on 2026-10-20 per `ProjectSettings`), app ID `com.drmoleslab.pico`; targets `pico swan`, `pico 4 ultra` |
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

2026-10-20 | QUEST | Supersedes entry above: empty `PICO`/`Quest` build profiles exist in `Assets/Settings/Build Profiles/`; `ProjectBuilder.BuildQuest` swaps loader and app ID (`com.drmoleslab.quest`) |
Commits 87c44cc, 0b4d15b. Compiles; never run. Quest OpenXR features (Meta Quest, hands, passthrough) still unconfigured.

2026-10-20 | D01 | Entering Meta VR Start Developer Competition |
User answer. Quest 3/3S hands-only build via `Competition` channel due 2026-11-18 12:00 PST; BUILD_AND_TEST `<meta_competition_only>` now applies.

2026-10-20 | SLICE | First vertical slice = S0 close-out + S1 + S2 (water loop); freeze 2026-11-16 |
User answer. Milestones M0-M3 in `<roadmap>`.

2026-10-20 | D05 | Quest available to team for later testing; PICO device testing delegated to an external tester with hardware; local PICO work on emulator |
User answer. Exact Quest model and PICO tester's headset/OS still to record.

2026-10-20 | D03 | Human chemistry review replaced by verification against reliable sources; Draft content allowed in dev builds, release builds require Verified |
User direction. Procedure in CONTRACTS `<content_verification>`; release check to be added to `ProjectBuilder` with the content loader (M1).

2026-10-20 | M0-M2 | IMPLEMENTED, device-unverified: domain/application/interaction/content + Unity presentation for the water loop |
`Assets/DrMole/` (Domain, Application, Interaction, Content, Presentation, Platform/{Common,Pico,Quest}, App, Editor, Tests). EditMode 47/47 passed via `unity test`. Water content Verified against S14/S15/S16/S17/S18; release builds fail on Draft content (`ContentReleaseCheck`).

2026-10-20 | T9 | Both dev APKs build; per-target isolation enforced |
`VendorLibraryStrip` removes the other vendor's native plugins from each Gradle project (PICO build had duplicate `libopenxr_loader.so` from OVRPlugin). Removed Meta-generated `Assets/Plugins/Android/AndroidManifest.xml` (Quest-only entries leaked into PICO; broke build). Meta's manifest patcher runs on every Android build, so `QuestXRSetup` sets hand-tracking/passthrough config only for Quest and `ProjectBuilder` restores it. Evidence: `artifacts/{pico,quest}/verification.md`.

2026-10-20 | S0 | PICO blocks Spatial Mesh, Plane Detection and Locomotion disabled via `pico_xr_*` |
Unused in this slice; spatial blocks forced a SPATIAL_DATA prompt and drew broken magenta meshes; locomotion (move/teleport/gravity) conflicts with a tabletop MR lab (EXPERIENCE). Re-enable through the MCP tools if surface detection is promoted.

2026-10-20 | PICO emulator | Installs and launches; lab builds; opaque diagnostic build renders the lab; passthrough runs abort after ~8 s (PICO SDK bug above). T0 NOT_RUN |
Emulator PICO Swan image, Android 36. Not device verification.

2026-10-20 | M3 | Local hardening done; device, signing and submission steps remain with the user |
Quest target SDK pinned to 34 (Meta rule: immersive 32-34, Android 14 since 2026-03-01). `ManifestPermissionStrip` removes Unity-added RECORD_AUDIO/MODIFY_AUDIO_SETTINGS/BLUETOOTH (both targets) and INTERNET (release). Perf: no boxed enumerator in `MolecularGraph.Degree` hot path; molecule visibility toggled on change only. Handedness: "Swap sides" mirrors stations; docked Why Lens now follows the bench. Release-config APKs build for both targets (debug keystore); EditMode 47/47. Evidence: `artifacts/{pico,quest}/verification.md`.

2026-10-20 | PICO emulator | Release build survives the log-level event that aborts dev builds; alive at 35 s |
Same pre_display trigger; `PLog.d` ran on the Android UI thread without Unity's dev-only thread check. Not device verification.

2026-10-21 | F01 | IMPLEMENTED, device-unverified: table placement on PICO + digital bench override |
`SurfacePicker`/`ISurfaceSource` (Application), `PicoSurfaceSource` (PXR plane detection, `QuestSurfaceSource` reports Unavailable), `BenchPlacement` chooser, bench modes Scanning/OnTable/Digital (digital bench gets legs). Plane detection re-enabled through `PXR_ProjectSetting.planeDetection`, not the MCP plane block (no visualizer); PICO builds now request SPATIAL_DATA once; denial falls back to the digital bench without re-prompting. EditMode 56/56 in Editor. Hardening: stop during the permission prompt stops the provider once started; passthrough loss pauses the search and hides "Use this table", resuming when it returns; PICO `RecenterSuccess` (raised off the main thread, only counted) bumps `SpaceRevision`, which cancels spatial previews, clears the SDK's cached plane poses and rescans (table) or re-places (digital). Plane poses are tracking-space (SDK queries with base space 0) and mapped through the camera parent; restarting detection does not re-prompt (SDK checks the grant first). Editor menu `DrMole > Simulate Surface` (Off/Table/No Table/Permission Denied, plus table removal and recenter in play mode) exercised every path in play mode. Device run (T6) and T9 manifest check pending.

2026-10-22 | SLICE | S3 joins the competition slice (user) |
The judged build includes F07-F09. Freeze is still 2026-11-16. Ethanol and dimethyl ether content must be Verified for release builds.

2026-10-22 | S3 | IMPLEMENTED, device-unverified: comparison, Discovery Cabinet, full guidance |
F07: ethanol and dimethyl ether compounds and `reference-phase` profiles, Verified against S11/S12 (NIST Tboil 351.5 ± 0.2 K and 248.3 K; ethanol Tfus 159 K). Conformers: ethanol uses the S19 Cartesians; dimethyl ether is rebuilt from S20 r_s internal coordinates, because the page's Cartesian block is approximate (redundant H-C-H angle 109.84° vs listed 109.21°). `ComparisonStand` holds two independent reference samples; reference samples reject temperature changes. The Matter Maker and chamber now track only their own sample, and the Matter Maker sends comparison structures to the stand. F08: `DiscoveryService`, `GraphCommand.Restore`, `FileDiscoveryStore`, and `DiscoveryCabinet` with grabbable specimen cards and the save-unsaved-work prompt. F09: Compare/SaveDiscovery steps, `GuideCue` (ring plus "Here" marker, ghost-atom demonstration), intro skip for returning users, and Replay that no longer asks to re-place the bench. Evidence: EditMode 79/79 (CLI and Editor). Editor play mode (no XR runtime) confirmed: load and make both samples (vials show liquid/gas), save, then reset and pull the card to get the prompt, then restore both models and samples; the card persists across play sessions; the intro flag skips to Sandbox; a corrupt file is set aside with a status message; the Matter Maker redirect works. Layout checked in renders and adjusted. Builds 2026-10-22 (commit 5ad105b): PICO dev, Quest dev and Quest release all succeed; the Quest release passes `ContentReleaseCheck`, so all shipped content is Verified. Manifests gained no permissions from S3. Quest release has HAND_TRACKING only. The Quest dev APK lists FOREGROUND_SERVICE and FOREGROUND_SERVICE_MEDIA_PROJECTION, which the 2026-10-20 dev record did not list: the source is unidentified, and they are absent from the release build. Pending: Android `File.Replace` behaviour, comfort tuning of model positions and card pull on device.

Test evidence belongs under target-separated `artifacts/` paths in BUILD_AND_TEST.
</updates>
