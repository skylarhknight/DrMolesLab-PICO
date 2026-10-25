# Experience and hand interaction

<summary>
Use a small, reachable bench and a consistent take/join/place/turn/inspect vocabulary.
The introductory payoff is seeing intact water molecules through a phase change.
Essential actions must not depend on long-press, eye tracking, controller input, or a
vendor-specific gesture. Preserve the same interaction vocabulary on PICO and Quest.
</summary>

<layout>
Foreground: periodic table with active element dispensers and construction cradle. Center: model/workspace.
Side within easy reach: sample chamber and dockable lens. Back: compact reference table
and discovery shelf. Mirror the arrangement for handedness; allow bench height/orientation
adjustment. Page reference content rather than surrounding the user with targets.

Use detected bounds only when available; keep targets comfortably sized. Manual placement
is a first-class path, not an error screen. With passthrough active, keep targets above the
physical surface. Avoid forced locomotion. Do not substitute a fake camera background when
passthrough is unavailable: pause tabletop interaction and explain recovery. Offer an explicit
transition to the immersive VR laboratory after safe-space confirmation; never silently hide
real furniture while a user is reaching. Both modes share chemistry, discoveries and interaction
vocabulary. VR has a reachable seated/standing layout and comfortable transitions; any optional
locomotion must respect system boundaries and reduced-motion settings.
</layout>

<interaction_contract>

| Intent | Action and commitment | Feedback/recovery |
| --- | --- | --- |
| Take atom | Grab a buildable periodic-table tile and pull (currently H/C/O); the atom appears in the hand only while pulled; dispense once per completed take. | Socket replenishes; cancel returns the preview without duplicating atoms. |
| Inspect element | Point a ray at any periodic-table tile or bring a fingertip near it. | Tooltip card; hides shortly after the hand leaves. Non-buildable elements say "Reference only". |
| Explain object | Ray hover or fingertip within ~6 cm of a station (ray only on work surfaces: cradle, Matter Maker pad). | Tooltip with name, how to use it, and live status; results flash briefly. Keep persistent text for essential conditions, safety/recovery and accessibility when needed; avoid visual clutter. |
| Lab actions | Turn the menu palm (left by default, right when sides are swapped) toward the face; controllers press the menu button or turn the controller palm side up; the bench-corner Menu button opens it with any input (runtimes without hand joints, e.g. PICO Emulator). | Preserve Undo, Reset, Undock, Load comparison, Save discovery, Skip/Replay intro, Move bench and Swap sides. Add Redo, experiment library, collection, mode, settings and help in legible groups rather than an overcrowded palm panel. Entries that do not apply are hidden. |
| Make sample | Rest a model on the Matter Maker pad for 0.75 s. | Made once per edit; incomplete models only update the tooltip; other failures flash. |
| Join | Bring valid connection sites together; release to commit the preview. | Magnetism plus ghost bond; no bonding from incidental contact. |
| Move | One-hand grab moves the connected model as a unit. | Topology never changes from movement alone. |
| Detach | Dock-and-pull baseline. Optional two-hand separation only when one bond is unambiguously targeted. | Preview highlights the exact bond; retreat cancels. No force measurement claim. |
| Control conditions | Grab/turn large constrained temperature/pressure controls where the profile supports them. | Visible units, setting, affected sample, supported range and apparatus assumptions; reset to reference conditions. |
| Inspect sample | Move or dock lens; pinch highlighted representative molecule. | Enlarged copy stays tethered and read-only; return removes the copy. |
| Save/open | Palm menu Save discovery puts a specimen card in the cabinet; take a saved card to restore. | Clear save confirmation; restoring offers to preserve unsaved work. |

</interaction_contract>

<state_rules>
Per interaction: Idle → Hover → Selected → Preview → Commit or Cancel. Preview does not
mutate chemistry. Movement and topology edits are separate intents. Only one topology
preview may commit per workspace revision; stale previews refresh.

Do not overload detachment with two-hand resizing; any inspection-scale control needs a distinct intent. No essential hidden dwell,
interlocked-finger, cupping, or palm-force action. Reserve each platform's system gestures.
Normalize input through the shared intent contract; tune thresholds per device. Provide a
one-handed dock workflow for construction, lens inspection, and controls.
</state_rules>

<first_five_minutes>
Design targets, not measured results:

| Window | Event |
| --- | --- |
| 0:00-0:30 | Place/confirm bench; Dr. Mole demonstrates taking one atom. |
| 0:30-1:15 | Build water with connection assistance. |
| 1:15-2:15 | Generate sample; explore the thermal control. |
| 2:15-3:15 | Reveal molecules; pluck and return the representative model. |
| 3:15-4:30 | Compare prepared F07 structures and samples. |
| 4:30-5:00 | Save a discovery and enter the sandbox. |

</first_five_minutes>

<failure_and_comfort>
Brief tracking loss: freeze held-object presentation at its last reliable pose and cancel
uncommitted edits; do not interpret loss as release or impart throw velocity. Longer loss:
return the object to its cradle, retaining committed data. Tune timing through D04.
Tracking restoration cannot commit an old preview. Suspend input on focus loss.

Provide reachable undo, reset, recovery tray, and lens dock. Lost objects return to the
tray, never require reaching under furniture. Scene denial/no surface offers manual
placement without repeated permission prompts. A degraded passthrough state must not
encourage contact with unseen real furniture.

Use readable symbols plus shape/labels, not color alone. Captions convey necessary audio.
Keep essential targets within comfortable reach and hands in view. When hands are
unsupported or disabled, show a truthful recovery state and offer the supported controller
path. Switching input preserves work and cancels pending gestures. Controller or emulator
input does not satisfy the separate hands-first acceptance gate.
</failure_and_comfort>

<visual_direction>
Miniature cabinet-of-curiosities lab: restrained enamel, glass, warm trim, clean molecules.
Distinguish element symbols, editable models, real-material representations, and lens views.
Dr. Mole points and demonstrates instead of lecturing. Short settling sounds and local
animation mark successful actions; effects never obscure a target or imply hand haptics.
</visual_direction>

<complete_journey>
First launch: introduce Dr. Mole, establish readable text/captions and comfortable reach,
choose MR or VR, explain only the permissions needed for that mode, then enter the replayable
five-minute introduction. Do not front-load a wall of settings or permission prompts.

After the introduction: offer the experiment library, open sandbox and discoveries as equal,
clear destinations. Each investigation gives a question, a demonstration when needed, feedback
from actual committed actions, an explanation and a save/replay path. Optional challenges do
not lock tools or punish exploration. Contextual hints become more detailed when requested.

Return visit: offer resume, library or free exploration; preserve settings and progress.
The cabinet pages/searches the complete collection beyond its six visible cards. Rename,
delete, replacement and incompatible-save states explain the outcome before destructive actions.
Help, pause, mode switch and settings remain reachable with either hand or controllers.
</complete_journey>

<polish_acceptance>
Use finished authored assets with consistent scale, materials, visual hierarchy and animation.
Dr. Mole has readable attention, demonstration, success and recovery behaviors. Audio/voice,
captions and visual feedback agree with the actual action; transitions never hide a failure.
Glass, transparency, particles, lens layers, text and hand overlap must work in both eyes
against bright/dark passthrough and the VR environment. Assess at headset resolution and reach.

Settings include handedness, seated/standing reach and height, text/caption size, reduced
motion, hint level and separate voice/effects/ambience volumes. Preserve them across launches.
Complete essential tasks one-handed, without color-only cues and with audio muted; provide a
stable docked alternative to palm interaction. Keep confirmation prompts for meaningful loss
of work, contextual help for ordinary actions, and recovery messages readable until resolved.
Verify these requirements through T6, T8 and T11-T14, not screenshots alone.
</polish_acceptance>
