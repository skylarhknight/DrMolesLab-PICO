# Experience and hand interaction

<summary>
Use a small, reachable bench and a consistent take/join/place/turn/inspect vocabulary.
The introductory payoff is seeing intact water molecules through a phase change.
Essential actions must not depend on long-press, eye tracking, controller input, or a
vendor-specific gesture. Preserve the same interaction vocabulary on PICO and Quest.
</summary>

<layout>
The workspace is free-floating by default: a workspace frame in front of the user at working
height, the guide panel, and only the tools in use. Tools (periodic table, construction cradle,
Matter Maker, thermal chamber, Why Lens, comparison stand, Discovery Cabinet, recovery tray, guide)
come from the Toolkit on the palm menu, one of each; during the introduction each step's tool
appears at its default slot (foreground: periodic table and cradle; center: workspace; side:
chamber and lens; back: discovery shelf). Every tool is carried by its grip bar, stays upright,
faces the user when let go and can float anywhere. The workbench is optional (palm menu, remembered):
released over a confirmed digital bench or detected table, a tool rests on the surface and rides
along when the bench moves; lifted away it floats again. Turning the bench on or off moves nothing.
Handedness mirrors the default slots and menu hand. Page reference content rather than surrounding
the user with targets.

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
| Take atom | Pinch (or grab) a buildable periodic-table tile and pull, up close or along the hand ray; the atom appears in the hand only while pulled; dispense once per completed take. | Socket replenishes; cancel returns the preview without duplicating atoms. |
| Inspect element | Point a ray at any periodic-table tile or bring a fingertip near it. | Tooltip card; hides shortly after the hand leaves. Non-buildable elements say "Reference only". |
| Explain object | Ray hover or fingertip within ~6 cm of a station (ray only on work surfaces: cradle, Matter Maker pad). | Tooltip with name, how to use it, and live status; results flash briefly. Keep persistent text for essential conditions, safety/recovery and accessibility when needed; avoid visual clutter. |
| Lab actions | Turn the menu palm (left by default, right when sides are swapped) toward the face; controllers press the menu button or turn the controller palm side up; the bench-corner Menu button opens it with any input (runtimes without hand joints, e.g. PICO Emulator). | Preserve Toolkit, Workbench on/off, Undo, Reset, Undock, Load comparison, Save discovery, Skip/Replay intro, Move bench, Swap hands and Main menu. Add Redo, experiment library, collection, mode, settings and help in legible groups rather than an overcrowded palm panel. Entries that do not apply are hidden. |
| Make sample | Rest a model on the Matter Maker pad for 0.75 s. | Made once per edit; incomplete models only update the tooltip; other failures flash. |
| Join | Bring valid connection sites together; release to commit the preview. | Dashed cyan ghost connector while a valid join is in range; release grows the solid connector with a soft spatial tone. No bonding from incidental contact. |
| Move | One-hand grab moves the connected model as a unit. | A cyan outline identifies the entire held component without replacing element colors. Topology never changes from movement alone. |
| Change bond | Dock a model on the cradle and pinch a bond: single → double → triple → single, skipping orders either atom has no room for (CHEM07). Ionic links (metal to nonmetal, CHEM08) are set by their charges and do not change. | Double and triple bonds draw as two or three parallel sticks; ionic links as a dotted line, and connected ionic units use one whole-structure label, with charge retained in the model data. The same forming beat as a join plays. Undo restores the previous order. |
| Detach | Hold one atom, pinch a different atom with the other hand and pull; a unique bridge between the grasped atoms identifies the cut. Cradle dock-and-pull remains available. | The exact connector turns red and gently pulses beyond the pull threshold; retreat cancels. Release the pulling hand to confirm. Releasing the anchor hand cancels. Cyclic/ambiguous cuts do not arm. Successful release splits/recoils the connector with a short pop. No force or bond-energy measurement claim. |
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
Editable molecules follow the supplied 2026-10-26 reference recording: glossy vivid CPK
spheres (red oxygen, silver hydrogen), slender sky-blue connectors, mint rings at grasped
atoms, and compact floating name/formula labels. Studio shading keeps their form readable
against passthrough without depending on room lights. Each connected structure has one floating label for the whole molecule. Its constituent
atoms stay free of individual text, including while grasped, stretched, or ionically linked.
Display spacing is 0.135 m per angstrom, with a 0.125 m generic connector and 0.17 m join
range. Hydrogen spheres are 0.017 m in radius and connector shafts 0.0035 m. These are
illustrative display/gesture proportions, never chemical measurements or atomic radii.
Distinguish element symbols, editable models, real-material representations, and lens views.
Dr. Mole points and demonstrates instead of lecturing. Short settling sounds and local
animation mark successful actions; effects never obscure a target or imply hand haptics.
</visual_direction>

<complete_journey>
Implemented start screen (2026-10-25): "Dr. Mole's Lab" with New Lab (intro per Settings; asks before
replacing a saved lab), Load Lab (shown only when an auto-saved lab exists, with its time) and Settings
(workbench, menu hand, guided intro, name labels, sound volume). Name labels default on for new preferences, retain saved choices, and float name/formula above recognized models or symbol/name above a lone atom. Recognized structures show their compound name (water uses “Dihydrogen Oxide · H2O”). Unrecognized structures show only their formula; no “Building” placeholder or guessed compound name. Turning name labels off hides structure labels; only standalone atoms fall back to a symbol. Palm menu Main menu saves the lab and returns here.

First launch: introduce Dr. Mole, establish readable text/captions and comfortable reach,
choose MR or VR, explain only the permissions needed for that mode, then enter the replayable
five-minute introduction. Do not front-load a wall of settings or permission prompts.

After the introduction: offer the experiment library, open sandbox and discoveries as equal,
clear destinations. Each investigation gives a question, a demonstration when needed, feedback
from actual committed actions, an explanation and a save/replay path. Optional challenges do
not lock tools or punish exploration. Contextual hints become more detailed when requested.

Implemented experiment library (F10 first slice, 2026-10-27): palm menu Experiments opens a movable
panel with one card per experiment, ten as of F11 (title, question, Start/Replay, and a status line: Done with a round marker, In progress,
Challenge, or "Suggested after" a prerequisite). Every card starts; nothing is locked. Starting from the
introduction skips the rest of it and keeps the lab as it is. The guide panel shows the title, step count and
current objective; palm menu Hint reveals three levels of help one at a time, reset for each objective. The
Here marker and the Toolkit follow the objective (Build: periodic table and cradle; Sample: Matter Maker,
plus the chamber when heating; Compare: comparison stand; Lens: chamber and lens; Save: cabinet, pointing at
the palm). Completion shows the sourced explanation and saves progress, or says it could not. Palm menu
End experiment returns to free play without touching models or samples. Lessons: double and triple bonds
(O2, N2), carbon's multiple bonds (ethene, acetylene), same atoms/different structure (ethanol and dimethyl
ether, then save), ionic and covalent (NaCl, HCl), hydrogen partners (CH4, NH3, H2O), hydrogen and the
halogens (HF, HCl), water up close (sample, boil, lens, save) and the acetone challenge.

Implemented reaction station (F11 first slice, 2026-10-28; Toolkit "Reaction station"): a tray in front of
a board. The board shows the selected equation (‹ › pick among 2 H2 + O2, N2 + 3 H2, CH4 + 2 O2 and
NaOH + HCl), an atom ledger (each element before and after, total charge, "same") and which reactants are in
the tray (filled dot or empty box plus "1 of 2"). Recognized models resting in the tray count, hand-built or
put out by Load reactants, which adds only the missing ones. React swaps them for new product models in the
tray and explains the change; Undo restores the reactants. Missing reactants are named and nothing changes.
The board always says it is a virtual demonstration, not instructions for real chemistry. The board sits
above model height so models never cover its buttons. Lessons: From gases to water (build H2, then react
hydrogen + oxygen) and Boiling vs reacting (sample water, boil it: same molecules; burn methane: new ones).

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

<molecule_feedback>
F03 interaction feedback (2026-10-26): valid join previews use separated cyan dashes in the
gap between atom surfaces. Tight camera-facing mint rings mark the grasped atoms; two-hand
pulls show both pinch points. Stretching beyond the existing 6 cm detach threshold changes the selected
connector to red with a subtle thickness pulse; retreat below 3 cm cancels. Release commits
through PreviewGate, then a successful join grows the connector over 0.24 s with a soft tone;
a successful detach splits and retracts two connector halves over 0.32 s with a short pop.
The distances are gesture tuning values, not physical bond-strength measurements.

Effects are cosmetic, shared across supported elements/compounds and both target adapters.
Rejected, stale, cancelled or tracking-interrupted edits must not emit success effects or
sounds. Never change atom inventory, sample identity or chemistry from animation timing.
Free-space two-hand pulls keep the first hand as the model anchor and move only the selected
fragment; they never scale the molecule. A confirmed cut keeps the anchor fragment in its
still-pinching hand across the view rebuild. Cuts require a unique graph bridge separating the
grasped atoms. Preserve dock-and-pull and tracking/recenter cancellation; no force-driven edits.
Use a bounded effect/audio pool and a shared mobile stereo shader included via Resources. Sounds respect the normal
Unity listener mute/volume state. Device stereo visibility, levels and comfort remain T2/T6
checks on both PICO and Quest.
</molecule_feedback>
