# Platform integrations and compatibility

<summary>
PICO-first with a separate Meta Quest target. The custom CLI and existing stack are
preserved; no engine/SDK versions are pinned by this document. Prefer a shared OpenXR
path where compatible, but verify capabilities on each exact headset/runtime.
The generative chemistry model is shared plain C# (CHEMISTRY); no platform chemistry fork,
network service or new simulation dependency is selected. Validate its performance on each target.
</summary>

<selection_policy>
Custom CLI describes workflow, not rendering technology. Inspect source/config before
choosing bindings or SDKs. Native, engine-managed and web-based runtimes need different
integration paths; do not install a Unity package into an unrelated stack or assume a
browser app exposes native OpenXR. If the actual architecture differs, record it in D02
and adapt the platform boundary, not the chemistry core.

For a compatible native/engine path, use common OpenXR facilities first, target extensions
only as needed. PICO and Meta provide OpenXR documentation [P01, Q01](SOURCES.xml); this is
not proof of identical features, interchangeable SDKs, or a single portable APK. Keep the
minimum existing dependencies; do not import either vendor's full suite by default.
</selection_policy>

<capability_policy>
Same full-product contract for both targets. STATUS and target artifacts own current evidence;
new capability work is UNVERIFIED until separately tested on each supported headset/runtime.

| Capability | Required behavior | Missing/denied behavior |
| --- | --- | --- |
| Head tracking/stereo/session lifecycle | Required to enter the XR experience | Explain failure; do not enter a broken session. |
| Hand tracking and app selection/manipulation | Required for the hands-first release gate | Explain recovery and offer explicit controller input; controllers do not count as hands compliance. |
| Controllers | Complete alternate input path through shared intents | Preserve the hands path; test device-supported buttons/haptics separately. |
| Immersive VR | Required complete laboratory mode | Explain unavailable XR/session prerequisites; do not claim a finished VR mode until tested. |
| Passthrough | Required for the physical-table MR mode | Pause tabletop interaction; offer explicit safe transition to VR or recovery. Do not encourage reaching toward unseen furniture. |
| Surface detection/room semantics | F17 placement enhancement where supported; currently PICO plane detection, Quest not integrated | Digital bench with manual reachable placement; no repeated permission prompts. Missing integration on capable hardware remains delivery work. |
| Persistent placement and depth occlusion | F17 enhancements on supported runtimes; implementation and device tests required where available | Manual re-placement and readable rendering fallback; denial or stale anchors preserve saved work. Never gate shared startup. |
| Eye tracking | Optional enhancement to the same interaction contract | Every essential action remains available without it. |
| Store/platform account services | Only when a distribution path requires them | Isolate to that profile; never bypass a required entitlement check. |

</capability_policy>

<api_map>
Candidate public API families, not approved installed bindings or fictional application methods.
Source IDs link to SOURCES; resolve exact signatures against installed headers/packages.

| Concern | Standard/target entry point | App boundary |
| --- | --- | --- |
| Runtime feature discovery | `xrEnumerateInstanceExtensionProperties`, relevant system properties [X01, X02] | CapabilityProvider |
| Hand joints | `XR_EXT_hand_tracking`; `xrCreateHandTrackerEXT`, `xrLocateHandJointsEXT`, `xrDestroyHandTrackerEXT` where supported [X03, X04] | HandInputAdapter |
| PICO-specific features | Selected PICO runtime/SDK documentation and supported-extension list [P01] | Platform/Pico only where not shared |
| Quest-specific features | Meta native/OpenXR docs and hand-enablement requirements [Q01, Q02] | Platform/Quest and Quest manifest profile |
| Passthrough | A verified runtime compositor path; Meta documents `XR_FB_passthrough` [Q03]. Verify PICO's selected path separately [P01]. | PassthroughAdapter |
| Surface queries | Only the installed target SDK's verified scene/plane API | PlacementAdapter; no MRUK/PICO scene type outside adapter |
| Local storage | Runtime binding to Android app-private storage [A01] | StorageAdapter |

OpenXR hand-joint tracking is not a ready-made grab/poke framework. Reuse the existing
interaction layer or map joints to the shared intent contract. Enable supported extensions
before using their functions; inspect runtime/system support, permission, lifecycle and
current data validity separately [X01-X04]. Do not infer support from a package compiling,
a headset brand, or an extension's vendor prefix. [X01, P02](SOURCES.xml)
</api_map>

<compatibility_record>
S0 records the following with the actual CLI/config; do not guess or take a moving sample
branch as a dependency lock. Keep values in source config/locks; evidence links to them.

| Record | Shared / per target | Initial value |
| --- | --- | --- |
| CLI entry point/version, operation mapping | Shared | `pico-cli` 0.6.0 (public) + `unity` CLI 1.0.0-beta.13; mapping in BUILD_AND_TEST |
| Engine/runtime/language/compiler and renderer | Shared unless justified | Unity 6000.3.25f1, C#, URP 17.3.0, Linear color space, IL2CPP |
| SDK/binding versions and dependency lock/config hash | Shared + target overlays | `Packages/manifest.json` + `packages-lock.json`. PICO XR/SpatialAdapter, MCP extensions, gltf, USD track `#main`/`#master`/`#dev` (unpinned; locked only by `packages-lock.json`). XRI 3.4.0, XR Hands 1.7.3, Input System 1.20.0, XR Management 4.6.1, OpenXR 1.18.0, Meta XR Core SDK 207.0.1 (Quest, unused by PICO build). |
| XR provider/loader and enabled extension/features | Per target | PICO: `PXR_Loader` only (Android); OpenXR loader off. Blocks: VST, controller, hand, grab (spatial mesh, plane, locomotion blocks disabled 2026-10-20). Plane detection enabled through PXR project setting `planeDetection` (PICO builds only; `ProjectBuilder` clears it for Quest) and read by `PicoSurfaceSource`, not the MCP plane block. Quest (applied by `ProjectBuilder.BuildQuest`): OpenXR loader; features MetaQuestFeature, HandTracking, MetaHandTrackingAim, MetaXRFeature; passthrough via Meta XR Core `OVRPassthroughLayer` created at runtime; Meta manifest config hands=ControllersAndHands, passthrough=Required for Quest builds only. |
| Android build tools, SDK/NDK/JDK where applicable, API levels, ABI, graphics API | Per target | PICO: Android SDK platform 35 present; min SDK 32, target SDK Auto, ARM64, IL2CPP, Vulkan + OpenGLES3 (manual list). Quest: same, target SDK 34 (platform 34 in Unity's bundled SDK). |
| Exact headset model, OS/runtime, permissions and capability probe | Per tested device | Supported targets PICO 4 Ultra, PICO Swan; OS/runtime versions not named; no physical device yet (emulator only); UNVERIFIED |
| Supported/selected refresh rate and render configuration | Per tested device | UNVERIFIED |
| Package ID, platform app ID if needed, signing reference, release route | Per target/profile | PICO `com.drmoleslab.pico`; Quest `com.drmoleslab.quest`. Dev builds debug-signed; release signing via env vars from user keystores outside the repo (signed APKs verified 2026-10-27); release routes UNRESOLVED. Quest target SDK pinned to 34 by `ProjectBuilder.BuildQuest` (Meta: immersive apps target 32-34, Android 14 required since 2026-03-01; checked 2026-10-20 via developers.meta.com publish-mobile-manifest); PICO also builds at 34 (committed `AndroidTargetSdkVersion: 34`; was documented as Auto/36). `MetaManifestStrip` removes the Quest launcher category, `com.oculus.*` metadata and `uses-horizonos-sdk` that Meta's `OVRGradleGeneration` adds to every Android build from PICO builds. Unity adds RECORD_AUDIO/MODIFY_AUDIO_SETTINGS/BLUETOOTH because SDK code references `Microphone`; `ManifestPermissionStrip` removes them from both targets, and INTERNET from release builds. PICO SDK's unconditional WRITE_SETTINGS is kept (vendor-injected; removal untested). |

</compatibility_record>

<isolation_and_permissions>
Target profile selects source sets, SDK artifacts, loader/bootstrap, manifest overlays and
services. Inspect the final merged manifest and packaged libraries for both targets.
Both adapters may exist in source; incompatible loaders/native libraries must not leak
into the other build. Keep one active XR provider path. Shared libraries are allowed when
explicitly compatible; exclusions are not a simplistic vendor-name blacklist.

Manifest permissions/features are platform-specific. For example, Meta's hand-enablement
requirements belong to Quest only unless independently required elsewhere [Q02]. Request
spatial access only when using surface detection. Compositor passthrough is not raw camera
capture [Q03]; camera, microphone, location and broad-storage permissions are not baseline
requirements. Review SDK-generated additions rather than approving them wholesale.

The full core laboratory, catalog, progress and discoveries work offline with bundled verified
content. Online services are extension choices, not prerequisites or permanently excluded features.
Define their purpose, consent, failure behavior and data ownership before adding dependencies.
Use the existing CLI for development; vendor profilers or adb may supplement it without
becoming runtime dependencies. No extra agent framework, MCP server or vendor CLI is assumed.
</isolation_and_permissions>
