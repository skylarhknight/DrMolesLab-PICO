# Status and decisions

<summary>
Revised 2026-10-30. Confirmed: complete polished XR application due 2026-11-15, custom CLI,
PICO primary and Meta Quest delivery path. FEATURES F01-F19 define the product; there are no
partial-build checkpoints. The app centers on the molecule sandbox; F10 lessons are deferred to a
later version. ROADMAP lists the features being built; the water tour becomes optional help.
New direction: a shared chemistry model generates sandbox geometry/interaction assistance;
the catalog identifies, supplies verified facts and validates. CHEMISTRY G1 and G2 are
IN_PROGRESS (shared tests only); live settling now uses the catalog-independent solver. G3 is
IN_PROGRESS (double-bond planarity, small rings, ring editing on the cradle, specified stereo); G4 is NOT_STARTED. Interaction onboarding
replaces the required water tour in the target design. The 11-04 core deadline is at risk until
coverage and solver timing are measured. This documentation revision is not implementation evidence.
Existing Unity code implements the introductory loop, comparison, discoveries and guidance,
with 2026-10-24 UI changes and prior build/emulator evidence recorded below. No headset
verification is recorded. Expanded content, VR and release polish remain delivery work.
</summary>

<confirmed>
Dr. Mole's Miraculous Laboratory is a playful, educational XR chemistry sandbox emphasizing
intuitive hands, element inspection, and molecular construction/separation. Use the team's
custom CLI workflow. Deliver the full FEATURES scope on PICO first with a separately validated
Quest release path. Preserve scientific accuracy, accessibility, target isolation and honest evidence.
</confirmed>

<baseline>
Confirmed product direction (2026-10-24; interaction priority revised 2026-10-30): complete MR
and immersive VR molecule sandbox, optional guidance, expanded verified content, polished character/art/audio,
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
| R1 full journey and interaction | F01/F03/F08/F09/F12/F15/F16; home/resume/settings, collection paging, accessible hands/controllers | T2/T5/T6/T8/T11/T12 | IN_PROGRESS: F10 library first slice 2026-10-27 (EditMode/PlayMode/builds; device NOT_RUN); other new requirements NOT_STARTED |
| R2 chemistry and experiments | Complete FEATURES content families; F02-F07/F11; versioned rules, catalog, pressure, overlays, chirality, reactions | T1/T3/T4/T10/T12 | IN_PROGRESS: F11 authored reactions first slice 2026-10-28 (EditMode/PlayMode/signed builds; device NOT_RUN); F02 element panel with animated Bohr model 2026-10-28 (EditMode 186/186, PlayMode 24/24; builds and device NOT_RUN); pressure, overlays, chirality NOT_STARTED |
| G1-G4 generative chemistry | CHEM11 / CHEMISTRY: local-state analysis, general geometry, charge/ionic migration, stereo/overlays and interaction integration | T1/T2/T5/T7/T9/T10/T12/T14 | G1 IN_PROGRESS 2026-10-30: explicit charge/ionic identity, local-state table and analysis, validation, save/content migration implemented; EditMode 217/217, PlayMode 24/24; builds/device NOT_RUN. G2 IN_PROGRESS 2026-10-30: `Domain/Geometry.cs` solver replaces catalog-conformer settling; parameters load from content, edits re-solve only the changed model, joins land on a free local site; EditMode 238/238, PlayMode 26/26; headset timing NOT_RUN. G3 IN_PROGRESS 2026-10-31: double-bond planarity, small-ring angles, cradle ring closure/bond removal, stored and solver-held stereo, stereo-aware recognition, cis/trans-but-2-ene; EditMode 254/254, PlayMode 28/28; G4 NOT_STARTED. |
| R3 modes and spatial integration | MR/VR, scene transitions, supported occlusion/anchors and fallbacks; F01/F17 | T0/T2/T6/T9/T14 | NOT_STARTED for new VR/anchor/occlusion requirements; PICO placement already implemented, device-unverified |
| R4 presentation and polish | Finished lab/Dr. Mole assets, animation, lighting, audio, captions, accessibility; F09/F13-F15 | T6/T7/T8/T11/T14 | IN_PROGRESS in existing UI work; full polish acceptance NOT_RUN |
| R5 release qualification | Full catalog/journey, migration, performance, comfort, signed updates, distribution/support; F18 | All applicable T0-T14, separately by target/device | NOT_STARTED; signing, device validation and release-route blockers remain |

R1-R4 can advance together where dependencies permit. Run target regressions throughout;
reserve R5 for final qualification, not first device or accessibility testing.
</delivery_order>

<roadmap>
Target: complete, polished app (F01-F18 excluding deferred F10, CHEM11, every content family, T0-T14 per target) released
2026-11-15. Do not label any partial build as the product. [ROADMAP](ROADMAP.md) lists the
features being built and their due dates.

Current blockers and external steps:

- Chemistry critical path: G1 must inventory all shipped local environments and migration
  cases; G2 must prove catalog-independent geometry and bounded cost. Both are IN_PROGRESS:
  shared EditMode/PlayMode evidence only; headset solver timing NOT_RUN.
  The 11-04 core and 11-15 release remain targets, not feasibility claims; record any schedule
  change explicitly rather than adding per-compound geometry exceptions to meet a date.

- Quest hardware: team has a Quest for later testing (2026-10-20); confirm exact model/OS
  and arrange the first full-loop device run (ROADMAP 11-03).
- PICO: local iteration on emulator; device gates run by an external tester with hardware.
  Their results count as device evidence only with headset model/OS, build hash and logs recorded.
- Distribution routes for PICO and Quest (store, private channel or sideload) and the accounts
  they need; owner: user. Required by 2026-11-14.
- PICO SDK crash (emulator-observed, development builds only): `PXR_Loader` log-level-change
  handler calls `PLog.d` -> `Time.frameCount` off the Unity main thread -> SIGABRT. Triggered when
  the system raises the Unity log level (pre-display diagnostic, bug reports). Release builds skip
  Unity's thread check and survive (2026-10-20). Upstream report draft:
  `artifacts/pico/upstream-plog-crash.md` (one-line fix: `showFrameCount: false`). Package tracks
  `#main`; report upstream or pin a fixed revision. External tester should run release builds.
- PICO emulator: app's VST state never reaches active, so passthrough runs cannot be inspected
  there. Interaction (T2) on the emulator is untested.
- Release keystores for the 2026-11-15 release (dev builds use debug signing). Owner: user; created outside the repo
  (BUILD_AND_TEST Package/release row). Quest uploads must keep the same key for every version.
</roadmap>

<open_decisions>

| ID | Decision | Resolution needed |
| --- | --- | --- |
| D06 | Distribution route per target | OPEN: choose PICO and Quest release routes and accounts by 2026-11-14. |
| D08 | Visibility of the retained F10 library in the release | OPEN: keep the palm-menu Experiments entry, or hide it until lessons return in a later version. |
| D07 | Dr. Mole character art and voice source | OPEN: commissioned, licensed or generated; needed by 2026-11-02 (ROADMAP `<needs_from_user>`). |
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
earlier scope restrictions and milestone ceilings; the 2026-10-30 ROADMAP decision sets the
2026-11-15 release date. Earlier test results remain historical evidence.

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

2026-10-20 | D05 | Quest available to team for later testing; PICO device testing delegated to an external tester with hardware; local PICO work on emulator |
User answer. Exact Quest model and PICO tester's headset/OS still to record.

2026-10-20 | D03 | Human chemistry review replaced by verification against reliable sources; Draft content allowed in dev builds, release builds require Verified |
User direction. Procedure in CONTRACTS `<content_verification>`; release check to be added to `ProjectBuilder` with the content loader.

2026-10-20 | WATER LOOP | IMPLEMENTED, device-unverified: domain/application/interaction/content + Unity presentation for the water loop |
`Assets/DrMole/` (Domain, Application, Interaction, Content, Presentation, Platform/{Common,Pico,Quest}, App, Editor, Tests). EditMode 47/47 passed via `unity test`. Water content Verified against S14/S15/S16/S17/S18; release builds fail on Draft content (`ContentReleaseCheck`).

2026-10-20 | T9 | Both dev APKs build; per-target isolation enforced |
`VendorLibraryStrip` removes the other vendor's native plugins from each Gradle project (PICO build had duplicate `libopenxr_loader.so` from OVRPlugin). Removed Meta-generated `Assets/Plugins/Android/AndroidManifest.xml` (Quest-only entries leaked into PICO; broke build). Meta's manifest patcher runs on every Android build, so `QuestXRSetup` sets hand-tracking/passthrough config only for Quest and `ProjectBuilder` restores it. Evidence: `artifacts/{pico,quest}/verification.md`.

2026-10-20 | S0 | PICO blocks Spatial Mesh, Plane Detection and Locomotion disabled via `pico_xr_*` |
Unused in this slice; spatial blocks forced a SPATIAL_DATA prompt and drew broken magenta meshes; locomotion (move/teleport/gravity) conflicts with a tabletop MR lab (EXPERIENCE). Re-enable through the MCP tools if surface detection is promoted.

2026-10-20 | PICO emulator | Installs and launches; lab builds; opaque diagnostic build renders the lab; passthrough runs abort after ~8 s (PICO SDK bug above). T0 NOT_RUN |
Emulator PICO Swan image, Android 36. Not device verification.

2026-10-20 | HARDENING | Local hardening done; device and signing steps remain with the user |
Quest target SDK pinned to 34 (Meta rule: immersive 32-34, Android 14 since 2026-03-01). `ManifestPermissionStrip` removes Unity-added RECORD_AUDIO/MODIFY_AUDIO_SETTINGS/BLUETOOTH (both targets) and INTERNET (release). Perf: no boxed enumerator in `MolecularGraph.Degree` hot path; molecule visibility toggled on change only. Handedness: "Swap sides" mirrors stations; docked Why Lens now follows the bench. Release-config APKs build for both targets (debug keystore); EditMode 47/47. Evidence: `artifacts/{pico,quest}/verification.md`.

2026-10-20 | PICO emulator | Release build survives the log-level event that aborts dev builds; alive at 35 s |
Same pre_display trigger; `PLog.d` ran on the Android UI thread without Unity's dev-only thread check. Not device verification.

2026-10-21 | F01 | IMPLEMENTED, device-unverified: table placement on PICO + digital bench override |
`SurfacePicker`/`ISurfaceSource` (Application), `PicoSurfaceSource` (PXR plane detection, `QuestSurfaceSource` reports Unavailable), `BenchPlacement` chooser, bench modes Scanning/OnTable/Digital (digital bench gets legs). Plane detection re-enabled through `PXR_ProjectSetting.planeDetection`, not the MCP plane block (no visualizer); PICO builds now request SPATIAL_DATA once; denial falls back to the digital bench without re-prompting. EditMode 56/56 in Editor. Hardening: stop during the permission prompt stops the provider once started; passthrough loss pauses the search and hides "Use this table", resuming when it returns; PICO `RecenterSuccess` (raised off the main thread, only counted) bumps `SpaceRevision`, which cancels spatial previews, clears the SDK's cached plane poses and rescans (table) or re-places (digital). Plane poses are tracking-space (SDK queries with base space 0) and mapped through the camera parent; restarting detection does not re-prompt (SDK checks the grant first). Editor menu `DrMole > Simulate Surface` (Off/Table/No Table/Permission Denied, plus table removal and recenter in play mode) exercised every path in play mode. Device run (T6) and T9 manifest check pending.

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
architecture, contracts, integrations and build gates are aligned. This change edits documentation only;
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

2026-10-28 | Static-atlas glyph fixes | IMPLEMENTED (user request "fix all issues") |
Ion-charge labels now use an ASCII minus (Cl<sup>-</sup>), matching content text; the bond-order-gases explanation
no longer uses ≡. New EditMode `GlyphCoverageTests` fails when content (excluding verifiedBy notes) or
Application/Presentation/App source uses a glyph missing from the LiberationSans SDF static atlas. Experiment
library at 10 lessons is 5 rows, 0.47 m tall at 0.42 m: about +18° to -39° from eye level, inside the Quest 3
field of view by calculation; not checked on device. Crash dumps `mono_crash.*.json` untracked and gitignored.
Passed: EditMode 173/173 (`artifacts/tests/glyph-editmode.xml`), PlayMode 23/23 (`artifacts/tests/glyph-playmode.xml`).
Not run: device check of the labels; no rebuild of the signed APKs.

2026-10-30 | ROADMAP | Complete polished app due 2026-11-15 (user) |
User: "we need the FULL COMPLETE APP by 11-15." Earlier milestone plan replaced by docs/ROADMAP.md.
Documentation only; no runtime, build or device changes.

2026-10-30 | SCOPE | Sandbox-first; F10 lessons deferred to a later version (user) |
User: "focused around the actual molecule sandbox and interaction and not on the lessons. The lessons
are maybe something for later versions." FEATURES content families now require sandbox explorability,
not investigations; F12 drops lesson progress; T8/T10/T12 revised. Implemented F10 code is retained
untouched (visibility is D08). ROADMAP rewritten around the features being built. Documentation only.

2026-10-30 | CHEM11 / INTERACTION SANDBOX | APPROVED DIRECTION; implementation NOT_STARTED |
User requested chemistry-generated behavior, with the catalog for identification, verified facts
and validation, plus an interaction-first sandbox and senior engineering review. New CHEMISTRY.md
specifies local states/electron bookkeeping, approximate geometry, torsion/rings/stereo, ionic
charge migration, bounded C# relaxation, coverage/failure policy and G1-G4. Source C01-C08 checked.
FEATURES, EXPERIENCE, ARCHITECTURE, CONTRACTS, ROADMAP and BUILD_AND_TEST aligned; README/AGENTS
route future work to this design. Required onboarding is now skippable interaction help inside
the sandbox; sample/conditions/reaction tools remain supporting release features. F10 stays deferred.
Review outcome: proceed with one shared qualitative model, explicit fidelity and measured budgets;
do not add a general rule engine, molecule-specific solver branches or reactive-MD dependency.
G1/G2 put the 11-04 core target at risk until coverage and timing are measured; 11-15 remains the
release target. Existing code still uses fixed connection ceilings and catalog-conformer settling.
Documentation only: runtime tests, builds and PICO/Quest device checks NOT_RUN (no runtime change).
CLI inspection: `unity --help`. Passed: `git diff --check`; Python checks across 11 Markdown
files for local links, section tags, code fences and table columns; XML parsing with 105 unique
source IDs and resolved C01-C08 references. No runtime implementation or device result claimed.

2026-10-30 | CHEM11 G1 | IMPLEMENTED (shared tests only): identity, local-state analysis, validation, migration |
Inventory: 21 elements; neutral covalent states keep the CHEM01/06 budgets; pre-G1 ionic links were
metal-nonmetal bonds whose order was the charge transferred, with charge derived from links (lost on
separation). New `Domain/Chemistry.cs`: `LocalStates` (38 rows, rule version 1: neutral states, CHEM08 ions,
N+ ammonium-type, O- hydroxide-type; nonbonding electrons = valence - charge - bond-order sum, C02),
`ChemistryRules` (join kind, charge edits; shared by `GraphEditor` and the join preview) and
`ChemistryAnalysis` (completeness, VSEPR class, lone pairs only for complete states, Supported/Approximate/
Unsupported with reasons; heavier centers, provisional partial sites and ionic layouts are Approximate).
`Atom.Charge`, `BondKind`, `GraphCommand.SetCharge` (undoable), `AddAtom(element, charge)`. Joins never
transfer electrons: Na + Cl now needs Na+ and Cl- (metal tiles dispense cations; the element panel's
"Take as" buttons choose other states). Recognition compares charge and bond kind. Saves: discovery v4,
session v3, content schema 2; older files migrate once (`LegacyIonic`). No catalog lookup in analysis.
Passed (CLI, project closed): `unity test . --mode EditMode --filter DrMole --output artifacts/tests/g1-editmode.xml --timeout 400 --json`
217/217 (39 G1/ionic cases); same with `--mode PlayMode --output artifacts/tests/g1-playmode.xml --timeout 600`
24/24 (includes the panel state selection and NaCl). First EditMode run 216/217: an F10 test hard-coded
schema 3; fixed to the constant. Not run: PICO/Quest builds, emulator, device. Not done: no UI to change an
existing atom's charge (G4 inspector), no stereo storage (G3), no geometry from analysis (G2), no render
check of the panel buttons. Behavior change: legacy partial assemblies (e.g. Mg+ with one Cl-) keep their
old charge and show as Unsupported until edited; MgO's Mg2+ can now take a second anion (net charge shown).

2026-10-30 | CHEM11 G2 | IMPLEMENTED (shared tests only): catalog-independent geometry and settling |
New `Domain/Geometry.cs`: `GeometryParameters` v1 (bond length = sum of Pyykko covalent radii by bond order,
C09; ideal VSEPR domain angles 180/120/109.47, C01; steric domains = neighbors + open units + lone pairs of the
completed state, so partial sites get a provisional shape without assigned lone pairs; ionic associations use
the CHEM08 illustration spacing 1.6 and no covalent terms) and `GeometrySolver`: normalized bond, angle
(squared cosine; 1+cos for linear centers), and overlap terms (1-4 and beyond repel inside 1.5x radius sum),
L-BFGS with Armijo backtracking, 0.1 A step clamp, deterministic seeding for coincident/collinear/planar
saddles, resumable Start/Step/Read, anchor or centroid preserved. Weights and spacing are tuning, not
measured constants. `WorkspacePresenter.Settle` (catalog conformer) is removed: every multi-atom model starts
a solver on sync (docked models keep the cradle anchor) and `RelaxModels` spends 40,000 term evaluations
per frame across models, publishing coherent iterates to `AtomView.SettleTarget`. Recognition now only names.
Passed (CLI, project closed): `unity test . --mode EditMode --filter DrMole --output artifacts/tests/g2-editmode.xml --timeout 400 --json`
230/230 (13 new `GeometrySolverTests`: water/NH3/CH4/CO2/HCN/ethene/BF3 classes from degenerate starts, partial
CH2, unnamed CH3-NH-O-CH2-CN with no catalog, ionic layouts, unsupported Mg+ stays finite, determinism,
sliced = one-shot, anchor/centroid, finite-difference gradient, budget); same with `--mode PlayMode
--output artifacts/tests/g2-playmode.xml --timeout 600` 25/25 (new: live water bends to 109.5 +/- 1 degrees with
O-H 0.95 A, not the catalog's measured 104.5). Editor timings (Apple silicon, from test log): 62-atom alkane from
random start 277 iterations, 11.0 ms; 128 atoms in four models 13.1 ms total; warm re-solve under 5 iterations.
Not run: PICO/Quest builds, emulator, device timing (p95 per frame unmeasured). Not done: parameters are a
code table, not yet loaded via `ContentLoader`; no torsion/planarity terms, so double-bond ends can twist and
rings have no special handling (G3); every component is re-solved (warm) after any sync rather than only the
edited one; join placement still uses the hand direction, not a free local site; no in-component ring closure
or docked bond removal; environment refinements (e.g. water's 104.5) are G3, so shapes are ideal classes.
2026-10-30 | CHEM11 G2 follow-up / G3 start | IMPLEMENTED (shared tests only): dirty-only solving, content parameters, free-site joins, planarity, small rings |
Parameters: new `Content/Resources/DrMoleContent/geometry-parameters.json` (geometry schema 1, parameter version 1:
radii in pm with `radiusSourceRef` C09, `associationLength` 1.6 illustration units and `overlapFactor` 1.5 marked as
tuning). `ContentLoader.ParseGeometry` rejects other units/schemas, a missing source, duplicate or unknown elements,
missing coverage and non-positive single radii; `LabContent.Geometry` carries it and `GeometrySolver` now takes it.
Values are unchanged from the former code table. Scheduling: `WorkspacePresenter.Sync` keys each component by atom
ids/elements/charges and bond endpoints/kind/order; a key that converged before the sync is not solved again (its
easing target survives the rebuild). A pull that interrupts a solve resumes it when cancelled. Joins: release places
the incoming atom on `GeometryParameters.FreeSite` of its partner (ideal-angle site from existing covalent neighbors
and domains, the equivalent site nearest the hand; ionic links keep the hand direction) at the parameter bond length
instead of the fixed 0.125 m along the hand (`LabMetrics.DefaultBondLength` removed). G3: a covalent double bond
between two trigonal centers adds, per substituent pair, a normalized triple-product planarity term (no division by
a vanishing cross product); cis and trans are both minima so E/Z starts stay distinct. Angle pairs closing a 3- or
4-membered ring target 60/90 degrees and mark the result Approximate with a reason.
Passed (CLI, project closed): `unity test . --mode EditMode --filter DrMole --output artifacts/tests/g2b-editmode.xml --timeout 600 --json`
238/238 (new: ethene untwists from 70 degrees, cis/trans 2-butene stay distinct and planar, cyclohexane ring angles
109.5 +/- 3, Kekule six-ring planar at 120 +/- 2, P4/cyclopropane Approximate with 60 +/- 2 ring angles and P-P 2.22 +/- 0.05 A,
free-site directions, bundled parameter values and six malformed-file rejections; gradient test extended to
planarity and ring terms). Same with `--mode PlayMode --output artifacts/tests/g2b-playmode.xml --timeout 600`
26/26 (new: adding H to a CH model starts exactly one solve and a settled water model elsewhere does not move).
Editor timings: 62-atom alkane 277 iterations, 8.8 ms; 128 atoms in four models 10.3 ms. Not run: PICO/Quest builds,
emulator, device timing. Not done: local states remain a code table; no ring-closure gesture or docked ring-bond
remove action (ambiguous pulls can still cut a ring bond); no stereo storage or chirality constraint; no
environment angle refinement; conjugation beyond a single C=C/C=X (e.g. amide planarity) is not modeled.
2026-10-31 | CHEM11 G3 | IMPLEMENTED (shared tests only): cradle ring closure and bond removal, specified stereo |
Ring editing (`WorkspacePresenter`): a docked pinch released within 0.4 s and 1.5 cm of travel is a tap (`TapAtom`).
Tapping a free-site atom selects it (held ring marker); tapping a second free-site atom of the same docked model
proposes and commits the join through `PreviewGate`/`GraphEditor` (no pull-distance limit). A docked bond pinch now
acts on release: under 0.4 s cycles the order as before; held 0.6 s it proposes `RemoveBond` (that bond pulses red)
and release commits; anything else cancels (`BeginBondPress`/`EndBondPress`). One-hand docked pulls skip ring bonds.
Stereo: new `Domain/Stereo.cs` (`StereoSpec`, `StereoRules` with Morgan-style symmetry classes, unit lookup,
pose measurement), `MolecularGraph.Stereo` (retained only while the unit is still stereogenic), `GraphCommand.SetStereo`,
remapping on AddModel/Replace/Restore, Undo. `GeometrySolver` adds one-sided chirality (normalized triple product,
margin 0.35) and cis/trans (normalized substituent dot product, margin 0.25) terms; a start in the wrong configuration is
inverted once in the seed (center plus fourth branch reflected through the reference plane; alkene branches turned
half a turn about C=C). Cradle tap on a stereo unit: fix as shown (only when settled) -> mirror -> unspecified;
specified atoms show a band. Saves: discovery v5 / session v4 carry `stereo`.
Passed (CLI, project closed): `unity test . --mode EditMode --filter DrMole --output artifacts/tests/g3-editmode.xml --timeout 600 --json`
244/244 (new `StereoTests`: stereogenic detection incl. pentan-3-ol/propene/cyclohexene negatives, SetStereo
validation/drop/Undo/clear, AddModel remap and file round trip at schema 5, inversion to either sign incl. flat start
with tetrahedral angles +/- 2, cis start to specified trans, stereo-term finite-difference gradient; two newer-schema
tests moved to v6/v5). Same with `--mode PlayMode --output artifacts/tests/g3-playmode.xml --timeout 600` 28/28 (new:
tap-tap closes a C3 ring on the cradle, short pinch keeps it, 0.8 s hold previews and removes exactly the ring bond
with atoms kept; tap cycle on CHFClBr fixes, mirrors (model follows) and clears). Not run: PICO/Quest builds,
emulator, device timing, real-hand tap/hold thresholds (tests call `TapAtom`/`BeginBondPress` directly; XR select
events are not simulated). Not done: recognition/catalog ignore stereo; the "mirrored" step of the tap cycle is
presenter state, so after reload the next tap mirrors instead of clearing; symmetry classes approximate CIP ranking
(pseudo-asymmetric and some ring cases); no R/S or E/Z labels; ring removal of a bridge bond leaves fragments adjacent.

2026-11-01 | CHEM11 G3 | IMPLEMENTED (shared tests only): stereo-aware recognition |
`CompoundCatalog.Recognize` tries entries with more specified stereo units first. An entry's stereo must be specified
identically in the model under some isomorphism (`GraphMatcher.FindStereoMatch` enumerates isomorphisms, so
symmetric/meso placements are found; `StereoRules.Compare` restates each configuration in the entry's reference atoms:
tetrahedral by permutation parity of the four neighbors, alkene by one flip per end). An entry without stereo names the
constitution whatever the model's configuration. A model that fits only stereo-specific entries and leaves those units
unspecified gets new `RecognitionStatus.StereoUnspecified` (name tag "formula · which isomer?"; `SampleService` asks for
the stereocentre). Content compounds may carry optional `stereo[{kind, atoms[4], sign}]`; the loader rejects malformed
entries, non-units/duplicates and a conformer that shows the other configuration. Samples now keep the model's stereo.
Passed (CLI, project closed): EditMode `artifacts/tests/g3r-editmode.xml` 249/249 (new: cis/trans with any reference
atoms and either end; enantiomers for all 24 reference orderings agree with the measured pose; meso found under the
swapped mapping, one open center -> StereoUnspecified; content stereo parsed/rejected; bundled catalog still recognized;
sample refusal text). PlayMode `artifacts/tests/g3r-playmode.xml` 28/28. Not run: PICO/Quest builds, device.
Not done: no bundled catalog entry specifies stereo yet (needs sourced stereoisomer facts and conformers), so the app
shows no stereo-specific names today; isomorphism enumeration is exponential in symmetric hydrogens when an entry fails
(fine for current catalog sizes, unmeasured on device).

2026-11-03 | CHEM11 G3 | IMPLEMENTED (shared tests only): cis- and trans-but-2-ene catalog entries |
First stereo-specific catalog pair (`cis-but-2-ene`, `trans-but-2-ene`, each with `stereo` Alkene C3-C1=C2-C4, sign +1/-1)
and reference profiles (gas at 25 °C). Sources S96-S100: PubChem HSDB phase data (cis bp 3.72 °C, mp -138.89 °C;
trans bp 0.88 °C, mp -105.52 °C; ICSC and DOE PAC agree; an HSDB row on the trans record labeled cis is excluded);
NIST CCCBDB carbon frames (cis r(C=C) 1.346, r(C-C) 1.506 Å, C=C-C 125.4°; trans 1.347, 1.508 Å, 123.8°; Hellwege 1976).
CCCBDB lists no hydrogen positions, so they are derived and stated as assumptions: =C-H 1.086 Å (ethene, S73) on the
exterior bisector, methyl C-H 1.091 Å and H-C-C 110.91° (ethane, S100), local C3v, one methyl C-H eclipsing C=C.
A built but-2-ene is "C4H8 · which isomer?" until its double bond is tapped. Passed (CLI, project closed): EditMode
`artifacts/tests/butene-editmode.xml` 254/254 (new: sourced C=C/C-C lengths and C=C-C angles, conformer shows each
entry's configuration, user-built model unspecified/cis/trans by any reference atoms, distinct boiling points; own-graph
recognition test now carries stereo). PlayMode `artifacts/tests/butene-playmode.xml` 28/28. Not run: PICO/Quest
builds, device. Hydrogen positions are modeled, not measured; no generic (configuration-free) but-2-ene entry.

2026-11-03 | F06 | IMPLEMENTED (shared tests only): Why Lens inspects live workspace models |
New `Domain/Inspection.cs` (`ModelInspection.Inspect`): per-center shape/lone pairs from `ChemistryAnalysis`, lone-pair
directions by repeated `GeometryParameters.FreeSite`, bond polarity from periodic-table electronegativity (S18) with
`polarBondDifference` 0.4 (geometry parameters v2, C10 OpenStax 7.2: a general guide), qualitative molecular polarity
(polar-bond and lone-pair unit vectors grouped by type must all cancel to be nonpolar; no numeric dipole), attractions
(dispersion; dipole-dipole if polar; hydrogen bonding from typed donor H on N/O/F and N/O/F acceptors with lone pairs).
Unknown, with a reason, while settling, with open sites, unsupported shapes, missing values or ionic units.
`LensInspector`: a held, undocked lens near a model draws reveal-material lone-pair lobes, polar-bond bars and dotted
hydrogen-bond hints to separate nearby models (no colliders, no edits) and a card with est. angles, ref. angles via the
recognition mapping, polarity qualifier and attractions; inspection copies use the same card (water-only text removed).
Passed (CLI, project closed): EditMode `artifacts/tests/f06-editmode.xml` 284/284 (new `InspectionTests`: shapes and
lone pairs for 5 centers, lone pairs point away from bonds, polarity agrees with C11 measured dipoles for 18 catalog
molecules, cis-but-2-ene 0.257 D recorded as the known weak-polarity miss, Unknown cases, unnamed CH2Cl2 from a solved
pose is polar, H-bond typing, est. vs ref. water angle, polarity parameter required and sourced). PlayMode
`artifacts/tests/f06-playmode.xml` 29/29 (new: two methanols give 2 lone-pair lobes, polar bars, >=1 hydrogen-bond hint,
card with est./ref./polar; no colliders added; unnamed O-H says polarity not estimated). The lens hand path itself is
not simulated (test drives `LensInspector.Show`). Not run: PICO/Quest builds, stencil overlays in both eyes, card
readability at headset resolution. Not done: chamber field stays water-only; hints use display distance, not a modeled
hydrogen-bond geometry.

2026-11-03 | F05/F06 | IMPLEMENTED (shared tests only): heatable liquids in the chamber, geometric hydrogen-bond hints |
Chamber: methanol, acetone, chloroform, bromine, carbon tetrachloride, formic acid, hydrogen fluoride and hydrogen
cyanide profiles become `liquid-vapor` (version 2; 283.15-383.15 K dial, 0.5 K band; existing HSDB boiling/melting
points; evaporation S16 and intact-molecule S17 claims as for water). Ethanol and dimethyl ether stay fixed references
for the comparison stand. Discoveries saved with these profiles at version 1 now report a profile-version mismatch.
`MoleculeField.SetCompound` redraws the pooled molecules from the sample's conformer (scaled to fit), keeping the
representative's grab handle; the readout names the compound's vapor; plucked copies use the sample compound.
Hints: `ModelInspection.HydrogenBond` needs H...acceptor below the Bondi van der Waals sum (C12) and donor-H...acceptor
>= 110 degrees (C13, IUPAC 2011 criterion via an open-access application; primary text not retrievable); geometry
parameters v3; positions in angstroms in the shared workspace frame; the card shows the best hint's est. distance/angle.
Passed (CLI, project closed): EditMode `artifacts/tests/chamber-hbond-editmode.xml` 287/287 (new: 8 liquids heatable,
liquid below / vapor above their sourced boiling point, comparison references unchanged; hydrogen-bond distance, angle and
missing-radius cases; v3 parameters required and sourced). PlayMode `artifacts/tests/chamber-hbond-playmode.xml` 30/30
(new: acetone sample draws 10-atom field molecules, readout Liquid then Acetone vapor at 340 K; methanol pair at
1.9 Å/180 degrees gives a hint and card text, pulled apart gives none). Not run: PICO/Quest builds, device.

2026-11-03 | BUILD | Signed release APKs for PICO and Quest from main 901d4f6 |
PICO `artifacts/pico/release-1103/dr-mole.apk` and Quest `artifacts/quest/release-1103/dr-mole.apk`: release, targetSdk 34,
`apksigner` Verifies (v2) with the same user keys as 2026-10-27, no passwords in build output or ProjectSettings, PICO
manifest has 0 Meta entries (`verification.md` beside each APK). PICO Emulator 6.1 (not device evidence): installs, launches
and stays alive with no app exceptions; the lab is not visible in the emulator view. Not run: no headset connected (adb
listed none), so solver timing, tap/hold thresholds and lens rendering remain NOT_RUN on both targets. versionCode is
still 1; bump before any store upload.

2026-11-03 | F03 | IMPLEMENTED (shared tests only): redo, chemistry-specific join rejection |
`GraphCommand.Redo` (`GraphEditor` keeps undone snapshots; any other edit clears them; `ForgetHistory` clears both;
revision always moves forward) and a palm-menu Redo shown only when something can be redone. A held atom brought within
0.08 m of another model's atom where no join is valid flashes the reason once per pair on the held model
(`ChemistryRules.JoinKind` now names the full atom, e.g. "H has no free connection site: its bonds are all used.").
Passed (CLI, project closed): EditMode `artifacts/tests/f03-editmode.xml` 289/289 (new `EditHistoryTests`), PlayMode
`artifacts/tests/f03-playmode.xml` 30/30. The rejection flash itself needs a held interactor and is not simulated.
Not done in F03/F15: whole-model rotation/inspection scale, one-handed alternatives beyond the cradle, a controller path
audit, device tuning.

2026-11-03 | F08/F09/F15 | IMPLEMENTED (shared tests only): sandbox hints, cabinet collection tools, access settings |
F09: New Lab opens the sandbox (the water tour is optional: setting "Water tour", palm menu Water tour / Skip tour). New
`Application/SandboxHints` teaches take, join, move, detach and undo in order, each finished by a committed edit
(`GraphEditor.LastCommand`: AddAtom, AddBond, RemoveBond, Undo) or Move by a deliberate release of a grabbed model moved
more than 5 cm; progress is remembered (PlayerPrefs) and hints can be hidden or shown again (palm menu, Access setting).
The guide panel shows contextual help for the model in hand (open sites, complete, choose stereo) or the next hint;
GuideCue points at the periodic table (with the take demonstration), the cradle for detach, the palm for undo, and New Lab
takes out the periodic table while Take is pending. F08: `DiscoveryService.Capacity` 60 (six is the shelf),
`Rename` (trimmed, 1-40 characters), `Delete`, `Search` (title, observation, compound id; newest first) and
`EntriesChanged`; the cabinet pages six cards, Find and Edit mode (pull a card: Rename via the new `PokeKeyboard`, or
Delete with a second confirmation). F15: Access settings page with large text (`Shapes.TextScale` 1.3 rescales every
label, existing ones included), reduced motion (`LabMotion`: faster settle easing, no cue bobbing, slower chamber
particles, immediate phase level), seated posture and short reach (`Toolkit` spawn height and distance), hints.
Passed (CLI, project closed): EditMode `artifacts/tests/f09-editmode.xml` 292/292 (new `SandboxHintsTests`, collection
rename/delete/search beyond six); PlayMode `artifacts/tests/f09-playmode.xml` 33/33 (new: New Lab sandbox with hint
captions and remembered progress; cabinet with 8 discoveries pages, finds, renames via the keyboard and deletes only after
confirming; Access settings rescale text, reduce motion, move tools closer and persist). Existing tests updated for the
"Water tour" row and hint captions after an experiment. Not run: device. Known limits: keys share the 0.35 s button
cooldown, so a repeated letter needs a short pause; voiced lines (D07), separate volume channels (F14), a full
controller-path audit and progressive help levels are not done.

2026-11-04 | F02 | IMPLEMENTED (shared tests only): whole periodic table buildable; table numbers, colors, hover delay |
`Element` now lists all 118 elements (the CHEM01-08 21 keep their values and hand-written rows; the other 97 appended in
atomic-number order). New `Domain/ElementData` (generated from periodic-table.json, S18) supplies period, group, family
and cation charges: noble gases form no bonds; metals are isolated atoms or join only as cations of their listed positive
oxidation states from +1 to +6 (p-block capped at group valence with an even electron count, so no Fl+; Nh has none);
Sb, Po, At and Ts follow the octet rule by group, and At/Ts also take a halide. Pyykko covalent radii (C09) for the 97
(GeometryParameters v4; the 21 existing values matched the fetched table exactly); element cards from S18; Jmol CPK atom
colors (jmol_constants.js) up to Mt, gray beyond. Join rejection says when an atom is a noble gas; the element panel
holds up to eight states in two rows. Periodic table: atomic numbers on every tile, category colors, no heading, cards
only after a 3 s hover on the same tile (`Tooltip.Dwell`). Passed (CLI, project closed): EditMode
`artifacts/tests/elements-editmode.xml` 295/295 (new whole-table rules, noble-gas rejection, FeCl3 ionic limit); PlayMode
`artifacts/tests/elements-playmode.xml` 34/34 (numbers, colors, no title, 118 takeable tiles, Lu states). Not run: device;
118 grab tiles' frame cost on PICO. Limits: no catalog compounds use the new elements yet, so they never get a name;
multiple oxidation states are offered as choices, not predicted; transition-metal covalent bonding is outside the model.

2026-11-04 | CHEM12 | IMPLEMENTED (shared tests only): whole-table bonding model, coordination, rule-based names |
Local states may now have several rows per element and charge; `LocalStates.Resolve` picks the smallest valence that
holds an atom's bonds with its current partners. Expanded octets for period 3+ centers only with electronegative
partners (P/As/Sb 5; S/Se/Te/Po 4 and 6; Cl/Br/I/At 3, 5, 7; F, Cl, O, with F and O for the highest) [C06, C17];
noble-gas compounds as sourced: KrF2, RnF2, Xe 2/4/6 with F or O and 8 with O; He, Ne, Ar none [C16]; Be, Al, Ga,
In covalent and Lewis acids, Sn/Pb 2 and 4; CO and CN- formal-charge states [C02]. New `BondKind.Coordinate`
(donor first): a finished nonmetal with a lone pair gives it to B/Al (BF3-NH3) or to a transition-metal ion, which now
takes up to six ligands instead of ionic links; neutral d-block atoms take carbonyls only (Ni(CO)4) [C14]. Shapes for
5-7 domains and coordination (TBP, seesaw, T, octahedral, square pyramidal, square planar for d8, pentagonal
bipyramid) with per-pair solver targets matched to the starting pose. `Nomenclature` names unknown finished models
by rule (calcium chloride, iron(III) chloride, sulfur hexafluoride, dichlorine monoxide, hexaaquairon(III) ion,
diamminedichloroplatinum(II), tetracarbonylnickel(0)) and suggests the cation charge or anion count that balances
an assembly. Periodic table: group and period numbers, a family color key that dims the other families, ray-only
tile cards (fewer per-frame checks); `[DrMole] Frames:` logs fps and worst frame every 30 s. Rule version 2.
Passed (CLI, project closed): EditMode `artifacts/tests/bonding-editmode.xml` 315/315 (new `BondingModelTests`:
expanded octets and shapes, ligand gating, SO3, noble gases, BF3-NH3, Cu/Fe/Pt/Ni complexes, names, octahedral
relaxation); PlayMode `artifacts/tests/bonding-playmode.xml` 34/34 (axes, key filter). Not modeled: oxidation states
above +6 (MnO4-, OsO4), metal-metal bonds, bridging and chelating ligands, radicals (NO, O2 triplet), resonance,
crystal structures; d-block CN4 other than d8 is drawn tetrahedral; names cover binary, AXn and simple-ligand complexes
only. Not run: device.

2026-11-04 | F19 | IN_PROGRESS: electron view (Domain/Electrons.cs ledger + diff, Presentation/ElectronView.cs overlay, Settings/palm toggle) | Editor CLI: EditMode 333/333 (artifacts/tests/electrons-editmode.xml, 18 ElectronLedgerTests), PlayMode 35/35 (artifacts/tests/electrons-playmode.xml, ElectronView_TogglesAndAnimatesBondFormation). 2026-11-05: Why Lens card gains an electron line (`ElectronLedger.Summary`: valence, shared/pi pairs, lone pairs, available-for-bonding, unpaired, d/f group, core; "not counted" for an inconsistent atom) on live and read-only cards; EditMode 334/334 (artifacts/tests/electron-line-editmode.xml); PlayMode 64/65 (artifacts/tests/electron-line-playmode.xml): the one failure is `BubbleVisualTests.SoapShader_ChangesTheRenderedSilhouette_AndReducedMotionFreezesIt` (silhouette change 0, expected >6), also failing alone, unrelated to this change. Not done: visual review, instanced rendering, 128-atom profiling, headset evidence. |

2026-11-05 | F13/F15 BUBBLE ART | IMPLEMENTED (shared Editor evidence): requested model/animation stage for the palm menu and contextual trash |
Twenty original faceted Blender sources, FBX models and Unity prefabs cover the 22 existing conditional
palm actions plus trash (toggle pairs share geometry); 63 imported clips, a stereo-aware URP bubble-film
shader, cosmetic hover/ready/cancel/intake/pop presentation, two original audio cues and an isolated
circle/catalog/trash review scene. Current exported art: 6,266 icon triangles total, maximum 640 per icon.
Blender export and Unity asset-reference/clip checks PASSED; focused CLI PlayMode tests PASSED 26/26
(`artifacts/tests/bubble-visual-playmode.xml`). Unity camera renders and a six-second motion reel are in
`artifacts/bubble-menu/`. This is shared Editor evidence only. Both target APK builds and all headset
stereo/interaction/performance gates NOT_RUN. Live HandMenu replacement and real trash commit/cancel
remain integration work; the preview only moves a dummy object and never changes application data.
Final visual-review fixes (animated-bounds fit for the opened lid, glyph winding, water ripple,
preview camera pitch) were re-exported after explicit user approval. `BubbleAssetBuilder.BuildAndRender`
PASSED; final PlayMode rerun PASSED 26/26. Blender samples every authored animation frame and bounds
all icon geometry within radius 0.43 inside the 0.5-radius shell. Final Unity renders reviewed: the Home
door opens, arrows face correctly, decorative surfaces are visible, and the trash cavity and open lid
fit inside the bubble. Approval-review timeouts are resolved. This completes the requested art stage,
not F13/F15 product integration or device acceptance. Source, clip map and commands:
`ArtSource/BubbleMenu/README.md`.

2026-11-05 soap-film follow-up to the supplied image references: clear centers, pastel
cyan/pink/yellow reflection ribbons and white glints replace the plain glass appearance.
All 20 prefabs use one shared smooth 3,968-triangle shell; slow shader deformation is bounded
at 1.2% of radius. Its clock stays continuous through state transitions, freezes at the
current shape under either reduced-motion setting, and resets on reuse. Renderer bounds
cover the deformation. Final `BubbleAssetBuilder.BuildAndRender` PASSED; focused CLI
PlayMode tests PASSED 30/30 (`artifacts/tests/bubble-visual-playmode.xml`), including actual
rendered-contour deformation and reduced-motion freezing. This supersedes the earlier
soap-silhouette failure observed while the shader change was still in progress. Final
catalog/circle/trash PNGs and the 1280x720 motion reel regenerated and visually reviewed.
PICO and Quest builds/device/stereo/GPU checks remain NOT_RUN; live integration scope is unchanged.

2026-11-05 miniature-style follow-up: all 20 editable Blender sources and FBX models now use
broader paper folds, chunky tapered volumes, asymmetry and matte color blocks, following the
requested Sneepsnorp3D reference direction. Home/Toolkit/Trash silhouettes were rebuilt;
arrows, book, hands, leaves, droplet, flasks and other symbols have sculpted paper geometry.
The trash can was made taller/narrower after review to preserve its standalone meaning.
Its intake target now lives inside the authored model and follows fitting/animation.
Blender export and Unity `BuildAndRender` PASSED; final focused CLI PlayMode tests PASSED
30/30. All 63 clips and asset IDs retained; all baked geometry fits radius 0.43. Refreshed
catalog, circular layout, trash-state sheet and six-second motion reel visually reviewed.
PICO/Quest APK and headset readability/stereo/GPU evidence remain NOT_RUN; small hand-icon
readability still requires the normal device acceptance check. Commands/source notes:
`ArtSource/BubbleMenu/README.md`.

2026-11-05 Undo/Redo/Reset correction: connected, beveled arrow outlines replace the
oversized detached heads. Undo points left, Redo is its exact right-pointing mirror;
both hover with a small directional turn and return. Reset uses a separate clockwise
ring with clear space around the smaller sprout. Only these three Blender/FBX sources
were re-exported; all asset IDs and clip ranges retained. Blender export and Unity
`BuildAndRender` PASSED; focused CLI PlayMode tests PASSED 30/30 at 20:36 UTC.
Idle/hover PNGs visually reviewed; isolated three-second arrow motion preview generated.
PICO/Quest APK and headset checks NOT_RUN. Commands: `ArtSource/BubbleMenu/README.md`.

2026-11-06 | F13/F15 bubble runtime integration | IMPLEMENTED; DEVICE ACCEPTANCE NOT_RUN |
`LabMain` now composes the circular bubble hand menu and contextual trash. All twenty
existing prefabs are included through `Resources/BubbleAssets.asset`, validated by build
preflight. Eight 65 mm actions per page preserve the existing palm/controller/guide paths;
actual XRI hover/poke/select drives tint, icon action, strict two-second tooltip dwell,
pop sound and delayed action. Trash supports workspace molecules, toolkit grips and the
handheld Why Lens: approach opens/red-tints the can, retreat cancels, and deliberate release
commits before the intake/lid/pop animation. Molecules use revision-checked, undoable
`GraphCommand.RemoveModel`; tools return through their existing toolkit ownership.
Focus/pause/tracking loss, recenter, stale graph, canceled release and multiple owners do
not commit. Live app renders were inspected; guide fallback occlusion was corrected.
Shared CLI EditMode PASSED 345/345; PlayMode PASSED 86/86, including fourteen actual-XRI
trash cases and real LabMain menu actions. PICO and Quest ARM64 development APK builds
PASSED; package IDs and opposite-vendor native plugin exclusion checked. No connected
device (`adb devices -l`): palm/poke/ray comfort, stereo/readability, audio and GPU/device
acceptance remain NOT_RUN. Store-signed release builds NOT_RUN for this slice.
Commands/changed-source map: `ArtSource/BubbleMenu/README.md`; test XML:
`artifacts/tests/bubble-integration-{editmode,playmode}.xml`; renders/build logs/hashes:
`artifacts/bubble-menu/integration/verification.md`; APKs:
`artifacts/{pico,quest}/bubble-integration/dr-mole.apk`.

2026-11-06 | F13 chemistry tool art | IMPLEMENTED; DEVICE ACCEPTANCE NOT_RUN |
Fifteen original sculpted models now replace the primitive tool housings in the actual
`LabMain` factories: guide, periodic table, cradle, Matter Maker, thermal chamber/dial,
Why Lens/dock, comparison stand/vials, reaction station, discovery cabinet, recovery
tray, grips and digital workbench. Editable Blender sources, FBX exports and cosmetic
prefabs share seven matte palette materials (4,120 triangles across all fifteen models).
Runtime catalog/build preflight includes the complete set in both target players.
Existing colliders, XRI selection, chemistry data, live samples, labels and lens mask
remain authoritative. Toolkit cards use static render-only miniatures of the real tools.
Visual review corrected lens dock clearance, periodic-table base contact/grip placement
and long family-key labels. Five new real-app tests cover these cases plus tool
grab/release/cancel/stow/reuse, control behavior, sample data and physical-table hiding.
Blender source/Unity import audits PASSED all 15. Shared CLI EditMode PASSED 345/345;
final PlayMode PASSED 91/91. PICO and Quest ARM64 development APK builds PASSED;
package IDs and opposite-vendor native plugin exclusion checked. No connected headset
(`adb devices -l`): target alignment, stereo/text readability, hand/controller comfort,
audio and GPU/frame-time acceptance remain NOT_RUN. Store-signed release NOT_RUN.
Source/changed-file notes and CLI commands: `ArtSource/ChemistryTools/README.md`;
tests: `artifacts/tests/chemistry-tools-{editmode,playmode}.xml`; live-app renders,
build logs, package audits and hashes: `artifacts/chemistry-tools/verification.md`;
APKs: `artifacts/{pico,quest}/chemistry-tools/dr-mole.apk`.

2026-11-05 | CONTENT FREEZE | ALL SHIPPED CHEMISTRY VERIFIED; release gate covers every content file |
`ContentReleaseCheck` and `LabContent.DraftEntries` checked only `lab-content.json`. They now also read the whole-file
review state of `periodic-table.json` and `geometry-parameters.json` (`file:<name>` entries; a file without one is Draft;
Verified needs verifiedBy/verifiedUtc). Periodic table: Verified (S18; added the missing `verifiedUtc` 2026-10-28).
Geometry parameters: Verified 2026-11-05. C09: all 118 x 3 covalent radii match exactly the Pyykko values on the
WebElements (University of Sheffield) per-element pages, read in Chrome; previously only a Wikipedia copy had been
checked. The primary papers (Wiley 2005/2009, ACS 2015 summary) are paywalled for the browser's institution and were not
read; the author's Radii09.pdf 404s. C12: Bondi van der Waals radii confirmed in Mantina et al. 2009 (open access; H 1.2 Å
is Bondi's standard, Rowland-Taylor/Mantina recommend 1.10 Å). C17 (expanded octets only with electronegative partners,
used by `LocalStates`) re-sourced from Wikipedia to Dunning et al., Acc. Chem. Res. 2013 (open access, PMC3589100;
computational, halides), with OpenStax examples in new C19. No Wikipedia-only source remains. All 102 lab-content entries
were already Verified (not re-fetched). Evidence: EditMode `artifacts/tests/content-freeze-editmode.xml` 335/335 (+1
review-state gate test; bundled content has no Draft entries); PICO release build (`--args "-release"`, debug-signed: no
signing env vars) `artifacts/pico/release-gate/dr-mole.apk` succeeded through `ContentReleaseCheck`. Not run: Quest
release build, signed release builds, device.

2026-11-07 | F01/F02/F04/F05/F07/F09/F11/F12/F14/F16/F17/F18 | IMPLEMENTED (shared Editor evidence); DEVICE ACCEPTANCE NOT_RUN |
F14: procedural cues for rejected join, sample, reaction, save, button press and first-build celebration through a pooled
spatial source set; boiling loop in the chamber; room tone while a lab is open; controller haptics on join, break and
rejected join via the rig's HapticImpulsePlayer (hands skipped); Settings > Sound: effects and ambience levels, mute,
vibration, new-compound chime. Every cue repeats something shown on screen.
F02: periodic-table Search (poke keyboard) by symbol, name or atomic number; matching tiles ringed, best match opens.
F07: comparison stand chooses any two catalog compounds, steps through same-formula catalog pairs (ethanol/dimethyl ether,
cis/trans-but-2-ene) and sets a fixed stereocenter beside its mirror image; states identical / mirror images /
stereoisomers / structural isomers / different formulas from connectivity and specified stereo. Domain `Cip`: R/S and
E/Z by CIP rule 1a over the hierarchical digraph (duplicates for multiple bonds and ring closures; no descriptor when
tied); checked on L-alanine (S), D-glyceraldehyde (R), but-2-ene (Z/E). Name tags carry descriptors.
F04: every catalog compound makes a sample; reference-phase samples sit in the chamber fixed at 25 °C/101.325 kPa (dial
off, solids packed); a complete uncatalogued model is described with formula, rule-based name and same-formula catalog
compounds. F11: cosmetic replay over the committed reaction edit (bonds retract, each atom travels to the nearest
same-element product atom, product bonds grow; real models hidden meanwhile; reduced motion skips; any edit stops it).
F12: compound log (discovery schema 6) with first-build note and chime; start screen Compound log (count, paged list,
formulas only for unbuilt compounds). F16: failed autosave stays visible on the guide panel until a save succeeds; one-off
notices last 12 s; content load failure shows a board with the reason. F18: start screen Help and about (Help, Privacy,
Credits, Sources); credits generated from SOURCES.xml (103 cited sources). F05: water pressure 25-101.325 kPa in the chamber
with a 1 atm reset; boiling point from the NIST (S14) Bridgeman and Aldrich Antoine fits anchored to 373.17 K at 1 atm
(the 344-373 K fit is used 0.15 K past its stated limit at 1 atm; at most 0.5 K is allowed); water profile re-verified
2026-11-07 and kept at version 1 because behavior at every previously savable condition (101.325 kPa) is unchanged.
F01: Settings > Access > Surroundings switches to a cosmetic virtual lab room (passthrough off, opaque background, bench
digital) and back (table search resumes); workspace, tools and samples are untouched; in MR the passthrough pause keeps
the palm menu usable and says how to switch. No palm-menu entry: it would need a new authored bubble icon. F17: lab
session schema 5 stores the bench; Load Lab restores a digital bench at its pose; Toolkit Tidy up resets tool slots.
F09: a tip left undone gains step-by-step detail after 25 s and the controller way after 50 s.
F15 (later 11-07): Settings > Access > Work height (-20 to +20 cm in 5 cm steps; a running lab moves at once); a
controller's thumbstick turns a model held in that controller about the grab point (ControllerTwistTransformer after
XRI's general follow; hands unaffected; LabMain has locomotion off, so the stick is free). PICO and Quest ARM64 dev
APKs built (`artifacts/{pico,quest}/release-features/dr-mole.apk`, before the height/twist commits).
Signed release builds (`--args "-release"`, user keystores from `~/keys`, commit dfa70b0): PICO
`artifacts/pico/release-signed-1107/dr-mole.apk` (com.drmoleslab.pico, cert SHA-256 3ad553bc...) and the first Quest
release `artifacts/quest/release-signed-1107/dr-mole.apk` (com.drmoleslab.quest, cert SHA-256 f68b29e2...); both passed
ContentReleaseCheck, apksigner verify and are non-debuggable. Install/update on a headset NOT_RUN.
Evidence: CLI EditMode 370/370 (`artifacts/tests/final-editmode.xml`), PlayMode 107/107 after the F15 additions (`artifacts/tests/final-playmode.xml`);
Editor review renders `artifacts/release-features/*.png` (start-screen pages, stand, pressure gauge, table search,
virtual lab), with text-size and overlap fixes from that review. Not run: headset stereo/readability, haptics and audio
on device, VR comfort, signed release builds for this change. Not done: occlusion and spatial anchors, one-handed model
scale (inspection size) and caption size, G4, 128-atom profiling.

2026-11-07 (late) | F03/F15/F17 | IMPLEMENTED (shared Editor evidence); DEVICE ACCEPTANCE NOT_RUN |
F03/F15 inspection scale: a held model that can be enlarged shows a Magnify button above it (poke with the other hand or
point and pull the trigger). It opens a view-only copy at eye level, up and to the right of the default layout. The copy
mirrors the model's meshes every frame, turns with it, is 2-4x (-, +, Close) and is capped at a 25 cm radius. Its size is
measured once, so idle atom motion does not make it pulse. It follows the same atoms through rebuilds. The real model
keeps its size, so joins, detach, cradle and solver are untouched; nothing is overloaded on two-hand detach.
F15: Settings > Access > Room and view > Captions: Normal/Large/Largest (1x/1.25x/1.5x) for the guide caption and
status only, combined with Large text.
F17 room anchors: lab session schema 6 `roomAnchor`. New Lab anchors the frame pose without the work height. Load Lab
moves the lab rigidly to the found anchor. When the anchor is not found, the lab stays in front with a 12 s notice,
keeps the new spot and erases the stale anchor. A recenter re-anchors the lab. Room and view adds Remember spot and
Forget spot; Privacy text updated. Adapters:
- PICO: `PicoRoomAnchors` (PXR_MixedReality create/persist/query/locate/unpersist; tracking-space mapping as for planes).
- Quest: `QuestRoomAnchors` (OVRSpatialAnchor save/load/localize/erase).
- Build manifests: PICO gets `enable_spatial_anchor`; Quest gets `com.oculus.permission.USE_ANCHOR_API` (Quest build
  only, restored afterwards).
F17 depth occlusion: Room and view > Real things in front (default on). It is requested only in room view and dropped in
the virtual lab. DrMole/MoleculeSurface has a global SOFT_OCCLUSION variant implementing the PICO/Meta SDKs' shared
soft-occlusion math, with premultiplied output so alpha 0 shows passthrough. `_EnvironmentOcclusionEnabled` fades it in,
so without depth it draws as before.
- PICO: `PicoDepthOcclusion` drives the SDK's PXR_EnvironmentDepthManager with the tracking origin; PICO builds now set
  `enable_environment_depth`.
- Quest: `QuestDepthOcclusion` uses Meta's EnvironmentDepthManager, which on the OpenXR loader needs the Unity Meta
  OpenXR package. That package is not installed, so Quest reports depth unavailable. Installing it is a package change
  left for a decision.
- Scope: only molecules (MoleculeSurface) are occluded; tools use URP Lit and are not.
Evidence: EditMode 371/371 (`artifacts/tests/editmode-1107b.xml`, + room-anchor session round trip); PlayMode 113/113
(`artifacts/tests/playmode-1107b.xml`, + caption size, magnifier, depth requests, anchor return/stale room/forget with
fake adapters, review renders `artifacts/release-features/{title-room,title-access-room-button,guide-captions-largest,magnifier}.png`).
Dev APKs `artifacts/{pico,quest}/room-1107/dr-mole.apk` built (shader variants compiled for Android); manifests checked
with aapt. Not run: anything on a headset. The SDK anchor and depth calls, real occlusion edges, anchor relocalization
across launches and rooms, and permission prompts are unverified. G4 qualification and 128-atom device profiling
(StressRun) need a headset and were not run; no headset was connected (`adb devices` empty).

2026-11-08 | F09/F13/F15 | IMPLEMENTED (shared Editor + both development builds); DEVICE ACCEPTANCE NOT_RUN |
The live Guide tool now uses the authored mole in his hole with separate physical eyes and transparent lab goggles,
replacing the old "Dr Mole says" board. A solid, faceted speech bubble faces the player's camera, expands for text and
caption preferences, and closes into twelve reused pastel smoke puffs. Dr. Mole remains present with a Talk button.
Existing application guidance, explicit experiment hints, objectives, status/recovery and carry/stow ownership remain;
routine polling respects dismissal, while new objectives, requested hints and new notices reopen speech.
The runtime alternates breathing, paw drumming, looking around and the complete two-flask experiment (pour, reaction,
soot, shake, rest). Limited head following yields to authored performances. Reduced motion holds a neutral pose;
focus/tracking/recenter and logical lab pause clear transient props and effects. The Toolkit uses a static mole icon.
Editable source/provenance: `ArtSource/DrMoleCharacter/README.md`; export: `tools/art/dr_mole_character.py`; Unity import:
`Assets/DrMole/Editor/DrMoleCharacterAssetBuilder.cs`. Complete hierarchy export preserves object effects with the rig;
an animated-empty export workaround preserves bone-parented soot visibility. Curves retain all reset paths with
94.16% fewer scalar keys (395 MiB to 33.17 MiB serialized source clips; approximately 2.1 MiB compiled clip data).
Source Blender file remains unchanged. Chemistry performances are cosmetic and do not change application chemistry.
Evidence PASSED: Blender transform/skin round trips and Unity import assertions (`artifacts/dr-mole-character/`),
EditMode 371/371 (`artifacts/tests/dr-mole-editmode.xml`), PlayMode 131/131 (`artifacts/tests/dr-mole-playmode.xml`),
and the optional real-controller recording (`artifacts/tests/dr-mole-preview.xml`). Reviewed actual LabMain renders
under `artifacts/dr-mole/`, including largest captions, raised-paw pouring/reaction, smoke and Talk. Skinned capture
timing was corrected by yielding player-loop frames; it required no runtime or source-rig workaround. The 60-second
`dr-mole-scene-preview.mp4` uses the normal idle waits and complete performances; other lab tools are culled for review.
PICO and Quest development ARM64 APKs PASSED: `artifacts/{pico,quest}/dr-mole-guide/dr-mole.apk` (99,015,837 and
96,535,540 bytes respectively). aapt and ZIP inspection confirm target package IDs, ARM64-only libraries and absence
of the other vendor's native libraries. PICO-first project settings restored after builds. Exact CLI commands, source
file groups and results: `artifacts/dr-mole/verification.json`; package details/hashes: `build-validation.json` there.
NOT_RUN: installation, stereo transparency/readability, reach, comfort and frame-time checks on PICO/Quest, because
`adb devices -l` showed no connected headset. No signed release or headset acceptance is claimed.

2026-11-08 | Village Lab UI/icon/tool replacement | IMPLEMENTED (shared Editor + both development builds); DEVICE ACCEPTANCE NOT_RUN |
The user selected style option 3 for production UI, icons and tools, explicitly excluding Dr. Mole and the workbench.
The live application now uses warm paper panels, rounded ceramic controls and separate leaf/mint/wood UI materials;
all 20 bubble miniatures use Village Lab pottery/carved-wood forms while retaining all 63 clip ranges and existing
hover, tooltip, pop, safe trash commit/cancel and reduced-motion behavior. Twelve chemistry tool skins were replaced,
with a separate VillageGrip for non-guide tools. The 16-entry runtime catalog preserves original Guide, Grip and
Workbench assets. Scientific colors, live vessel/lens contents, chemistry state, controls and interaction anchors remain.
Dr. Mole's model, static icon, rig, animations, speech, Talk/Close/Menu controls and guide handle remain unchanged.
The original workbench, legs, handle, placement controls and shared legacy palette also remain unchanged. Immutable
pre-change hashes and final verification confirm all 148 protected files are byte-identical; 32 changed import metadata
files retain their existing GUIDs. No manual scene wiring is required. Source ownership: `tools/art/bubble_icons.py`,
`tools/art/chemistry_tools.py`, `Assets/DrMole/Presentation/VillageUI.cs`, existing presentation factories and asset builders.

Evidence PASSED: Blender source/export audits; Unity units/axes/bounds/material validation; EditMode 371/371
(`artifacts/tests/village-lab-editmode.xml`); complete PlayMode 133/133 (`village-lab-final-playmode.xml` in that folder);
4 focused visual/protection checks after the final UI shadow treatment (`village-lab-final-visuals.xml`). Real LabMain
captures reviewed in `artifacts/village-lab/index.html`. PICO and Quest ARM64 development APKs passed:
`artifacts/{pico,quest}/village-lab/dr-mole.apk` (99,376,093 / 96,896,220 bytes). aapt and ZIP checks confirm correct app IDs,
ARM64-only packaging and absence of the other vendor's native libraries. Project settings, package locks, LabMain and
LabTheme returned byte-identical to their pre-build snapshots. Existing licensing refresh diagnostics did not prevent
build success. Exact commands, source groups, initial resolved test assertion, hashes and results:
`artifacts/village-lab/verification.json`, `commands.json`, `build-validation.json` and `protected-final.json`.
NOT_RUN: headset installation, stereo/readability, hand/controller reach, audio, comfort and frame time; `adb devices -l`
reported no connected headset. No signed release or device acceptance is claimed.


2026-11-08 | Toolbox inventory UI | IMPLEMENTED (shared Editor + PICO/Quest development builds); DEVICE ACCEPTANCE NOT_RUN |
The user's inventory reference replaces the toolbox's individual text cards with a five-by-two grid of larger
static 3D miniatures on one organic cream panel. Teal hover/selection discs and a distinct selected marker accompany
a shared action tray with the selected tool's name, ownership state and Take out / Bring here / Put away controls.
Selection alone never spawns or stows tools; external toolkit changes refresh the same selected actions. The header
remains the only panel grab collider, while each invisible poke plane aligns with its miniature's front. Ray/controller
trigger input is retained, short reach brings the panel closer, and interrupted or closed panels reject actions.
Hover explanations require two continuous seconds and reset on exit, switching text/target, closing, focus loss or pause.
Larger text resizes the tooltip backing. Immediate tooltips retain their existing grace and explicit Flash behavior.
Dr. Mole, the authored guide icon, workbench and protected shared materials remain unchanged (148 hashes matched).

Source: `Assets/DrMole/Presentation/Toolkit.cs`, `PokeButton.cs`, `Tooltip.cs`; contract: EXPERIENCE inventory row and
chemistry-tool-art section. PASSED: initial 17 focused checks and final complete PlayMode 144/144, including actual XRI
selection/action, tooltip timing/interruption, larger text, poke alignment, short reach and original character/bench
regressions. Final report: `artifacts/tests/toolbox-inventory-playmode.xml`. Live Editor captures reviewed at
`artifacts/toolbox-inventory/index.html`. PICO and Quest ARM64 development packages both passed (99,381,173 / 96,901,296
bytes); app IDs, vendor-library isolation and all 29 restored build inputs verified. Existing licensing refresh diagnostics
did not prevent successful builds. Exact commands, changed files, hashes and outcomes: `artifacts/toolbox-inventory/verification.json`,
`commands.json` and `build-validation.json`. EditMode was not rerun for this presentation-only slice. NOT_RUN: installation,
stereo/readability, hand/controller reach, comfort and frame timing on either headset; `adb devices -l` returned no devices.
No signed release or device acceptance is claimed.

2026-11-08 | Cartoony toolbox representations | IMPLEMENTED (shared Editor + PICO/Quest development builds); DEVICE ACCEPTANCE NOT_RUN |
Nine dedicated, outlined 3D relief icons replace scaled copies of the functional tools in the inventory grid.
Chunky silhouettes, broad pastel colors and cream highlights follow the user's inventory reference. The original
Dr. Mole icon retains its orientation and assets; the workbench and functional world tools are unchanged. The existing
selection/actions, input planes, two-second continuous-hover tooltip, interruption handling and larger text remain.
Source: `tools/art/toolbox_icons.py`, `ArtSource/ToolboxIcons/`; import: `Assets/DrMole/Editor/ToolboxIconAssetBuilder.cs`;
runtime: `Assets/DrMole/Presentation/ToolboxIconAssets.cs`, `Toolkit.cs`. The separate Resources catalog requires no
manual scene wiring. Nine models total 14,912 triangles (maximum 2,976 per icon), with 14 isolated materials.

PASSED: final Blender topology/transform/palette audit and Unity units/axes/bounds/material/triangle checks; final
focused PlayMode 9/9 (`artifacts/tests/toolbox-cartoon-icons-final.xml`), including all-tool action regressions,
cosmetic-only prefab ownership, live grid bindings, tooltip timing/interruption, larger text and protected assets.
Live renders reviewed at `artifacts/toolbox-cartoon-icons/index.html`; source render: `ArtSource/ToolboxIcons/contact-sheet.png`.
All 250 protected file hashes and 36 new icon GUIDs were preserved. The 74 validated implementation/import inputs
remained unchanged through the builds. PICO and Quest ARM64 development APKs passed at
`artifacts/{pico,quest}/toolbox-cartoon-icons/dr-mole.apk` (99,628,049 / 97,147,176 bytes). Package IDs, ARM64-only native
libraries, vendor isolation and restoration of all 29 build inputs passed. Existing licensing refresh diagnostics
did not prevent successful builds. Exact commands, changed source groups and results:
`artifacts/toolbox-cartoon-icons/verification.json`, `commands.json`, `build-validation.json` and `protected-final.json`.
EditMode and the complete PlayMode suite were not rerun for this isolated icon slice; targeted art/UI checks passed.
NOT_RUN: headset installation, stereo/readability, hand/controller reach, comfort and frame timing; `adb devices -l`
returned no devices. No signed release or device acceptance is claimed.

2026-11-10 | VR laboratory source assets v01 | SOURCE ART PREPARED; UNITY/DEVICE ACCEPTANCE NOT_RUN |
The user approved all 62 pack-v01 images and authorized lightweight Meshy generation. All 32 Meshy jobs succeeded;
30 Blender-authored modular/prop/backdrop components complete all 49 new source families. Original Meshy GLBs remain
unchanged. Editable Blender sources, prepared GLBs, actual previews and explicit repair/reconstruction provenance
are in `ArtSource/VRLaboratory/Production/v01/`; approval is in `Inputs/v01/APPROVAL.md`.
PASSED: all 62 component and 49 weighted family triangle caps, decoded GLB coverage/hashes, one primitive/material
per final model, visual inspection, apparatus fit checks and 5/5 audit-tool tests. Unique components total 28,926 triangles
and 2,599,920 GLB bytes; maximum texture dimension 512 px. Planned repetition arithmetic totals 48,874 triangles against
the unchanged 79,824 cap; it excludes future panes/details, existing gameplay geometry, lightmaps and effects.
Evidence: `Production/v01/audits/delivery-verification.json`, per-component `processing/`, actual-render review PDF,
`audits/apparatus-assembly.json` and `audits/fixture-cleanup.json`. This is source-file evidence, not runtime frame timing.
NOT_RUN: Unity import/room assembly, final modular fitting/materials, character rigs/animation, project CLI builds/tests,
PICO and Quest device acceptance. Runtime/configuration files and existing gameplay art were not changed by this slice.

2026-11-11 | Fully VR chemistry room | UNITY ASSEMBLY, LIGHTING, PICO AND QUEST BUILDS PASSED |
The approved pack is assembled in `Assets/DrMole/Art/VRLaboratory/Scenes/LaboratoryAuthoring.unity`.
`LabMain` loads `Assets/DrMole/Resources/VRLaboratoryRoom.prefab` on first VR entry. The user's
existing digital workbench follows the seated or standing setup and the MR bench preference is preserved.
The room includes all 62 components across 49 families, 202 logical placements and 226 component placements.
Three rigged researchers have phased 16 s working loops. Each has at least 5 mm measured paw/cuff
clearance across 385 sampled poses. Reduced motion suspends their loops and the two window dust systems.

PASSED in Unity 6000.3.25f1: all imports, UV2s on 59 static models, scene layout, Progressive CPU bake,
14 static batch bindings and six sampled dynamic-object probe bindings. The room has 48,884 triangles,
25 renderers/material slots, two 512² non-directional lightmaps and 52 baked probes. The conservative
texture/lightmap estimate is 10,152,104 bytes. Dust is capped at 24 particles. A distance tint in the
room shader provides haze. The game retains its shared URP configuration. Measured reports and ten
mono runtime views, including a confirmed bench at both eye heights, are under `artifacts/vr-laboratory/`.
PASSED: 371/371 EditMode and 154/154 PlayMode tests, including all eight room tests. On the first
PlayMode run an existing electron animation check failed. It passed independently and in the final
suite. Ten final Editor captures show the working bench 0.50 m ahead at both the standing and seated
heights. White enamel highlights were checked after the final shader adjustment.

Both ARM64 development builds passed. PICO (`com.drmoleslab.pico`) is 104,407,279 bytes, and Quest
(`com.drmoleslab.quest`) is 101,927,995 bytes. APK inspection verified the target-specific native
libraries and permissions, boot scene order, packaged room resource and both lightmap assets.
The APKs, logs and CLI provenance are in `artifacts/{pico,quest}/vr-laboratory/`. See
`artifacts/vr-laboratory/target-build-validation.json` for package checks and
`artifacts/vr-laboratory/delivery-validation.json` for measured geometry, lighting and tests.
NOT_RUN on both devices: installation, stereo visuals, physical reach/comfort and sustained frame
timing. No headset was connected. Reproduction and source paths are in `ArtSource/VRLaboratory/ASSEMBLY.md`.

Test evidence belongs under target-separated `artifacts/` paths in BUILD_AND_TEST.

2026-11-11 | F09/F13 | Dr. Mole chin/neck rig repair | EDITOR, PICO AND QUEST BUILDS PASSED |
Body and forelimb weights on the underside of the muzzle left the jaw behind during tracked and authored head turns.
Reweighted the shared `Mole_Skin` in `ArtSource/DrMoleCharacter/DrMoleCharacter.blend` and re-exported the game FBX.
The muzzle follows Head/Nose with a gradual transition into the throat. Nose weights, forepaw anchors, rest geometry,
UVs, materials, skeleton and animation curves are unchanged. No runtime gaze or animation code changed.
The original production prefab failed the new chin deformation check in both tracked directions and at both strong
`Idle_LookAround` poses. At the guide's in-game scale, the largest measured slip dropped from 47.40 mm to below
0.001 mm. PASSED: Blender source and FBX preservation checks; 19/19 character and speech PlayMode tests; repeated
chin check on the exact published FBX. Matched renders and measurements: `artifacts/chin-repair/`.
The project CLI built the PICO and Quest development APKs from a private copy of the working project with the delivered FBX.
Both packages passed ARM64, application ID and target-specific native library checks. APKs and build logs are in
`artifacts/pico/chin-repair/` and `artifacts/quest/chin-repair/`. PICO/Quest hardware checks were not run because
`adb devices -l` showed no connected headset. Source and reproduction details are in `ArtSource/DrMoleCharacter/README.md`.
2026-11-11 | Floating VR player workbench | UNITY, PICO AND QUEST BUILDS PASSED |
The immersive lab uses a legless chalk-enamel worktop with the powder-blue F07 edge and the matching
rear ledge and side pods. One additional instance of the approved 68-triangle F07 mesh forms the
0.90 × 0.50 m center at the gameplay resting plane. The room now contains 203 logical placements,
227 component placements, 48,952 triangles and 26 renderers. It uses the existing material, two 512²
atlases, and seven sampled probe bindings. The MR digital fallback retains its dedicated art and legs.
A placed physical table hides the digital surface. Runtime geometry checks cover bench movement,
restore, stow and both seated/standing poses. The eight room tests passed. The first full run passed
152/154. The electron animation and timed sandbox hint tests each passed their isolated rerun.
A separate final run passed all eight room tests and captured ten unobstructed workbench/room views
with the XR camera’s clipping and culling settings. PICO (104,411,783 bytes) and Quest
(101,932,479 bytes) ARM64 development APKs passed package, baked-light and serialized worktop checks.
Current outputs: `artifacts/{pico,quest}/floating-workbench/dr-mole.apk`. Source paths, measurements
and CLI operations: `artifacts/floating-workbench/workbench-validation.json` and
`artifacts/floating-workbench/target-build-validation.json`. Hardware validation NOT_RUN for both
targets. No headset was connected.
The earlier APKs and captures in `artifacts/{pico,quest}/vr-laboratory/` and
`artifacts/vr-laboratory/review/` represent the previous bench appearance.

2026-11-11 | Background researcher animation |
The measurement raccoon, sample-preparation rabbit and filtration hedgehog each have two chemistry
actions and two character-specific idle gestures. The raccoon can also hop to catch a levitating
flask, and the hedgehog can react to foam spilling into its sample dish. The 14 actions use
individual Blender-authored skeletal clips. Hand sockets drive the station tools in Unity.
Each character shuffles its regular routines and blends between them over 0.4 seconds. A shared
timer spaces the rare events and waits for a visible station to finish its current routine.
Reduced motion, focus loss and pause park the tools and clear the foam.

The three FBXs contain 17 clips including their working rests. The final Blender skin sweeps
measure minimum paw/cuff clearance above the counters of 7.2 mm, 6.3 mm and 3.2 mm respectively.
The raccoon's catch has a 4.6 cm vertical hop and returns to its perch. The final hedgehog sweep
clears the flask across all six clips. Per-clip reports and editable rigs are under
`ArtSource/VRLaboratory/UnityExport/Critters/`. The assembled room has 50,112 triangles,
33 renderers and 14 static batches. See `ArtSource/VRLaboratory/ASSEMBLY.md` for the clip list,
import, bake and playback review commands.

PASSED in Unity 6000.3.25f1. The final import checked 2,163 posed frames in rotated active
prefabs. All evaluated vertices fit the runtime culling bounds. The room uses two 512² lightmaps
and 14 probe bindings. The 24 fps review reel covers all 14 actions with both rare events in
full. Each action has a measured visible change between its start and midpoint. The test
suite passed 371/371 EditMode and 157/157 PlayMode checks. A subsequent run of the expanded
room fixture passed 12/12, including independent verification of live rendered skin motion
and Reduced Motion in the running lab. Evidence is in `artifacts/researcher-animations/`.

PASSED for the signed ARM64 development builds. PICO is 104,482,557 bytes and Quest is
102,003,237 bytes. Package inspection found all 17 animation clips, the station props,
both lightmaps and the floating worktop in each build. The shared room assets match across
targets, and each APK contains its intended vendor loader. The repository build commands,
artifact hashes and checks are in `artifacts/researcher-animations/target-build-validation.json`.
Device validation was NOT_RUN for both targets because no headset was connected.

2026-11-11 | User test feedback revision | UNITY TESTS PASSED, DEVICE NOT_RUN |
Hover tooltips (toolbox, element tiles, menu bubbles) now appear after 0.5 s (`Tooltip.HoverDwell`).
Tools no longer have grip bars. Each tool is picked up by an invisible volume around its whole body
(housing plus live tiles and controls) on the new `ToolGrab` physics layer. Far rays skip that layer, so
pointing still reaches controls. A hover/select filter yields to any control or molecule the hand could
use within 3 cm, and near-far sorting uses each interactable's own distance so a hand inside a tool
prefers it. A soft footprint shows when a tool can be lifted.
The hand menu opens with the back of the menu hand toward the face while looking at it, leaving the
palm-toward-face pose to the PICO/Quest system menu; the Meta aim system-gesture flag also suppresses it.
It is ignored while that hand holds anything and for 0.6 s after release, and a grab closes it. Bubbles
keep the menu open except Toolkit, Experiments, Load comparison, Save discovery, Confirm/Move bench,
Swap hands and Main menu. The guide's hand cue shows for 4 s per menu step instead of persistently.
The magnifier is removed. A detach pull past 12 cm breaks the bond while still held (red zone 6-12 cm
still waits for release); each hand keeps its piece. The periodic table stands 20 degrees from vertical
(was 55); `tools/art/chemistry_tools.py --only PeriodicTable` regenerated its lectern art.
Unity 6000.3.25f1 on an APFS clone of the working project: 371/371 EditMode and 161/161 PlayMode
(`artifacts/tests/feedback-1111-{editmode,playmode}.xml`). New tests cover controls-first pick-up,
per-hand holding, menu stay-open/close and both held snaps. Gesture feel, system-menu separation and
pick-up comfort need headset validation: NOT_RUN, no APK built.

2026-11-11 | F20 Simplified Chinese | UNITY TESTS PASSED, DEVICE NOT_RUN |
User direction: translate everything, accept AI-generated translation for verified content and ship it
without a Draft state or separate review (CONTRACTS `<content_verification>` and `<translations>` revised).
`LabText` attaches a TextMeshPro text preprocessor to every lab label, so labels keep English `.text` and
render Chinese at layout time; switching language re-renders open labels in place. Tables in
`Resources/DrMoleContent/Translations/zh-Hans-{interface,content}.json` (846 interface and 396 content
entries, AI-translated) cover the start screen, settings, help/privacy/credits, hand menu, tools and
tooltips, guide and hints, rule and error messages, platform status, systematic names (binary ionic and
molecular, oxidation states, single-ligand complexes), all 118 element names, every catalog compound,
caption, experiment, reaction and fact. Bare "Hydrogen/Oxygen/Nitrogen" read as the elements (氢/氧/氮);
name tags, compound log, held caption, chamber and reaction needs say 氢气/氧气/氮气. Livermorium is 鉝
(the font lacks U+2B7F7). Simplified Chinese system language selects Chinese on first launch; the start
screen's "English · 中文" button switches and is remembered (`drmole.language`). Font: Noto Sans SC subset
(GB 2312 plus table characters, 2.06 MB, OFL, credited), loaded as a runtime dynamic fallback with the
table's glyphs prewarmed into one 2048 atlas; `tools/translations/subset_cjk_font.py` regenerates it.
GuidePanel now bolds "Hint n of 3:" so multi-sentence hints match their entries.
Unity 6000.3.25f1 in the open Editor (Test Runner API): 400/400 EditMode and 164/164 PlayMode. New
`TranslationTests` (table validity, every displayed content text covered, composed labels),
`LanguageTests` (in-place switch, Noto glyphs, typed text untouched) and a translation glyph check;
an off-scene render confirmed CJK, bold, wrapping and sub/superscripts. Not reviewed by a Chinese reader.
Layout of longer Chinese strings on each panel, legibility at headset resolution and the prewarm time
at launch need headset validation: NOT_RUN, no APK built.

2026-11-12 | F15/F20 text size, language in Settings, text fit | UNITY TESTS PASSED, DEVICE NOT_RUN |
User request: check that strings fit, add text size to Settings, language on the start screen and in Settings.
Settings now leads with Language (cycles English/简体中文, also still the start-screen button) and Text size
(Normal 1.0, Large 1.3, Largest 1.5; key `drmole.textsize`, an old Large text "on" reads as Large); master
volume moved to the top of the Sound page and Text size off Access, so each page keeps seven rows.
New PlayMode `LabelFitTests` visits the start screen pages, Toolkit, Experiments, element panel (H, Fe, Rf),
reaction station, cabinet, comparison stand, chamber and Dr. Mole's bubble in English and Chinese at Normal
and Largest, failing on text outside its button, off its board or over another label or button; renders and
reports go to `artifacts/language-fit/`. First run: 118 findings, mostly Largest text (rows colliding, Help and
Credits off the board, title over the language button, card and element names) and some English-only at
Normal (element charge buttons, comparison stand buttons). Fixes: `Shapes.Fit`/`FitLabel` boxes every button
label and fixed-slot label (grows with the setting, then shrinks to fit, at most to half; TextMeshPro's own
auto-size snaps to 0.05-point steps and was unusable at these sizes); the element panel, tooltips and the
speech bubble now size to the translated text (`LabText.PreferredSize`; `GetPreferredValues(text)` measured
English); a translator fix stops a pattern spanning " · " ("Challenge · Suggested after: …" was half English).
After: 0 findings. At Normal only width-bound labels shrink (element charge buttons 0.70-0.96, "Rutherfordium"
0.72, the stand's "Isomers"/"异构体" 0.70/0.83 on a narrow button). Unity 6000.3.25f1 in the open Editor:
401/401 EditMode and 166/166 PlayMode. Headset legibility at each size: NOT_RUN, no APK built.

2026-11-12 | F02 | Upright open periodic table and family filters |
The 118 dispensing tiles are 29.5 mm square on a 34 mm pitch. The table stands 3 degrees
from vertical on two small feet, with no backing. In the open space above the transition
metals, the Metals and Nonmetals headers and ten family keys highlight the matching tiles;
pressing the active key restores all colors. English keys read along the tall swatches;
Simplified Chinese characters read upright from top to bottom. Search sits beside the
detached rows. The saved tool can still be moved, mirrored, stowed and restored.
Unity 6000.3.25f1: 402/402 EditMode and 167/167 PlayMode passed. After the typography
adjustments, 5/5 table and label-fit tests passed, followed by 4/4 table tests on the
final contrast adjustment. Checks cover the live legend, all 118 tile labels at Normal
and Largest in both languages, ray targets, search, inspection, bench clearance and grab
priority. PICO and Quest ARM64 development APKs passed package ID, signature and vendor library
checks. PICO was rebuilt from clean Gradle output: 106,308,061 bytes. Quest is 103,830,725 bytes.
APKs and inspection records: `artifacts/{pico,quest}/periodic-table/`.
Editor renders and reports: `artifacts/periodic-table/`. See the current layout
in `docs/EXPERIENCE.md`. Headset readability, reach and comfort: NOT_RUN on both platforms;
no headset was connected.
2026-11-12 | F09 / F12 named labs and Dr. Mole tutorial | IMPLEMENTED |
New Lab offers Tutorial and Sandbox after the name keyboard. Tutorial uses thirteen captioned
beats covering the hand menu and Toolkit, periodic table dispensing and inspection, forming and
breaking bonds, building recognized water, trash, Why Lens, Matter Maker and thermal chamber.
Players can skip, replay or resume a checkpoint. Sandbox keeps Dr. Mole quiet.
Session schema 7 preserves the lab name and checkpoint. Older sessions load into Sandbox.
The guide uses original synthesized vowel sounds, progressive localized captions and world-space
gesture cues. Reduced motion shows the complete line and steady cues. See the interaction
sequence in `docs/EXPERIENCE.md` and the save contract in `docs/CONTRACTS.md`.

Unity 6000.3.25f1, isolated copies of the working project, team CLI: 404/404 EditMode and
179/179 PlayMode passed. The focused scene checks exercised the menu, table, committed trash,
held lens, water sampling, deliberate dial turn and Finish. Reports are
`artifacts/tests/lab-tutorial-{edit,play,interactions}.xml`. Reviewed Editor captures are in
`artifacts/tutorial/` alongside a dry preview of the welcome voice.
PICO and Quest ARM64 development builds PASSED using `ProjectBuilder.BuildPico` and
`ProjectBuilder.BuildQuest`. Both APKs passed signature, application ID and vendor-library
checks. Build provenance, APKs and checks are in `artifacts/{pico,quest}/lab-tutorial/`.
Unity logged license-refresh diagnostics during both successful builds. Device checks are
NOT_RUN on PICO and Quest. ADB listed no connected devices.

2026-11-12 | F02 | Named element tiles and separate family legend |
Every tile now prints the full localized element name beneath its symbol. Long names fit
individually. The filter cluster has nearly square corners and about 11.5 mm of clearance
from adjacent elements. The live table has no feet. It rests at grid level and can be lifted
by the clear upper edge. The H pointer still guides pickup, with the cyan disk beneath
the table removed. Layout details are in `docs/EXPERIENCE.md`.
PASSED in Unity 6000.3.25f1: all 11 table and chemistry tool PlayMode checks, including
bench placement, pickup, family filtering and all 118 rendered names in English and Chinese
at Normal and Largest. The final bilingual preview check also passed. Reports and images
are under `artifacts/periodic-table-labels/`. PICO and Quest ARM64 development builds passed,
including package ID, signature and loader checks. The APKs are 106,378,099 and 103,898,895
bytes respectively. Build and inspection records are under `artifacts/{pico,quest}/periodic-table-labels/`.
Device legibility and reach remain untested on both headsets because ADB reported no devices.
2026-11-12 | F09 | Dr. Mole talking animation | EDITOR, PICO AND QUEST BUILDS PASSED |
The editable `11 • Talk` scene and the Unity `Talk` clip contain a four-second, 24 fps
performance. A hinged lower lip opens onto a recessed mouth. Three phrases include a
paw gesture, blink and pauses. The spoken caption reveal drives the loop in game.
Read all, closing the bubble and finishing the line return the guide to idle.
Silent notices and reduced motion keep his mouth at rest.
Unity 6000.3.25f1 passed all 29 focused PlayMode tests, including two real tutorial
lines, interruption handling, the repaired chin, and inspection of all 96 Talk frames.
All 90 original transforms matched on every frame of the ten earlier clips (1,342 frames).
PICO and Quest development APKs from the animation test snapshot both passed checks for
their package ID, ARM64 libraries, signature, and embedded Talk clip and catalog entry.
Headset testing was not run because ADB reported no devices. Matched source and Unity
checks, the animated preview, and CLI commands are in `artifacts/dr-mole-talk/`. APKs
are in `artifacts/pico/dr-mole-talk/` and `artifacts/quest/dr-mole-talk/`.
2026-11-17 | F02–F09 / F15 / F20 | Six-instrument toolkit and audit repairs | IMPLEMENTED; SHARED TESTS AND BOTH DEVELOPMENT BUILDS PASSED |
User authorized the recommendations in `docs/TOOLKIT_EVALUATION.md`. The Toolkit now presents
Periodic table, Construction cradle, Why Lens, Sample chamber, Comparison stand and Reaction station
as six persistently labeled cards. The Sample chamber carries the Maker pad and conditions controls
as one movable/stowable instrument. Ask Dr. Mole, Save discovery, Browse discoveries and Bring back
models are direct hand-menu actions. Save/Browse brings the collection within reach. Sandbox help
has four explicit demonstration topics. Existing tool IDs and session schema 7 are preserved;
old separate Maker/chamber placements resolve to one owner without discarding saved chemistry.
See `docs/EXPERIENCE.md`, `docs/FEATURES.md` and `docs/CONTRACTS.md` for the current contracts.

Trust/science repairs: ion cards show the selected species' electron count and explicitly label
neutral reference facts/Bohr shells. Ionic samples use charged ions, dotted associations and
illustrative-layout language rather than molecules or measured geometry. The lens selects and
highlights the nearest eligible target; hydrogen-bond hints follow either model's live pose.
Its summary and paginated Details preserve readable text, with matching pages on inspection copies.
Comparison preserves originals and edited models, loads atomically with one Undo, compares two
player models, distinguishes pending choices and refreshes the live relationship after edits/Undo.
Reaction inputs must be intentionally placed, released and on the physical pad; exact participants
are highlighted and the product ledger remains visible. Display equations use conventional formulas.
Discovery previews show models, observations, conditions and bundled source references before Open;
pose-only changes participate in unsaved-work protection.

Interaction repairs: cradle bond targets work immediately, retire on undock and follow a moved cradle
with the docked model. Unrelated graph edits preserve samples and their conditions. Readiness and
supported/fixed conditions remain visible; New sample permits deliberate replacement. Dial turns
remain continuous across the angle seam and reverse at the limits. Solid samples remain visibly
filled above the dial, with their appearance labeled illustrative. Recovery finds separate reachable
positions and stays stable, preserving models and explaining when space is full. Table dispensing
cancels safely and explains the second grab. Search accepts localized names through its search service;
the current keyboard remains Latin, and its prompt explicitly offers English names, symbols and numbers.
Native Chinese text entry remains open. English/Chinese labels and populated panels were checked at
Normal and Largest text sizes. Reduced motion is respected by the neutral Bohr reference.

Unity 6000.3.25f1 with installed team CLI 1.0.0-beta.13, using isolated APFS project copies:
EditMode PASSED 404/404; full PlayMode PASSED 200/200 (21 added regression checks); closing PlayMode
PASSED 8/8 after the final collection/solid/layout refinements. A final date-translation conflict was
removed and all 404 EditMode checks passed again; both APKs were regenerated after that translation-only
correction. Earlier failing reports are retained in `first-pass/`, separately from final reports.
The closing checks include actual rendered solid-window visibility and English/Chinese panel bounds;
captures were visually inspected. A read-only review found no material unresolved regression in the
changed paths. `git diff --check -- Assets/DrMole docs` PASSED. Existing unrelated working-tree changes
were preserved; the task delta is recorded against a pre-implementation baseline, not Git HEAD.

PICO ARM64 development build and package checks PASSED: 106,441,559 bytes, package
`com.drmoleslab.pico`, PXR_Loader/PxrPlatform startup, expected PICO libraries and Android Debug signature.
Quest ARM64 development build and package checks PASSED: 103,962,355 bytes, package
`com.drmoleslab.quest`, OpenXRLoader/UnityOpenXR startup, expected Meta libraries and Android Debug signature.
Both used the existing `ProjectBuilder.BuildPico` / `ProjectBuilder.BuildQuest` CLI entry points.
No dependencies or build-pipeline source changed. Successful builds still logged license-refresh
diagnostics. APKs/provenance/checks: `artifacts/{pico,quest}/toolkit-2026-11-17/`.
Evidence root: `artifacts/toolkit-implementation-2026-11-17/`; exact CLI commands in `commands.txt`,
test/device results in `verification.json`, per-target hashes/manifests/signatures in `pico/` and `quest/`,
visuals in `captures/` and `language-fit/`, task file list/patch in `changed-files.json` and
`implementation-changes.patch`. `source-snapshots.json` confirms matching code/content, package locks,
builder and Editor version across the working tree and both verification copies.

PICO device, Quest device and novice playtests: NOT_RUN; `adb devices -l` found no headsets.
Remaining manual gates are real hand/controller interaction, MR/VR and seated/one-hand reach,
both-eye text legibility, comfort and the existing first-player join/engagement/return-visit gates
in `docs/BUILD_AND_TEST.md`. These development builds are not release-signing or device evidence.

2026-11-22 | F14 | Village soundscape: music, re-voiced effects, babble voice | UNITY TESTS PASSED, DEVICE NOT_RUN |
Music: four AI-generated instrumental loops (ElevenLabs Music v2.5 via Higgsfield; Title, LabMR, LabVR,
Experiment) made seamless by `tools/art/music_loop.py` and played by `LabMusic` (2 s equal-power crossfades;
start screen, lab per surroundings, running experiment). Music ducks to 55% under Dr. Mole's voice and under the
celebration chime; new Music level on Settings > Sound (`drmole.musicvolume`, default 80%); Vibration moved to
Access so Sound keeps seven rows. Effects: 17 original cues and two room tones from `tools/art/lab_sfx.py`
(wooden/plucked kit), served by `LabAudioAssets` (built by `DrMole > Audio > Build lab audio catalog`) with
procedural fallbacks; new cues for tool pick-up/put-down, hand menu open/close/page, hover, completed guide
steps (`GuideFlow.StepCompleted`), undo/redo and VR critter chirps; VR room tone adds birdsong. Dr. Mole speaks in
an original per-letter formant babble with word pitch drift and rising questions. EditMode 404/404, PlayMode
200/200, Credits 3/3. Music license UNVERIFIED for store release (see `ArtSource/Audio/README.md`). NOT_RUN:
headset levels against passthrough, loop seams by ear, frame time.

2026-11-22 | F15 | Controller gap pass: controllers as alternate input | UNITY TESTS PASSED, DEVICE NOT_RUN |
Hands stay primary; controllers now complete the instructed path. `LabInput` reads XRI's input modality
(`MotionController`), and hints (SandboxHelp levels 1-3), guide lines, tile cards, element panel, bond and
cradle tooltips, and the Why Lens target label name grip/trigger/menu button while controllers are in use.
The tutorial's menu cue points at the menu-hand controller ("Menu button: menu") instead of a missing palm.
`HandTrackingMonitor` counts a tracked controller that stops tracking as a loss, so a grip released after it
cancels instead of committing. With hand tracking unavailable, the guide panel explains the controller path
when a controller is tracked, or asks the user to pick one up, instead of saying the lab is built only for hands.
Start screen help lists the menu button and thumbstick twist. 19 new zh-Hans entries. EditMode 406/406,
PlayMode 201/201. NOT_RUN: PICO/Quest controller pass on device (every sandbox action by controller only).

2026-12-01 | F09/F13 | Dr. Mole speech bubble: larger text in Fredoka | UNITY TESTS PASSED, DEVICE NOT_RUN |
Bubble title, caption and status use Fredoka Medium (OFL, Google Fonts; runtime TMP asset via `LabText.SpeechFont`)
with fallback to the Latin atlas for arrows and sub/superscripts and to Noto Sans SC for Chinese. Base sizes about
30% larger (caption .13, status .10, title .125) and the bubble widened to .54; text and caption size settings still
scale from these. Credited in `credits.json`. EditMode 406/406; PlayMode speech, guide visual and label fit 20/20;
Editor captures `artifacts/dr-mole/guide-normal.png` and `guide-largest-captions.png` inspected. NOT_RUN: full
PlayMode suite, Chinese caption capture, both-eye legibility on headset.

2026-12-06 | Submission packaging | Version 1.0.0 / Android code 2 |
User authorized committing the current interaction refinements and preparing a signed PICO release.
The default lab removes the construction cradle and sample tools; held-model gestures replace
cradle editing. Includes tool movement/reach, hand menu, guide text, lens, startup placement and
molecule shader fixes with regression tests. Earlier FEATURES sample/cradle requirements are
superseded for this submission by the current user-approved implementation.
Existing latest reports: EditMode 406/406 and full PlayMode 208/208 passed; these are prior test
results, not fresh release-device evidence. Release artifacts and verification belong under
`artifacts/pico/submission-1.0.0/`. Physical PICO/Quest validation and music commercial-license
confirmation remain outstanding; packaging does not establish store approval.

</updates>
