# CLI builds, validation, and release

<summary>
Use the team's custom CLI. Build/test PICO first and preserve a separate Quest profile.
Exact CLI syntax is not supplied: discover it, do not invent it. Shared unit tests plus
per-target package/device evidence are required; documentation alone does not build an APK.
</summary>

<cli_contract>
S0: inspect repository instructions, CLI source/help, CI and config before running changes.
Record actual commands and their working directory here or link their canonical repo docs.
Use existing operations rather than installing a second build system or replacing the CLI
with editor instructions. A missing operation is a gap to implement only within assigned scope.

| Logical operation (not a command name) | Required result | Actual invocation |
| --- | --- | --- |
| Inspect/validate environment | Resolve toolchain, locks and target prerequisites | `pico-cli doctor` (repo root; note it also updates the plugin cache under `~/.pico-cli`). In-Editor: Project Settings > XR Plug-in Management > Project Validation. Verified 2026-10-20. |
| Test | Run relevant shared and adapter tests; preserve exit status/report | `unity test . --mode EditMode --filter DrMole --output artifacts/tests/editmode.xml` (repo root, project closed in Editor). Suite: `Assets/DrMole/Tests/EditMode/` (T1/T3 domain, application, preview gate, content). Verified 2026-10-20. |
| Scene/asset setup | Recreate theme materials and wire the composition root | `unity run . -- -executeMethod DrMole.Editor.LabSceneSetup.Apply` (idempotent; also menu DrMole > Setup Lab Scene). Quest features: DrMole > Configure Quest OpenXR Features, also run automatically by `ProjectBuilder.BuildQuest`. |
| Build PICO / Quest | Explicit target and dev/release mode; known output path | PICO: `unity build . --target Android --execute-method ProjectBuilder.BuildPico -o artifacts/pico/dev/dr-mole.apk`. Quest: `... ProjectBuilder.BuildQuest -o artifacts/quest/dev/dr-mole.apk`. Add `--args "-release"` for release. Verified 2026-10-20: both dev APKs build (debug-signed). Source `Assets/Editor/Build/ProjectBuilder.cs` swaps loader and app ID, runs `DrMole.Editor.QuestXRSetup` for Quest, and restores PICO-first state (loader, app ID, Meta manifest config). Build hooks in `Assets/DrMole/Editor/BuildChecks.cs`: `ContentReleaseCheck` (release fails on Draft content), `QuestSceneStrip` (removes PICO-only scene objects from Quest builds), `VendorLibraryStrip` (removes the other vendor's native plugins). `unity build` returned exit 0 on a failed build, so `ProjectBuilder` calls `EditorApplication.Exit(1)` on failure in batch mode. Signing env vars `PICO_KEYSTORE_PATH`, `PICO_KEYSTORE_PASS`, `PICO_KEY_ALIAS`, `PICO_KEY_PASS` (never committed). The project must be closed in the Editor. Never add a shared `Assets/Plugins/Android/AndroidManifest.xml`: it leaks into both targets. |
| Deploy/launch | Explicit headset serial and matching package | `pico-cli app install <apk> --replace`, `pico-cli app launch com.drmoleslab.pico` (verified on emulator 2026-10-20). `pico-cli` device detection intermittently reported the emulator offline; fallback `adb -s <serial> install -r <apk>` and `adb -s <serial> shell am start -n com.drmoleslab.pico/com.unity3d.player.UnityPlayerActivity`. Hand-tracking permission on emulator: `adb shell pm grant com.drmoleslab.pico com.picovr.permission.HAND_TRACKING`. |
| Logs/profile | Target/device-tagged diagnostics and timing evidence | `pico-cli log -d <serial>`, `pico-cli app logcat`, `pico-cli app watch-crash <package>`, `pico-cli perf` (not yet run) |
| Package/release | Signed artifact and metadata; upload only when authorized | Release config verified 2026-10-20 with `--args "-release"` (non-debuggable; Quest targetSdk 34; `ManifestPermissionStrip` drops microphone/Bluetooth and release INTERNET). Signing UNRESOLVED: no release keystore yet, so release APKs carry Unity's debug key and are not uploadable. Create keystores outside the repo, e.g. `keytool -genkeypair -v -keystore ~/keys/drmole-quest.keystore -alias drmole -keyalg RSA -keysize 2048 -validity 10000`, then export `PICO_KEYSTORE_PATH`, `PICO_KEYSTORE_PASS`, `PICO_KEY_ALIAS`, `PICO_KEY_PASS` for the build (same variable names for both targets; one keystore per distributed app). Back keystores up; a lost Quest key blocks updates. Bump `AndroidBundleVersionCode` for every upload. Upload: Meta Developer Dashboard / `ovr-platform-util` to the `Competition` channel, only with the user's account and approval. |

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
All tests initially NOT_RUN in this documentation revision; reconcile with real evidence.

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
| T4-D1 | T4 | Poke Load comparison, count atoms, poke Make A and Make B | Both labels read C2H6O · 2 C, 6 H, 1 O; ethanol vial liquid (fill), dimethyl ether gas (no fill, spread molecules); text states phase |
| T4-D2 | T4 | Detach a bond on model A, then look at vial A | Vial unchanged ("made from the model as it was"); Make A on the broken model is refused |
| T5-D1 | T5 | Save discovery, force-quit, relaunch, place bench, pull the card out | Card still there; bench restores models and samples; no prompt on an empty bench |
| T5-D2 | T5 | Edit the bench, then pull a card | Prompt: Save, then open / Open anyway / Cancel; each does what it says |
| T5-D3 | T5 | Fill all 6 slots, then Save again | Replace-oldest confirmation; cancel keeps all six |
| T5-D4 | T5 | Truncate `discoveries.json` in the app's `Application.persistentDataPath` (log it once; usually `files/`, reachable with `adb shell run-as <package>` on a debuggable build), relaunch | Status explains; `discoveries.corrupt.json` kept; saving works |
| T6-S1 | T6 | Fresh install: follow guidance to Sandbox; relaunch | Ring and "Here" marker on each step's station; ghost atom on TakeAtom; second launch goes to free play after placement; Replay restarts at TakeAtom |

Run shared tests once per relevant code/config change. Repeat device gates for each declared
supported model/OS. Keep PICO and Quest results separate; missing hardware is NOT_RUN, not a
pass. Run Quest build checks early and after integration changes; do not defer portability
until the end. S4 cannot claim a Quest-supported release with only PICO device evidence.
</test_gates>

<performance_and_evidence>
Select a refresh rate actually supported by each target/runtime. Frame budget in ms is
1000 / refreshHz: 72 Hz ≈ 13.9 ms; 90 Hz ≈ 11.1 ms. These are examples, not hardware claims.
Measure native rendering, missed frames, CPU/GPU, memory and allocations; add GC metrics
only for a managed runtime. Avoid recurring allocation in steady-state interaction.

Proposed T8 target: four of five novices complete the water loop without coaching and build
water within 90 seconds. Record outcomes, not claims of proven educational efficacy.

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
These requirements do not make Meta SDKs or Quest the primary product target.
</meta_competition_only>
