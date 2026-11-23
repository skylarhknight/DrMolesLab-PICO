# Lab audio sources (F14)

Cozy "village workshop" soundscape: warm wooden and plucked sound effects, gentle acoustic music
loops, and Dr. Mole's original babble voice. Every sound repeats something already shown on
screen; muting loses no information (EXPERIENCE `<chemistry_feedback>`, captions convey audio).

## Sound effects: original, deterministic

`python3 tools/art/lab_sfx.py` (numpy, no recordings or downloads) synthesizes every cue from a
small kit (marimba, kalimba, glockenspiel, wood block, Karplus-Strong pluck, filtered noise) into
`Assets/DrMole/Art/Audio/SFX/` as mono 16-bit 44.1 kHz WAV, peak 0.48 (loops 0.30).

| Cue | Sound | Played by |
| --- | --- | --- |
| Join / Break | rising marimba pair / wood tok and falling pluck | `MoleculeFeedback`, `ReactionAnimation` |
| Reject | two soft low wood knocks | `WorkspacePresenter`, `ReactionStation` |
| Sample, React, Save, Celebrate | kalimba sparkle, whoosh into bell chord, glockenspiel ding-dong, marimba fanfare | stations, cabinet, first-build celebration |
| Press, Hover | wood tick, faint tick (rate-limited) | `PokeButton` |
| Pickup / PutDown | soft upward boop / wooden set-down | `ToolBody` grab and rest |
| MenuOpen / MenuClose, PageTurn | paper and kalimba, paper flick | `HandMenu`, `TitleScreen` pages |
| Step, Undo | kalimba "you did it", falling pluck pair | `GuideFlow.StepCompleted`, hand menu Undo/Redo |
| Critter | small whistled chirps | VR lab critters in view, every 20-40 s |
| RoomTone / VRRoomTone | 8 s warm room bed / 16 s bed with distant birdsong | `LabAmbience` (MR / VR) |

`LabAudio` keeps procedural stand-ins for every cue, so a missing catalog never silences feedback.

## Music: AI-generated

Four instrumental loops generated 2026-11-22 with **ElevenLabs Music v2.5 through Higgsfield**
(two renders per track; `manifest.json` records prompts, job ids and the selected render). Prompts
describe a mood and instruments only and name no existing game, composer or artist.

| Track | Use | Length |
| --- | --- | --- |
| Title | start screen | ~57 s |
| LabMR | lab over passthrough (sparse, mixed 2 LU quieter) | ~116 s |
| LabVR | virtual lab (fuller) | ~117 s |
| Experiment | while an experiment runs | ~56 s |

`python3 tools/art/music_loop.py` (numpy + ffmpeg) turns each selected raw render in `raw/` into a
seamless loop: it drops the trailing fade, finds the beat near the prompt tempo, snaps the loop to
whole bars and to where the onsets line up with the start again, crossfades the material after the
loop end into the start (2 s, equal power), loudness-normalizes (about -20 LUFS, true peak -3 dBTP)
and writes Ogg Vorbis to `Assets/DrMole/Art/Audio/Music/`. To pick the other render, change
`selected` in `manifest.json` and rerun the script, then the Unity build step below.

**License: UNVERIFIED.** Confirm that the Higgsfield / ElevenLabs Music terms for the account's plan
allow commercial distribution of generated output before a store release.

## Unity

`DrMole > Audio > Build lab audio catalog` (or
`unity run . -- -executeMethod DrMole.Editor.LabAudioAssetBuilder.Build`) applies import settings
(cues PCM decompress-on-load, room tones Vorbis in memory, music Vorbis streaming) and writes
`Assets/DrMole/Resources/LabAudioAssets.asset`.

Levels: master volume, Effects, Ambience, Music (default 80%) and Voice on Settings > Sound; mute
silences all. Music ducks to 55% while Dr. Mole speaks and dips under the celebration chime.
