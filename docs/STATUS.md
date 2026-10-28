# Status and decisions

<summary>
Revised 2026-10-24. Confirmed: complete polished XR application, custom CLI, PICO primary,
Meta Quest delivery path, and Meta VR Start competition entry. FEATURES F01-F18 now define
the product; the water loop and competition build are milestones, not scope ceilings.
Existing Unity code implements the introductory loop, comparison, discoveries and guidance,
with 2026-10-24 UI changes and prior build/emulator evidence recorded below. No headset
verification is recorded. Expanded content, VR and release polish remain delivery work.
</summary>

<confirmed>
Dr. Mole's Miraculous Laboratory is a playful, educational XR chemistry sandbox emphasizing
intuitive hands, element inspection, and molecular construction/separation. Use the team's
custom CLI workflow. Deliver the full FEATURES scope on PICO first with a separately validated
Quest release path. Preserve scientific accuracy, accessibility, target isolation and honest evidence.
The team previously preferred avoiding Gaming; no category has been selected.
</confirmed>

<baseline>
Confirmed product direction (2026-10-24): complete MR and immersive VR chemistry laboratory,
full guided/free-exploration journey, expanded verified content, polished character/art/audio,
accessible hands/controller interaction, persistent discoveries/progress and reliable releases.
Offline use of the core lab remains a capability, not a breadth limit. Former water-only,
three-compound, six-save and blanket deferred/excluded scope restrictions are superseded.

Existing stack: Unity 6000.3.25f1, C#, URP and the team's pico-cli/unity workflow. Preserve its
source, configuration and locks. Exact tested headset/OS combinations and render rates still
need device evidence (D05). New requirements are not implemented simply by changing these docs.
FEATURES owns release scope; BUILD_AND_TEST owns T0-T14; INTEGRATIONS owns capability fallbacks.
</baseline>

<delivery_order>
Implementation increments serve the full app; none is an independent definition of completion.
States below summarize existing records, not a fresh code/build/device verification.

| Workstream | Scope | Acceptance gates | Evidence state |
| --- | --- | --- | --- |
| S0-S2 foundation | Existing placement, construction, water, chamber and lens | T0-T3/T6/T7/T9 | IN_PROGRESS: prior unit/build/emulator evidence; all headset gates NOT_RUN |
| S3 comparison/collection/guidance | Existing F07-F09 plus 2026-10-24 palm menu/tooltips/table | T4/T5/T6/T9 | IN_PROGRESS: latest recorded EditMode 82/82 and PICO release emulator run; Quest regression after UI changes NOT_RUN |
| R1 full journey and interaction | F01/F03/F08-F10/F12/F15/F16; home/library/resume/settings, collection paging, accessible hands/controllers | T2/T5/T6/T8/T11/T12 | IN_PROGRESS: F10 library first slice 2026-10-27 (EditMode/PlayMode/builds; device NOT_RUN); other new requirements NOT_STARTED |
| R2 chemistry and experiments | Complete FEATURES content families; F02-F07/F10/F11; versioned rules, catalog, pressure, overlays, chirality, reactions | T1/T3/T4/T10/T12 | IN_PROGRESS: F11 authored reactions first slice 2026-10-28 (EditMode/PlayMode/signed builds; device NOT_RUN); pressure, overlays, chirality NOT_STARTED |
| R3 modes and spatial integration | MR/VR, scene transitions, supported occlusion/anchors and fallbacks; F01/F17 | T0/T2/T6/T9/T14 | NOT_STARTED for new VR/anchor/occlusion requirements; PICO placement already implemented, device-unverified |
| R4 presentation and polish | Finished lab/Dr. Mole assets, animation, lighting, audio, captions, accessibility; F09/F13-F15 | T6/T7/T8/T11/T14 | IN_PROGRESS in existing UI work; full polish acceptance NOT_RUN |
| R5 release qualification | Full catalog/journey, migration, performance, comfort, signed updates, distribution/support; F18 | All applicable T0-T14, separately by target/device | NOT_STARTED; signing, device validation and release-route blockers remain |

R1-R4 can advance together where dependencies permit. Run target regressions throughout;
reserve R5 for final qualification, not first device or accessibility testing.
</delivery_order>

<roadmap>
The full release is governed by FEATURES `<definition_of_done>` and T0-T14. No date is assigned
for full completion until remaining content, implementation and device work are estimated.
Do not delete requirements to meet the competition date or label its checkpoint as the full app.

| Milestone | Scope | Exit gate / schedule |
| --- | --- | --- |
| Existing foundation (historical M0-M2) | Water loop, comparison, cabinet and guidance; preserve recorded implementation/evidence | Close remaining device gates and the latest Quest regression; see S0-S3 above |
| Competition checkpoint (historical M3) | Demonstrate the implemented lab journey, including F07-F09, with polished hands interaction on judging hardware | Existing target freeze 2026-11-16 and submission 2026-11-18; reverify external rules before release. This checkpoint does not waive full-product requirements. |
| Complete feature/content implementation | R1-R4, all F01-F18 and content-family coverage, contract/save migrations | Each feature has verified content and passing relevant tests; no missing implementation relabeled as optional hardware capability |
| Polished release candidate | Entire journey on PICO and Quest, both modes/input paths, finished assets, accessibility and recovery | T0-T14; no open release-blocking defects; named device/performance evidence |
| Full release | Signed install/update packages, support/privacy/credits and distribution metadata | R5 gates pass; publication through the chosen target routes with required account access |

Next implementation work: inventory F01-F18 against current code/assets, select exact expanded
catalog entries and their rule/profile dependencies, then complete the R1 journey and shared
contracts while scheduling headset checks early. Continue through the requested product outcome;
an inventory, a prototype or one passing increment does not complete a full-app request.

Current blockers and external steps:

- Quest hardware: team has a Quest for later testing (2026-10-20); confirm exact model/OS
  and arrange the first full-loop device run. Competition judging hardware was recorded as Quest 3/3S.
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
- Release keystores for competition/full release (dev builds use debug signing). Owner: user; created outside the repo
  (BUILD_AND_TEST Package/release row). Quest uploads must keep the same key for every version.
- Competition items needing the user: Quest 3/3S device runs (T0/T2/T6/T7), Meta developer app +
  `Competition` channel upload and access link, <3 min public video, description/track/division.
</roadmap>

<open_decisions>

| ID | Decision | Resolution needed |
| --- | --- | --- |
| D01 | Competition participation, category, division | PARTIAL: entering (2026-10-20). Category/division, eligibility and Meta developer app still to confirm. |
| D02 | Existing CLI, stack, target identities and pins | Stack/commands recorded in BUILD_AND_TEST and INTEGRATIONS; dependency reproducibility and target configuration still need release qualification. |
| D03 | Chemistry content approval | RESOLVED 2026-10-20: verify against reliable sources (CONTRACTS `<content_verification>`), no human reviewer. Draft allowed in dev builds; release builds require Verified. |
| D04 | Interaction tuning | Test join/detach thresholds and tracking recovery on each target; do not assume shared thresholds. |
| D05 | Supported hardware and capability floors | Name exact headsets/OS, verify hands/passthrough, choose supported render rates, record surface fallback. |

</open_decisions>

<updates>
States: UNASSESSED, NOT_STARTED, IN_PROGRESS, BLOCKED, VERIFIED. Reconcile with code before
assigning implementation state. Record verification by target/device; one headset cannot
verify the other. Inapplicable optional capabilities are N/A with a reason, not passes.
Append material decisions as `date | ID | decision | evidence/reason`.
Historical entries retain what was true then. The 2026-10-24 FULL_SCOPE decision supersedes
earlier scope restrictions and milestone ceilings; earlier test results remain historical evidence.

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

2026-10-24 | UI | IMPLEMENTED, device-unverified: tooltips, palm menu, periodic table (user request: fewer buttons and pop-ups) |
Bench buttons went from 18 to 1 (Confirm, shown only while placing; the placement and save-prompt modals keep theirs). Actions moved to `HandMenu`: palm-up on the menu hand (left, right when swapped), controller menu button as fallback. `Tooltip` (ray hover via XRI, fingertip proximity via XR Hands, `Flash` for results) replaces station titles, hints and status lines; the cradle and Matter Maker pad are ray-only so building does not trigger them. Matter Maker makes a sample when a model rests on the pad for 0.75 s (once per edit). Load comparison also makes both reference samples. Undock moved to the menu (shown only while a model is docked). F02: `PeriodicTable` replaces `AtomCabinet`; 118 elements from S18 (PubChem CSV, fetched 2026-10-24) in `periodic-table.json`; row/column derived from atomic number; H/C/O values match the existing element cards (test). `Element` stays H/C/O. Controller ray + trigger now presses buttons (`PokeButton`; the starter rig maps Select to grip). EditMode 82/82. PICO release build runs on the emulator with no exceptions; screenshots checked. Pending: palm-menu comfort and tooltip proximity distance on device; Quest build regression.

2026-10-24 | FULL_SCOPE | Full polished XR application replaces the prototype/vertical-slice product ceiling |
User requested removal of documentation limits that shrink scope. FEATURES F01-F18 and its
content-family matrix now require the complete journey, broader verified chemistry, pressure,
overlays, chirality, authored reactions, MR/VR, collection/progress, finished art/audio,
accessibility and release reliability. Six cabinet slots and H/C/O-only rules are current
implementation facts, not permanent product limits. README/AGENTS and the canonical experience,
architecture, contracts, integrations and build gates are aligned. Competition dates remain
checkpoint targets, not a reduction of release scope. This change edits documentation only;
no new runtime features, chemistry verification, builds or device passes are claimed.

2026-10-25 | F02/F03 | IMPLEMENTED, device-unverified: covalent nonmetals buildable (user request) |
`Element` appends N, F, Si, P, S, Cl, Se, Br, I, B (H/C/O keep 0-2 for saves); CHEM06 limits from S21. Their periodic-table tiles are grabbable; element cards copy S18 rows. Catalog adds ammonia, phosphine, hydrogen sulfide/selenide/fluoride/chloride/bromide/iodide, silane, boron trifluoride, bromine and carbon tetrachloride: CCCBDB Cartesians (S34-S45) and reference-phase profiles with Tboil/Tfus from NIST WebBook (S24, S26, S33) or PubChem HSDB (others), all Verified 2026-10-25. Bromine and carbon tetrachloride are liquids at 25 °C; the rest are gases. The Matter Maker names a recognized reference compound and its phase instead of pointing to the comparison stand. Atoms now show their symbol facing the viewer (non-color cue); new elements use CPK colors on runtime copies of the carbon material and period 3+ atoms are drawn larger. `Formula()` uses full Hill order. Loader rejects reference profiles whose melting point is at or above the reference temperature. EditMode 89/89. Pending: device check of atom labels, colors and tile grabbing on PICO and Quest.

2026-10-25 | F03 feedback | IMPLEMENTED, device-unverified: molecule creation/breakage juice |
`WorkspacePresenter` and new `MoleculeFeedback`: dashed cyan valid-join preview; cyan outline
around the held component (including docked pulls); selected connector turns red and pulses
after the existing detach threshold, with silent retreat cancellation. Successful joins grow
the bond with a soft spatial tone; successful cuts retract/pop connector halves with a short
sound and small 3D accents. Four pooled effect/audio voices, owned runtime material/clip copies,
no new packages or manual scene setup. Effects follow successful commits only; stale edits,
tracking loss, recenter and cancelled XRI selection cannot produce success effects. Pending
fragment poses now apply only after successful detach; view rebuild cancels selection safely.
Validation: EditMode 89/89; new XRI-driven PlayMode tests 6/6 (join, cut/retreat, cancellation,
stale detach, recenter, range and pooling); Editor test-camera captures inspected. Both PICO
and Quest release-configuration APKs build, with expected permissions and vendor library
isolation; signatures remain Android Debug. Actual commands/hashes/results: target
`artifacts/{pico,quest}/verification.md`; shared report/captures under
`artifacts/tests/molecule-feedback/`. Device/emulator launch, stereo comfort and audible
levels/spatialization NOT_RUN for this change. User's video link was inaccessible (HTTP 403);
implementation follows their written feedback requirements.

2026-10-25 | F01/F03 | IMPLEMENTED, device-unverified: free-floating lab, optional workbench, Toolkit (user request) |
The lab no longer builds on a bench. `LabBootstrap` places a `Workspace Frame` (old bench pose formula, so saves restore in place) and stores every station as a `ToolBody` (`Presentation/Toolkit.cs`): one each, carried by a gold grip bar (the grab registers only the grip, so tiles, dial, pad, lens and cards keep working), upright, facing the user on release. During the intro each step `Ensure`s its tool at its old bench-local slot relative to the frame; sandbox (including returning users) starts with only the guide. Palm menu: Toolkit (floating 3x3 card panel: Take out / Bring here / Put away), Workbench on/off (default off, `PlayerPrefs`), Swap hands (mirrors default slots). With the bench on and confirmed, a released tool whose base lies over the bench top or the detected table extent (`SurfaceSnap`, inset 3 cm, -5/+25 cm band) settles onto it and becomes a bench child; turning the bench off leaves tools floating in place. The cradle is its own tool (putting it away undocks); the dial travels with the chamber; the lens is a companion of its dock; comparison models appear in front of the stand; restores and Load comparison/Save discovery take out the stations they need; the Matter Maker says where to find a stored chamber. The Menu button moved to the guide panel. Recenter moves the frame and floating tools together. `BenchPlacement` lives on its own object so recenters are seen with the bench off. EditMode 95/95 (+6 `SurfaceSnap`). PlayMode 11/11: new `LabToolkitTests` boots LabMain (free start, guide spawns, grips, Toolkit, digital bench rest/ride/lift/off, simulated table beyond the bench top, recenter); `MoleculeFeedbackTests` creates the cradle tool. Off-screen renders of start, all tools floating, Toolkit and bench resting checked. PICO dev APK builds. Pending: emulator and device run (grip reach and comfort, palm Toolkit flow, real-table resting, Quest regression); tool layout is not persisted between launches.

2026-10-25 | F12/F15 | IMPLEMENTED, device-unverified: start screen with New Lab, Load Lab, Settings (user request) |
`TitleScreen` (`Presentation/TitleScreen.cs`) opens in front of the user at launch; the lab waits (`GuideFlow` stays at PlaceBench, palm menu hidden, nothing out). New Lab clears and lays out a fresh lab at the user's current position, intro on or off per Settings (default: intro until it has been finished once), and confirms before replacing a saved lab. Load Lab (only shown when `lab-session.json` exists, with its time) restores the auto-saved session in free play: the experiment through the cabinet's validated restore and each tool at its frame-relative pose; unreadable, newer or no-longer-valid sessions keep the start screen up with the reason. Autosave: every 10 s while a lab runs, on pause/focus loss/quit and on palm menu Main menu (which then clears the lab and reopens the start screen). Settings (`LabSettings`, PlayerPrefs): workbench, menu hand (also Swap hands), guided intro, sound volume (`AudioListener.volume`, 10% steps). `GraphEditor.ForgetHistory` stops Undo reaching into a previous lab. EditMode 99/99 (+3 `FileLabSessionStore`, +1 `GuideFlow.Begin/Suspend`). PlayMode 14/14 (+3: start screen and New Lab, Main menu save then Load Lab restores tools and model and New Lab confirm, Settings remembered and applied; tests use a temp session folder). Off-screen renders of main, saved, settings and confirm pages checked; text enlarged after the first render. Pending: emulator/device run, text size and reach at 0.55 m on device.

2026-10-26 | F02/T2 | IMPLEMENTED, emulator-partial: pinch to take atoms on PICO; palm menu re-arm |
On the PICO XR plugin a pinch arrives through the `PicoHandInteraction` device, which the XRI Starter Assets input actions did not bind, so hand pinch never became an XRI select or UI press. Added `<PicoHandInteraction>{LeftHand|RightHand}` bindings (pointer aim, `pinchTouched`/`graspFirm` select, `pinchValue`/`graspValue`, `pointerActivated`/`pointerActivateValue`) to `XRI Default Input Actions.inputactions`, mirroring PICO's "XRI Hand Interaction" building block (which does not save the asset in batch mode). Wording now says pinch. `HandMenu`: after an action the palm must turn away before the menu reopens; on the emulator the always-raised palm reopened the menu over the Toolkit panel and caught presses (Workbench on instead of Take out). `InputProbe` logs hand devices and interactors at the 10 s check. EditMode 99/99, PlayMode 14/14. Emulator (release): pinch-and-pull took an Si atom; Toolkit take-out "kind of works" per user, emulator hand input flaky. Device pinch/poke NOT_RUN.

2026-10-26 | F02/F03 CHEM07-09 | IMPLEMENTED, device-unverified: double/triple bonds, ionic metals, solid reference phase, 26 compounds (user request) |
Elements: Ge, As, Te, Li, Na, K, Mg, Al appended to `Element` (21 buildable). `GraphCommand.SetBondOrder` + `GraphEditor.NextBondOrder`; metal links are ionic with order = charge transferred (auto on join); `CanLink` rejects metal-metal and metal-C/Si/Ge/B/P/As. Recognition compares bond order. `Phase.Solid` from the sourced melting point (CHEM09). Saves: bond `order`, discovery and session schema 2 (v1 reads as single bonds). Presenter: 2-3 parallel sticks, dotted ionic links, ion charge labels, pinch a docked bond to cycle its order. Content S46-S90: arsine, methane, methanol, hydrogen peroxide, hydrazine, chloroform, methylamine, white phosphorus, sulfur (S8), iodine, O2, N2, CO2, ethene, acetylene, formaldehyde, hydrogen cyanide, formic acid, acetone (NIST CCCBDB geometry; methylamine, acetone, S8 and chloroform Cartesians derived from the listed internal coordinates by stated symmetry) and NaCl, KCl, LiF, KBr, MgO, MgCl2, NaOH (illustration layouts); phase data PubChem HSDB. Dropped for missing sourced data: germane (no experimental geometry), hydrogen telluride (no phase data), lithium hydride (decomposes, no boiling point), acetic acid (incomplete geometry; formic acid instead). Ge and Te are buildable but have no catalog compound yet.

2026-10-26 | F12 Settings: name labels | IMPLEMENTED, device-unverified (user request) |
Settings > Name labels (`LabSettings.NameLabels`, PlayerPrefs `drmole.namelabels`, default off). `WorkspacePresenter.ShowNames` puts a `Name Tag` label on each `ModelView`: the compound `DisplayName` once recognized, the element card name for a lone atom, none for partial models. The tag floats just above the highest atom and turns to the viewer. Settings rows were respaced to fit five rows. EditMode 139/139. PlayMode 17/17 (+1: the toggle, the NaCl and lone O tags, hiding). Pending: text size and readability on device.

| 2026-10-26 | F03/F12 reference-style molecules and free-space two-hand separation (user recording) |
Reviewed the supplied 14.4-second recording. Editable molecules now use smooth shared sphere
geometry, glossy studio shading, vivid CPK colors, smaller silver hydrogen, longer slim blue
connectors, tight mint grasp rings, and floating name/formula labels. Settings > Name labels
defaults on for new preferences and preserves saved choices; turning it off shows atom symbols.
Atoms settle smoothly into the existing sourced conformers. Cyan previews occupy the surface
gap; successful edits retain the forming/pop animation and subtle sounds. A second hand can
pull a uniquely separated graph fragment while the first anchors the molecule. Retreat,
anchor release, tracking loss and stale edits cancel; pulling-hand release confirms through
PreviewGate and retains the anchor grip across rebuilding views. Cradle editing stays available.
Changes: `Presentation/LabTheme.cs`, `WorkspacePresenter.cs`, `MoleculeFeedback.cs`,
`LabSettings.cs`, `WhyLens.cs`, `Resources/MoleculeSurface.shader` (under `Assets/DrMole/`),
the PlayMode tests, and EXPERIENCE. No package or scene migration.
Passed: 139 EditMode tests, 21 PlayMode tests, Unity render inspection, PICO and Quest
release-configuration builds, and diff checks. Commands/evidence:
`unity test . --mode EditMode --filter DrMole --output artifacts/tests/reference-style-editmode.xml --timeout 240 --json`;
same command with `--mode PlayMode --output artifacts/tests/reference-style-playmode.xml`;
target build commands, logs, provenance and hashes in
`artifacts/pico/reference-style/verification.md` and `artifacts/quest/reference-style/verification.md`.
Final rendered images: `artifacts/reference-style/final/`. Not run: physical PICO/Quest
two-hand feel, stereo visibility, sound levels, comfort and frame-time checks. Build success
is not device verification or store release approval.

2026-10-26 | F12 whole-molecule labels (user correction) |
Connected structures keep one name/formula label, with no individual atom text while held,
stretched, or ionically linked. Standalone atoms keep their own label; with name labels off,
only standalone atoms show a symbol. Updated `WorkspacePresenter.cs` and EXPERIENCE.
Fixed focused PlayMode fixture cleanup to preserve Unity's initial runner scene.
Passed: 10 existing molecule feedback tests via
`unity test . --mode PlayMode --filter DrMole.Tests.MoleculeFeedbackTests --output artifacts/tests/whole-molecule-labels.xml --timeout 120 --json`,
render inspection and diff checks. PICO/Quest builds and device checks not rerun for this label-only correction.

2026-10-27 | F10 experiment library (first slice) | IMPLEMENTED, device-unverified (user request) |
Palm menu Experiments opens a library of eight guided investigations built from existing Verified catalog
content: bond-order-gases, carbon-multiple-bonds, same-atoms-different-shape, ionic-vs-covalent,
hydride-family, hydrogen-halides, water-up-close, challenge-acetone. Objectives (Build/Sample/Compare/Lens/Save)
complete only from committed events; three progressive hints each; prerequisites suggest, never lock; End
experiment returns to free play with the lab unchanged. Explanations restate values already Verified on the cited
compounds/profiles (Verified 2026-10-27). Progress: `discoveries.json` schema 3 `completedExperiments`
(v1/v2 read as none; v3 is NewerVersion to older builds). New: `Application/Experiments.cs`,
`Presentation/ExperimentLibrary.cs`, `Tests/EditMode/ExperimentTests.cs`; changed: Content, ContentLoader,
Discovery, FileDiscoveryStore, GuidePanel, GuideCue, WhyLens, LabContext, LabBootstrap (adds
`DiscoveryDirectoryOverride` so PlayMode runs no longer write the developer's discoveries file), lab-content.json,
CONTRACTS, EXPERIENCE. Limits: Sample/Compare only work where stations already make samples (water in the
chamber; ethanol/dimethyl ether via Load comparison), so other compounds use Build objectives. A running experiment is not saved in
`lab-session.json`. Library shows up to eight cards without paging.
Passed: EditMode 155/155 (`artifacts/tests/f10-editmode.xml`); PICO and Quest release-configuration builds
(`artifacts/pico/f10/verification.md`, `artifacts/quest/f10/verification.md`). PlayMode 21/22
(`artifacts/tests/f10-playmode.xml`): new ExperimentLibrary_StartCompleteAndEnd passes;
SodiumChloride_IonicLinkAndCharges fails because the 2026-10-26 whole-molecule-labels correction hides
per-atom ion text (that correction re-ran only MoleculeFeedbackTests). Fixed the same day: the test now checks that charges
stay on the atoms with no per-atom text shown (EXPERIENCE "Change bond"); PlayMode 22/22
(`artifacts/tests/nacl-fix-playmode.xml`). Not run: Unity render capture of the panels, physical PICO/Quest poke/readability/reach and comfort checks.

2026-10-27 | F12 molecule names instead of “Building” (user request) |
Workspace labels use recognized compound names and formulae, with the requested display alias
“Dihydrogen Oxide · H2O” for water. Unrecognized structures show only their formula, without a
“Building” placeholder or guessing identity from formula alone. Changed `WorkspacePresenter.cs`,
the existing water-label assertion in `MoleculeFeedbackTests.cs`, and EXPERIENCE.
Passed: diff checks. Not run: `unity test . --mode PlayMode --filter DrMole.Tests.MoleculeFeedbackTests --output artifacts/tests/molecule-name-labels.xml --timeout 120 --json`
was blocked because the project is open in Unity (PID 33260). Headset builds/device checks not run
for this text-only change; the running Editor was left open.

2026-10-27 | Release build cleanup: Meta manifest leak in PICO APKs |
Release keystores created by the user outside the repo (`~/keys/`, aliases `drmole-pico`, `drmole-quest`; passwords
in an untracked env file, not yet filled in). An Editor session had added a Quest-only `Assets/Plugins/Android/AndroidManifest.xml`
and set custom manifest, GameActivity entry, a custom keystore path and OpenXR loader/Oculus Touch on Android and Standalone;
all reverted (kept `companyName`). Found that every PICO APK since at least 2026-10-25 carried Meta entries
(`com.oculus.intent.category.VR`, `com.oculus.*` metadata, `uses-horizonos-sdk`) because Meta's `OVRGradleGeneration`
(callbackOrder 99999) patches every Android build. New `MetaManifestStrip` in `BuildChecks.cs` (callbackOrder 100000,
PICO only) removes them. Both targets build with targetSdk 34 (committed `AndroidTargetSdkVersion: 34`), not Auto/36
as INTEGRATIONS said. PICO and Quest release builds: OK, `artifacts/{pico,quest}/release/dr-mole.apk`, still signed with
Unity's debug key (signing waits for passwords). PICO manifest has 0 oculus/horizonos entries, Quest keeps 13.
PlayMode 22/22 (`artifacts/tests/release-build-playmode.xml`), which also covers the molecule-name label change above.
Not run: device launch of the stripped PICO APK.
Signed (same day): passwords filled; PICO and Quest release APKs signed with the user keystores, `apksigner` Verifies (v2),
evidence in `artifacts/{pico,quest}/release-signed/verification.md`. `ProjectBuilder` now restores the keystore path, alias
and custom-keystore flag after each build (before, `ApplySigning` saved the path and alias into ProjectSettings.asset).

2026-10-28 | F11 Authored transformations: first slice | IMPLEMENTED, device-unverified (user request) |
Hydrogen (H2) added: CCCBDB re 0.741 Å (S91); bp -252.8 °C and mp -259.18 °C from the DOE PAC values on PubChem
(S92; that record's HSDB entries list the two transposed, not used). Four Verified reactions: 2 H2 + O2 -> 2 H2O
(S94), N2 + 3 H2 -> 2 NH3 and CH4 + 2 O2 -> CO2 + 2 H2O (S93), NaOH + HCl -> NaCl + H2O (S95). `reactions[]`
schema with loader-proven atom and charge balance; `GraphCommand.Replace` (one revision, one Undo);
`ReactionService`; objective kind React; lessons make-water and boil-or-react (10 lessons total); new Toolkit
tool `ReactionStation` (tray, equation picker, atom ledger, Load reactants, React, virtual-demonstration footer).
Station text uses only glyphs in the font's static atlas (`<sub>` for subscripts, "—›" for the arrow, • and □
markers): in a batch capture, dynamic-fallback glyphs (→, ◄, ►) dropped out after more text was rendered. The
existing ion-charge labels still use the dynamic U+2212 minus; unverified on device. Bond-length sanity test
floor lowered 0.9 -> 0.7 Å for H-H. Render check by batch-mode camera capture (station before/after methane
combustion): board above model height, buttons unobstructed, text legible; three products sit close but apart.
Passed: EditMode 172/172 (`artifacts/tests/f11-editmode.xml`), PlayMode 23/23 (`artifacts/tests/f11-playmode.xml`;
new ReactionStation_LoadReactAndUndo), signed PICO and Quest release builds (`artifacts/{pico,quest}/f11/verification.md`).
Not run: headset reach/readability of the station, poke accuracy of ‹ › buttons.

Test evidence belongs under target-separated `artifacts/` paths in BUILD_AND_TEST.
</updates>
