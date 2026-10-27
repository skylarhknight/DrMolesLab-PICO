# CLI builds, validation, and release

<summary>
Use the team's custom CLI. Build/test PICO first and preserve a separate Quest profile.
Discovered CLI commands are recorded below; inspect help/source for unmapped operations.
The full FEATURES F01-F18 release requires T0-T14, with shared tests plus per-target
package/device evidence; documentation or a competition checkpoint alone cannot complete it.
</summary>

<cli_contract>
S0: inspect repository instructions, CLI source/help, CI and config before running changes.
Record actual commands and their working directory here or link their canonical repo docs.
Use existing operations rather than installing a second build system or replacing the CLI
with editor instructions. A missing operation is a gap to implement only within assigned scope.

| Logical operation (not a command name) | Required result | Actual invocation |
| --- | --- | --- |
| Inspect/validate environment | Resolve toolchain, locks and target prerequisites | `pico-cli doctor` (repo root; note it also updates the plugin cache under `~/.pico-cli`). In-Editor: Project Settings > XR Plug-in Management > Project Validation. Verified 2026-10-20. |
| Test | Run relevant shared and adapter tests; preserve exit status/report | `unity test . --mode EditMode --filter DrMole --output artifacts/tests/editmode.xml` (repo root, project closed in Editor). Suite: `Assets/DrMole/Tests/EditMode/` (T1/T3 domain, application, preview gate, content). Verified 2026-10-20. PlayMode: same with `--mode PlayMode --output artifacts/tests/playmode.xml` (`Assets/DrMole/Tests/PlayMode/`: molecule feedback, lab scene toolkit/workbench). Verified 2026-10-25. |
| Scene/asset setup | Recreate theme materials and wire the composition root | `unity run . -- -executeMethod DrMole.Editor.LabSceneSetup.Apply` (idempotent; also menu DrMole > Setup Lab Scene). Quest features: DrMole > Configure Quest OpenXR Features, also run automatically by `ProjectBuilder.BuildQuest`. |
| Build PICO / Quest | Explicit target and dev/release mode; known output path | PICO: `unity build . --target Android --execute-method ProjectBuilder.BuildPico -o artifacts/pico/dev/dr-mole.apk`. Quest: `... ProjectBuilder.BuildQuest -o artifacts/quest/dev/dr-mole.apk`. Add `--args "-release"` for release. Verified 2026-10-20: both dev APKs build (debug-signed). Source `Assets/Editor/Build/ProjectBuilder.cs` swaps loader and app ID, runs `DrMole.Editor.QuestXRSetup` for Quest, and restores PICO-first state (loader, app ID, Meta manifest config). Build hooks in `Assets/DrMole/Editor/BuildChecks.cs`: `ContentReleaseCheck` (release fails on Draft content), `QuestSceneStrip` (removes PICO-only scene objects from Quest builds), `VendorLibraryStrip` (removes the other vendor's native plugins). `unity build` returned exit 0 on a failed build, so `ProjectBuilder` calls `EditorApplication.Exit(1)` on failure in batch mode. Signing env vars `PICO_KEYSTORE_PATH`, `PICO_KEYSTORE_PASS`, `PICO_KEY_ALIAS`, `PICO_KEY_PASS` (never committed). The project must be closed in the Editor. Never add a shared `Assets/Plugins/Android/AndroidManifest.xml`: it leaks into both targets. |
| Deploy/launch | Explicit headset serial and matching package | `pico-cli app install <apk> --replace`, `pico-cli app launch com.drmoleslab.pico` (verified on emulator 2026-10-20). `pico-cli` device detection intermittently reported the emulator offline; fallback `adb -s <serial> install -r <apk>` and `adb -s <serial> shell am start -n com.drmoleslab.pico/com.unity3d.player.UnityPlayerActivity`. Hand-tracking permission on emulator: `adb shell pm grant com.drmoleslab.pico com.picovr.permission.HAND_TRACKING`. |
| Logs/profile | Target/device-tagged diagnostics and timing evidence | `pico-cli log -d <serial>`, `pico-cli app logcat`, `pico-cli app watch-crash <package>`, `pico-cli perf` (not yet run) |
| Package/release | Signed artifact and metadata; upload only when authorized | Release config verified 2026-10-20 with `--args "-release"` (non-debuggable; Quest targetSdk 34; `ManifestPermissionStrip` drops microphone/Bluetooth and release INTERNET). Signing: user keystores in `~/keys/` (aliases `drmole-pico`, `drmole-quest`), passwords in untracked `~/keys/drmole-signing.env`; first signed release APKs verified 2026-10-27 (`artifacts/{pico,quest}/release-signed/`). ProjectBuilder restores keystore settings after the build so nothing signing-related is committed. Create keystores outside the repo, e.g. `keytool -genkeypair -v -keystore ~/keys/drmole-quest.keystore -alias drmole -keyalg RSA -keysize 2048 -validity 10000`, then export `PICO_KEYSTORE_PATH`, `PICO_KEYSTORE_PASS`, `PICO_KEY_ALIAS`, `PICO_KEY_PASS` for the build (same variable names for both targets; one keystore per distributed app). Back keystores up; a lost Quest key blocks updates. Bump `AndroidBundleVersionCode` for every upload. Upload: Meta Developer Dashboard / `ovr-platform-util` to the `Competition` channel, only with the user's account and approval. |

Do not present example target names as real CLI flags. Underlying Gradle/CMake/engine/other
tools remain whatever the repository uses. Do not fabricate batch methods, build tasks, or
CLI executables. Record environment/bootstrap gaps without silently changing dependencies.
</cli_contract>

<build_profiles>
Logical identifiers `pico` and `quest` map to the existing CLI/config. They are separate build
outputs from shared product code, not necessarily separate source trees or package names.

Each profile resolves: SDK/loader, manifest/features, ABI, graphics/API levels, assets,
application identity, signing reference and distribution settings from tested config.
Exact values belong to the INTEGRATIONS compatibility record and source locks. Do not
assume identical app IDs, permissions, signing policy, or one APK that works everywhere.

Modes: `dev` enables local debugging/profiling; `release` disables development tooling and
uses maintainer-controlled signing. Maintain version codes and an intentional update/signing
strategy per distributed application [A02](SOURCES.xml). Keep private keys out of repo/logs.

Default artifact convention, adapted to the existing CLI without renaming its interface:

```text
artifacts/pico/dev/dr-mole.apk
artifacts/pico/release/dr-mole.apk
artifacts/quest/dev/dr-mole.apk
artifacts/quest/release/dr-mole.apk
artifacts/{target}/verification.md
```

APK is the native Android deliverable baseline; do not silently switch to AAB or wrap a web
app just to match this example. Confirm the actual runtime/release path in D02/D01. No
third-party APK is required. Git-ignore generated artifacts/caches and credentials while
preserving source config, asset IDs and locks. Build both profiles from a clean checkout;
verify switching targets cannot reuse stale manifests, libraries or other target-only outputs.
</build_profiles>

<device_iteration>
Deploy/launch through the CLI when it supports these operations. Authorize developer access
on each actual headset using that platform's current process. Record explicit serials.
The commands below are optional Android diagnostics, not invented custom CLI syntax [S13]:

```sh
adb devices
# Set DEVICE_SERIAL and APK_PATH to the selected headset and CLI-produced artifact first.
: "${DEVICE_SERIAL:?Set the target headset serial}"
: "${APK_PATH:?Set the CLI-produced APK path}"
adb -s "$DEVICE_SERIAL" install -r "$APK_PATH"
adb -s "$DEVICE_SERIAL" logcat -d > device-log.txt
```

Move diagnostic logs into the target artifact directory; minimize/redact user data.
Verify installation, actual XR launch, cold start and resume. Do not clear data/uninstall
to conceal update/save failures. A signing mismatch needs an explicit migration or approved
destructive reinstall, not an automatic reset. Emulator success is not device verification.
</device_iteration>

<test_gates>
STATUS and target artifacts own existing results. New/changed functionality needs fresh
relevant evidence; new gates T10-T14 are NOT_RUN until executed. Each run records passed,
failed or not-run with a reason; a hardware-only N/A requires its tested fallback.

| ID | Level | Required evidence |
| --- | --- | --- |
| T0 | Target build/device | Actual CLI recorded; clean package; cold-start XR session; grab/poke; no required controller. |
| T1 | Shared unit | CHEM01/02; self/duplicate-bond rejection; detach preserves atoms; undo/revision rules; graph-isomorphic recognition. |
| T2 | Target interaction | Dispense once; intentional join/detach; no incidental bonds; lost tracking never commits/throws; one-hand dock path. |
| T3 | Unit/device | CHEM03/05; approved profiles/ranges; temperature preserves identity; lens matches sample; copies cannot change inventory. |
| T4 | Unit/device | CHEM04; equal formulas remain distinct compounds; edits do not alter existing samples. |
| T5 | Storage/device | Shared save fixtures; save/relaunch/restore; corrupt/newer schema; write failure; compatible signed update preserves discoveries. |
| T6 | Target capability/comfort | Full hands loop; seated/handedness; no surface/denial/manual placement; missing passthrough recovery; focus/recenter; captions/non-color cues. |
| T7 | Target performance | Ten-minute warm session; dense supported sample + lens + both hands; CPU/GPU/memory/allocation/frame-time data; no crash/interaction loss. |
| T8 | Novice usability | Five first-time testers on primary target; task times, first-attempt actions, assistance, comfort and chemistry question; Quest-specific usability smoke test before claiming parity. |
| T9 | Cross-target isolation | Both profiles compile/package; inspect manifests/libs; clean target switching; shared core has no vendor types; capability-denial paths tested; no cross-vendor startup dependency. |
| T10 | Content completeness/science | All FEATURES content families have complete replayable investigations and Verified entries. Exercise each catalog graph/profile/range, added bond/element rules, stereo identity, overlays and authored reaction conservation; reject unsupported operations without fabricated results. |
| T11 | Presentation/accessibility | Audit all F01-F18 screens/stations and transitions on-device: finished assets, both-eye rendering, legible text, character/audio/caption timing, muted/non-color/reduced-motion paths, seated/standing, handedness and one-handed operation. No placeholder/debug presentation or inaccessible essential action. |
| T12 | Full journey/storage | Fresh launch → introduction → library/sandbox → experiment → save → exit/resume. Exercise more than six discoveries, search/rename/delete/cancel, settings/progress, interrupted writes, low storage, v1 migration and newer/corrupt schemas. Preserve work through mode/input changes and signed updates. |
| T13 | Release readiness | Reproducible signed packages for each target; clean install and compatible update, complete catalog/credits/licenses/privacy/help, distribution metadata matching tested capabilities, no unresolved release-blocking defects. Record artifact/config/lock hashes and final gate matrix. |
| T14 | Modes/spatial/input | Both MR and immersive VR, hands and controllers; safe explicit mode/input transitions; permission denial, absent surface/depth/anchor services, stale-room/anchor recovery, reset/forget and re-placement. Target-specific fallbacks work without losing work or falsely claiming capabilities. |

F01 placement procedures (part of T6 and T9; NOT_RUN on device). Editor rehearsal: menu
DrMole > Simulate Surface (Off / Table / No Table / Permission Denied, plus table toggle and
recenter in play mode); verified 2026-10-21, not device evidence. Filter logs on `[DrMole] Surface:`.

| ID | Gate | Procedure | Expected |
| --- | --- | --- | --- |
| T6-P1 | T6 | PICO, table 0.2–0.9 m below eyes within reach; grant SPATIAL_DATA | Outline on table; "Use this table" places bench just above the real top, no slab or legs; log `picked=` and `bench on table` |
| T6-P2 | T6 | Deny SPATIAL_DATA; relaunch app | Digital bench with legs, no "Find my table"; no second prompt on relaunch or Move bench |
| T6-P3 | T6 | No table in reach | Digital bench after about 6 s of active detection; "Find my table" rescans |
| T6-P4 | T6 | Poke "Use digital bench" while waiting for the prompt, while scanning, and with a candidate shown | Digital bench every time; detection stops (log `stopRequested=True` if pressed during start) |
| T6-P5 | T6 | Bench on table, poke Move bench; then remove/cover the table during a scan | Rescan; candidate lost returns to scanning, then times out to digital |
| T6-P6 | T6 | Recenter with bench on table, and again with digital bench confirmed | Log `reference space changed`; table bench rescans and lands flush on the table again (stale-plane cache cleared, no errors); digital bench re-placed in front with handle |
| T6-P7 | T6 | Lose passthrough during a scan, then restore it | Waiting message, no buttons; scan resumes on return; a bench already on the table stays |
| T6-P8 | T6 | Quest build | Always digital bench, no surface permission prompt |
| T9-P1 | T9 | Inspect merged manifests of both dev APKs (`aapt dump xmltree <apk> AndroidManifest.xml`) | PICO: `com.picovr.permission.SPATIAL_DATA` and `enable_plane_detection`=1. Quest: neither |

S3 checks (2026-10-22). Unit: `ComparisonTests` (T4/CHEM04), `DiscoveryServiceTests`, `FileDiscoveryStoreTests`,
`RestoreCommandTests` (T5), `GuideFlowTests` (full intro). Device checks, NOT_RUN:

| ID | Gate | Procedure | Expected |
| --- | --- | --- | --- |
| T4-D1 | T4 | Use palm-menu Load comparison, count atoms, inspect the automatically created reference samples | Both labels read C2H6O · 2 C, 6 H, 1 O; ethanol vial liquid (fill), dimethyl ether gas (no fill, spread molecules); text states phase |
| T4-D2 | T4 | Detach a bond on model A, then look at vial A and offer the broken model to the Matter Maker | Vial unchanged ("made from the model as it was"); incomplete model cannot generate a replacement sample |
| T5-D1 | T5 | Save discovery, force-quit, relaunch, place bench, pull the card out | Card still there; bench restores models and samples; no prompt on an empty bench |
| T5-D2 | T5 | Edit the bench, then pull a card | Prompt: Save, then open / Open anyway / Cancel; each does what it says |
| T5-D3 | T5/T12 | Current code: fill 6 slots, then Save again. Full F08: save beyond 6 entries and browse all pages | Current behavior requires replace-oldest confirmation; cancel preserves entries. Full release retains all entries without forced eviction and reopens entries across pages after relaunch |
| T5-D4 | T5 | Truncate `discoveries.json` in the app's `Application.persistentDataPath` (log it once; usually `files/`, reachable with `adb shell run-as <package>` on a debuggable build), relaunch | Status explains; `discoveries.corrupt.json` kept; saving works |
| T6-S1 | T6 | Fresh install: follow guidance to Sandbox; relaunch | Ring and "Here" marker on each step's station; ghost atom on TakeAtom; second launch goes to free play after placement; Replay restarts at TakeAtom |

F03 molecule feedback (2026-10-25): automated PlayMode coverage lives in
`Assets/DrMole/Tests/PlayMode/MoleculeFeedbackTests.cs`. Run via
`unity test . --mode PlayMode --filter DrMole.Tests.MoleculeFeedbackTests --output artifacts/tests/molecule-feedback-playmode.xml`.
Six tests drive actual XRI selection callbacks: join/formation, pull/red/retreat/pop,
tracking/cancelled selection, stale detach, recenter invalidation, range exit and bounded effects.
Test-camera captures go to `artifacts/tests/molecule-feedback/`; they are Editor evidence,
not stereo/headset evidence. Physical-device checks remain required on both targets:

| ID | Gate | Procedure | Expected |
| --- | --- | --- | --- |
| T2-J1 | T2/T6 | Hold each of two components in turn; approach a compatible site; retreat; approach and release | Only held components have cyan outlines; valid nearby sites show dashed cyan connectors; retreat hides them; successful release grows the solid bond with one subtle spatial tone |
| T2-J2 | T2/T6 | Dock a model, grab an atom, pull beyond 6 cm, retreat below 3 cm, then pull and release | Selected connector becomes red with a thickness pulse; retreat cancels silently; successful release retracts/pops connector halves with one short sound; atom count is unchanged |
| T2-J3 | T2/T6 | Interrupt join and detach previews with tracking loss, recenter, focus loss or cancelled selection | No success sound/animation or topology commit; restored tracking/recenter requires a fresh selection |
| T2-J4 | T6/T7 | Repeat joins/cuts with varied elements, bright/dark passthrough, both hands/controllers and muted audio | Dashes/indicator/pop remain legible in both eyes; element colors/symbols remain intact; sounds are quiet/localized and honor mute; pooled effects expire without accumulation |

Run shared tests once per relevant code/config change. Repeat device gates for each declared
supported model/OS. Keep PICO and Quest results separate; missing hardware is NOT_RUN, not a
pass. Run Quest build checks early and after integration changes; do not defer portability
until the end. R5 cannot claim a Quest-supported release with only PICO device evidence.
Old T0-T9 evidence covers the behavior actually exercised, not newly expanded features.
</test_gates>

<performance_and_evidence>
Select a refresh rate actually supported by each target/runtime. Frame budget in ms is
1000 / refreshHz: 72 Hz ≈ 13.9 ms; 90 Hz ≈ 11.1 ms. These are examples, not hardware claims.
Measure native rendering, missed frames, CPU/GPU, memory and allocations; add GC metrics
only for a managed runtime. Avoid recurring allocation in steady-state interaction.

T8 acceptance: at least four of five novices complete the introductory loop without coaching
and build water within 90 seconds; at least four independently find another investigation,
save it and reopen it on a return visit. Record assistance, failures, comfort and explanations
of phase versus chemical change. A missed target requires iteration, not a smaller product.
Repeat the target-specific usability smoke on Quest; record outcomes, not claims of educational efficacy.

For full release extend T7 to a 30-minute session per supported device/mode, exercising the
heaviest supported catalog/overlay scene, both hands, collection browsing and mode transitions.
Report p95/p99 CPU/GPU frame times against the selected refresh budget, missed frames, memory
and thermal behavior. Require p95 CPU/GPU within that budget, no sustained missed-frame runs
longer than one second, no crash/interaction loss and no unbounded memory growth; investigate
p99 spikes and record any accepted residual defect. Short introductory-loop captures alone
do not establish full-app performance. These are acceptance targets, not measured results.

Evidence: commit, actual CLI command, target/profile, config/lock hashes, tool versions,
headset model/OS/runtime, capabilities, refresh rate, artifact hash, gate/procedure/result,
logs/capture references and gaps. Keep non-sensitive release records; do not commit raw
room or hand-tracking captures by default.
</performance_and_evidence>

<distribution>
PICO release: choose and verify the intended private/store/enterprise route; do not assume
Meta dashboard access, channel names or entitlement settings apply. Distribution is an open
decision, not a runtime dependency. Quest release: validate the Quest profile and its own
platform requirements. Neither build should require the other platform's account services.
</distribution>

<meta_competition_only>
Apply only if entering the previously discussed Meta VR Start Developer Competition.
ACTIVE: entry confirmed 2026-10-20 (STATUS D01). Quest T0/T2/T6 device evidence on Quest 3/3S
is required before submission, in addition to PICO-first gates.
Checked 2026-10-20; recheck C01-C03 before submission. PICO-only delivery is not sufficient:
judges use Quest 3/3S, and the entire experience must work with hands [C02].

For a native submission, upload the Quest APK to a new `Competition` release channel and
submit a tested access link; a loose APK is not the submission. A web route has separate
rules—do not assume APK instructions cover it [C01, C02].

Deadline: 2026-11-18 12:00 PST / 15:00 America/New_York / 20:00 UTC [C01]. Prepare the public
under-three-minute demonstration, description, track/division and eligibility checks.
Freeze the judged build after the deadline and keep access available as required [C01, C02].
The judging page's 60 fps floor is competition-specific, not a shared rendering target [C03].
These requirements do not make Meta SDKs or Quest the primary product target. Competition
acceptance is a separate checkpoint and cannot waive F01-F18 or the full T0-T14 release gates.
</meta_competition_only>
