# Dr Mole character

`DrMoleCharacter.blend` is the editable, packed source for the mole, his glass goggles and blinking eyes, the individual performances, and the complete performance reel with its chemistry props. Export reads this file without modifying it.

Provenance: copied from the user’s corrected `mole_animated.blend` delivery in `Documents/Codex/2026-11-04/you-are-an-expert-3d-modeller/outputs/` on 2026-11-08. The original delivery and initial repository copy had SHA-256 `7b2bf74aa92dd7b0518dc75d52cd3582dd61aa1806c3bb191f00cba69e7f28bb`. `manifest.json` records the hash of the editable source used for the current game export.

On 2026-11-11 the lower muzzle was reweighted in this source. Some cheek and chin vertices had been following the body and forelimbs when the head turned. The projecting muzzle now follows the Head/Nose bones, with a gradual blend at the throat. Nose weights, forepaw anchors, rest geometry, UVs, goggles and authored animation curves are unchanged. The repair affects the shared skin in all eleven source scenes. `tools/art/repair_dr_mole_chin.py` reproduces the one-time edit from the original hash; ordinary exports below use the already-corrected `.blend`.

Regression: `DrMole.Tests.DrMoleChinDeformationTests.ImportedChinFollowsTrackedAndAuthoredHeadTurns` measures the rendered, imported lower face during two tracked turns and two poses of `Idle_LookAround`. At the live guide's 0.36 scale, the greatest measured slip among the sampled vertices dropped from 47.40 mm to below 0.001 mm. Matched Unity views and measurements are in `artifacts/chin-repair/`.

To play the talking loop in Blender, select the **11 • Talk** scene and press Space. It plays four seconds at 24 fps. The Jaw bone under Head drives the lower lip over a recessed mouth interior. The opening and closing poses meet at the loop boundary. In Unity the same performance is available as the `Talk` clip.

Regenerate from the repository root:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/dr_mole_character.py
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/validate_dr_mole_character.py
unity run . -- -executeMethod DrMole.Editor.DrMoleCharacterAssetBuilder.Build
```

The Unity operation uses the existing project CLI and should run while the project is closed in the Editor, as described in `docs/BUILD_AND_TEST.md`. It generates materials, animations, the character and icon prefabs, the runtime Resources catalog, and an import validation report under `artifacts/dr-mole-character/`.

The round-trip validator checks flask, liquid, stream, puff and soot transforms at eleven reel frames and compares the skinned mouth and muzzle surfaces at nine poses. It writes `artifacts/dr-mole-character/blender-roundtrip.json`. Soot uses animated empty parents during export because FBX drops object-scale animation on directly bone-parented meshes. The original .blend is unchanged.

The FBX contains one baked 24 fps performance take. The importer slices its complete hierarchy into `Idle`, `Idle_PawDrum`, `Idle_LookAround`, `Wave`, `Approve`, `Disapprove`, `DigDown`, `PopUp`, `Hide_Peek`, `Chemistry`, and `Talk`. `clip-source.json` preserves the authored reel ranges. The exporter generates `manifest.json`. Keeping object and armature animation together preserves the motion of the flasks, liquid levels, pouring stream, explosion, and soot.

The generated character is metric and faces Unity +Z with +Y up. Axis probes validate the FBX conversion. A root Legacy Animation contains all eleven clips, with playback driven by the presentation controller. The catalog stores the Head bone path. Runtime gaze derives its neutral basis from the prefab forward and up axes. Every idle explicitly resets chemistry effects to their concealed pose. Chemistry is cosmetic and carries no scientific/application state.

`DrMoleCharacterAssets.Load()` exposes `Create(parent)`, `FindHead(instance)`, `GetClip(name)`, `Prefab`, `IconPrefab`, and `CreateIcon(parent)`. Create does not add gameplay scripts or change orientation. The static icon is baked from the neutral pose with MeshFilters; it has no rig, animation, physics, or scripts.

Materials use URP Lit. The goggles are a separate, lightly tinted transparent lens with physical eyes behind it. The Unity lens uses alpha blending/specular lighting rather than framebuffer refraction, so no pipeline setting, custom shader, or vendor-specific rendering service is needed. Source palette colors and the packed 2048px character texture are preserved. No camera, studio floor, studio lights, rig control meshes, colliders, or runtime behavior are exported.

Builder reruns update existing assets in place and preserve Unity asset IDs. Baked constant curves collapse to two endpoint keys (1e-7 value tolerance); dynamic curves simplify within 1e-5 while checking original keys and quarter-frame samples. Curves that cannot meet that tolerance retain their original keys. Every binding remains so an idle still resets all chemistry props. The 2026-11-08 import reduced 1,073,600 scalar keys to 62,746 (94.16%), and serialized animation files from about 395 MiB to 33.17 MiB. Per-clip evidence is in `artifacts/dr-mole-character/curve-optimization.txt`. The current manifest records 15,069 triangles, including the mouth lining and concealed chemistry geometry. Device stereo, visual readability, and headset frame-time acceptance require PICO/Quest hardware and are not established by asset generation.

Validation on 2026-11-08: the Unity builder passed all clip duration/path/material checks, sampled both flasks and all three soot blotches visibly during Chemistry, and verified that every idle hides chemistry geometry. Blender FBX round-trip validation passed for all sampled prop transforms. A separate diagnosis compared source and FBX deformed `Mole_Skin` bounds and Arm/Paw bone positions at reel frames 1 and 1177; raised-paw height and skin bounds matched within about 2e-7 meters (`artifacts/dr-mole-character/skin-roundtrip.json`). Unity review captures must yield a frame after manually sampling an Animation before `Camera.Render`, so skinned meshes refresh; the corrected capture showed paws holding the pouring flasks. These are Editor/asset checks, not headset evidence.
