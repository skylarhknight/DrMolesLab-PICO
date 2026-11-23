# Experience and hand interaction

<summary>
The primary experience is free molecule construction and manipulation in a reachable workspace,
with an optional bench and a consistent take/join/move/turn/separate/inspect vocabulary.
The immediate payoff is a responsive connection and a structure settling into an understandable
shape. CHEMISTRY supplies that behavior independently of a catalog match.
Essential actions must not depend on long-press, eye tracking, controller input, or a
vendor-specific gesture. Preserve the same interaction vocabulary on PICO and Quest.
</summary>

<layout>
The workspace is free-floating by default: a workspace frame in front of the user at working
height, Dr. Mole with a world-space speech bubble, and only the tools in use. The Toolkit contains
six instruments, one of each, with persistent names. Its two rows of three contain the Periodic table,
Construction cradle, Why Lens, Sample chamber, Comparison stand and Reaction station.
The Sample chamber carries its Matter Maker pad and conditions controls together.
Ask Dr. Mole, Save discovery, Browse discoveries and Bring back models are direct hand-menu actions.
During the introduction each step's tool
appears at its default slot (foreground: periodic table and cradle; center: workspace; side:
chamber and lens; back: discovery shelf). Every tool is picked up by its body: pinch or grab anywhere on
the tool from close by (no grip bar). The tool's own controls (tiles, buttons, dials, atoms and molecules)
win within about 3 cm of the hand; a soft footprint shows when the hand can lift the tool. Far rays skip the
pick-up volume so pointing still reaches controls. A carried tool stays upright,
faces the user when let go and can float anywhere. The workbench is optional (hand menu, remembered):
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
vocabulary. Starting a new immersive VR lab brings out the existing digital workbench, without
changing the saved MR workbench preference. An explicit bench command still takes precedence.
In VR the work surface floats at the confirmed bench pose. Its chalk enamel face and powder-blue
edge match the laboratory cabinetry. The 0.90 × 0.50 m surface follows the live bench throughout
its movement range. The rear ledge and side pods follow within the furnished area. Stowing the
bench or selecting a physical table hides the virtual worktop and its surround. The 6.4 m
laboratory stays aligned to the tracking
floor after entry or explicit workspace recovery. Looking around or adjusting work height must
not move the room. The stationary player can work seated or standing without locomotion.
Three background researchers have distinct working and idle animations. The raccoon weighs samples
and records observations, the rabbit pipettes and shakes capped tubes, and the hedgehog stirs and
inspects a flask. Each station shuffles four routines independently. A floating flask at the balance
station and a contained foam overflow at the filtration station are occasional cosmetic events.
An event starts at an animation boundary in a visible station. Looking away never moves the player
or interrupts their experiment. Reduced motion holds the researchers in their working poses, returns
props to their stations and clears dust. Distance haze is confined to the environment materials. See the
[measured laboratory layout](../ArtSource/VRLaboratory/DESIGN.md) for station positions and reach.
</layout>

<interaction_contract>

| Intent | Action and commitment | Feedback/recovery |
| --- | --- | --- |
| Take atom | Pinch or grab a buildable periodic-table tile, pull clear and release. Grab the released atom to move or join it. The element panel's "Take as" buttons choose the supported state (Cl or Cl-, O, O- or O2-). A take keeps the state chosen when the grip began. Metals start as their cation. Ionic links join only atoms taken as opposite ions. | The socket replenishes after each completed take. A short cue explains the next grab. Cancellation, tracking loss and a changed workspace frame discard the uncommitted take. |
| Inspect element | Point a ray at any periodic-table tile or bring a fingertip near it. | A tooltip card appears after 0.5 s on the same tile and hides shortly after the hand leaves. Every element can be taken. The card states its supported local states and connection rules. |
| Element panel | Tap any tile with a fingertip, trigger-point it with a ray, or pinch a bright tile and release without pulling. | The panel shows the selected atom or ion's charge and electron count above explicitly labeled neutral-element reference facts. The simplified Bohr model retains the sourced neutral shells and a nucleus capped at 60 spheres. Its caption identifies the neutral reference. Reduced motion stops the rotation. Tapping another tile switches it, X closes it, and it stows with the table. |
| Explain object | Ray hover or fingertip within ~6 cm of a station (ray only on work surfaces: cradle, Matter Maker pad). | Tooltip with name, how to use it, and live status; results flash briefly. Keep persistent text for essential conditions, safety/recovery and accessibility when needed; avoid visual clutter. |
| Lab actions | Raise the menu hand (left by default, right when sides are swapped) and turn its back toward the face, like checking a watch, while looking at it. The palm-toward-face pose stays reserved for the headset's system menu. The gesture is ignored while that hand holds a tool, atom or molecule and for 0.6 s after it lets go; a held object closes an open hand menu. Popping a bubble keeps the menu open, except actions that move attention elsewhere (Toolkit, Experiments, Ask Dr. Mole, Save discovery, Browse discoveries, Confirm/Move bench, Swap hands, Main menu). Controllers press the menu button or turn the controller palm side up; the bench-corner Menu button opens it with any input (runtimes without hand joints, e.g. PICO Emulator). | Prioritize Toolkit, Undo/Redo, recovery, Save, settings and help. Preserve Workbench on/off, Reset, Undock, Water tour / Skip tour, Hide/Show hints, Move bench, Swap hands and Main menu in legible groups. Comparison loading is on the Comparison stand. F10 library visibility is D08; do not add it as a required release flow. |
| Toolbox inventory | Poke or ray-select an instrument miniature, then use the shared Take out / Bring here / Put away controls. Grab the header to move the panel. Tidy up returns visible instruments to their default slots. | Six named cards occupy three columns on one organic cream panel, with teal hover/selection discs and separate selection markers. Each card's name stays visible. The selected name, description, ownership status and actions also stay visible. Tooltips add detail after 0.5 seconds of continuous hover. Short reach brings the panel closer. |
| Make sample | Rest a model on the integrated Sample chamber pad for 0.75 s. Lift and replace the model, edit that component, or use the explicit new-sample action to repeat. | Persistent readiness states explain placement, incomplete models, catalog coverage and supported conditions. An unrelated workspace edit preserves the current sample. The pad and chamber move and stow together. |
| Ask for help | Choose Ask Dr. Mole from the hand menu. | Dr. Mole opens the current guidance or a contextual explanation in Sandbox. Visible topic buttons offer taking atoms, taking models apart, inspecting and making a sample. |
| Save or browse | Choose Save discovery or Browse discoveries from the hand menu. | The Discovery Cabinet comes within reach for the requested action, even if previously placed elsewhere. It preserves save, search and paging, and opens a preview before an explicit restore. |
| Recover models | Choose Bring back models, or let automatic recovery return a model that leaves the workspace. | Unheld, undocked models receive separate reachable positions and a return cue. Recovery preserves each complete component. If the nearby space is full, committed objects remain intact and a message requests more room. |
| Join | Bring compatible connection sites together; release to commit the preview. | Model-derived open-site cues and dashed cyan connector while a valid join is in range; release grows the connector with a soft tone and relaxes supported geometry, even without a name. Preview and commit share chemistry validation. Explain rejection or unavailable geometry without claiming chemical impossibility. No bonding from incidental contact. |
| Move | One-hand grab moves the connected model as a unit. | A cyan outline identifies the entire held component without replacing element colors. Topology never changes from movement alone. |
| Explore shape (planned) | Explicitly select conformation/inspection manipulation; use atom handles or a docked bond-rotation control, distinct from detach and inspection scaling. | Selected anchors follow the input; the rest relaxes with supported angle/torsion/stereo constraints. A whole-model grab remains rigid. Unsupported geometry stays usable and explains its limits on inspection; no solver-driven reactions. |
| Edit stereo | Dock the model and tap (pinch and release without pulling) a stereocenter or an end of a stereo C=C: first tap fixes the configuration the settled model shows, the next mirrors it, the next makes it unspecified again. Atoms that are not stereo units ignore the tap. | A thin band marks each specified center/C=C end; a mirrored center inverts smoothly. Undo restores the previous configuration. Nothing is assigned while the model is still settling. |
| Edit charge (planned) | Use the docked inspector's explicit supported-state controls, with preview and Undo. | Show net charge; never silently assign it to permit a join. Charge editing is a construction action, not simulated electron transfer. Constraint/coverage failures leave identity unchanged. |
| Change bond | Dock a model on the cradle and pinch a bond to cycle single → double → triple → single, skipping orders either atom has no room for (CHEM07). Ionic links (cation to anion, CHEM08/CHEM11) have no bond order and do not change. Separating them keeps each ion's charge. | Bond targets become usable immediately on docking and deactivate on undocking. Moving or turning the cradle carries its docked model and cancels an unfinished bond gesture. Double and triple bonds draw as two or three parallel sticks. Ionic links draw as dotted lines. Undo restores the previous order. |
| Detach | Hold one atom, pinch a different atom with the other hand and pull; a unique bridge between the grasped atoms identifies the cut. Cradle dock-and-pull remains available. | The exact connector turns red and gently pulses beyond the pull threshold (6 cm); retreat cancels. Release the pulling hand to confirm. Pulled past 12 cm, the bond breaks at once while still held, and each hand keeps its piece. Releasing the anchor hand cancels. Cyclic/ambiguous cuts do not arm. Successful release splits/recoils the connector with a short pop. No force or bond-energy measurement claim. |
| Edit ring | Close: dock the model, tap one atom with a free site (it keeps a ring marker), then tap another free-site atom of the same model; tapping the first again deselects. Remove: pinch and hold a docked bond about 0.6 s, then release. A quick pinch still changes the order; releasing between the two does nothing. | Closing uses the join validator and plays the forming beat; the model then relaxes as one ring. Holding turns exactly that bond red and pulsing before release removes it, keeping every atom; Undo restores it. One-hand and two-hand pulls never cut a ring bond. |
| Control conditions | Grab/turn large constrained temperature/pressure controls where the profile supports them. | Visible units, setting, affected sample, supported range and apparatus assumptions; reset to reference conditions. |
| Inspect sample | Move or dock lens; pinch the highlighted representative molecule or ionic assembly. | Enlarged copy stays tethered and read-only; return removes the copy. |
| Inspect model | Hold the lens near any workspace or cradle model, named or not. | Through the lens only: lone-pair lobes, polar-bond bars with a bead at the more electronegative end, dotted hydrogen-bond hints to a separate model only where the shown geometry qualifies (H...N/O/F below the van der Waals sum, donor-H...acceptor at least 110°; the card gives the estimated distance and angle). Card: shape per center, est. angles (and ref. angles when recognized), qualitative polarity, attraction types; unknowns say why. Nothing joins, moves or takes a collider. |
| Save/open | Hand menu Save discovery puts a specimen card in the cabinet; select a saved card to preview its models, observation, conditions and sources, then choose Open to restore. | Clear save confirmation; restoring offers to preserve unsaved work, including pose-only changes. |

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
After naming a new lab, choose Tutorial or Sandbox. Sandbox opens for free play with Dr. Mole quiet.
Tutorial takes place in the player's editable workspace and progresses at the player's pace.

| Beat | Player action |
| --- | --- |
| Meet Dr. Mole | Open the hand menu, select Toolkit, choose the periodic table and take it out. |
| Meet the elements | Pull an atom clear of a buildable tile and release. Tap a tile to read its reference card. |
| Make and break a bond | Bring compatible atoms together and release at the connector. Pull a bonded pair apart with two hands or use the cradle with one hand. |
| Build water | Bond two H atoms to one O. Recognition checks the connected model changed by that bond. |
| Tidy the bench | Pull out a spare atom, grab it, drag it into the contextual trash and release. Undo can recover a discarded model. |
| Try the instruments | Hold the Why Lens over a model, place water on the Sample chamber's pad and turn its temperature dial. Dr. Mole invites an experiment and Finish returns to free play. |

A moving marker follows each illustrated gesture. Reduced motion keeps the directional path still and shows
the full caption immediately. Read all reveals a line on demand. Original synthesized voice syllables follow
the caption reveal and have a separate level in Sound. Skip tutorial and Replay tutorial use the hand menu.
Load Lab restores a named tutorial's current step. The older Water tour remains available as optional help.

</first_five_minutes>

<failure_and_comfort>
Brief tracking loss: freeze held-object presentation at its last reliable pose and cancel
uncommitted edits; do not interpret loss as release or impart throw velocity. Longer loss:
return the object to its cradle, retaining committed data. Tune timing through D04.
Tracking restoration cannot commit an old preview. Suspend input on focus loss.

Provide reachable undo, reset, Bring back models, and the lens dock. Automatic recovery works with
the legacy recovery tray stowed. An accessible tray can supply a return location, while an
out-of-reach tray falls back to reachable space near the user. Recovery checks available clearance
and stays stable after a return, including after the user walks away from the original workspace.
Held and docked models stay with their current interaction. Scene denial/no surface offers manual
placement without repeated permission prompts. A degraded passthrough state must not
encourage contact with unseen real furniture.

Use readable symbols plus shape/labels, not color alone. Captions convey necessary audio.
Keep essential targets within comfortable reach and hands in view. When hands are
unsupported or disabled, show a truthful recovery state and offer the supported controller
path. Switching input preserves work and cancels pending gestures. Controller or emulator
input does not satisfy the separate hands-first acceptance gate.
</failure_and_comfort>

<visual_direction>
Village Lab (style option 3): playful low-poly pottery and carved wood tools, warm paper
panels, rounded ceramic buttons and leafy green accents. Dr. Mole (including his speech
bubble and controls) and the existing workbench retain their authored appearance.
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
Audio matches the Village Lab: warm wooden/plucked cues, gentle acoustic music loops that duck
under Dr. Mole's babble voice, and room tone (birdsong in the virtual lab). Music carries no information.
</visual_direction>

<dr_mole_character>
2026-11-08 user direction: the live guide is the authored mole in his hole, with clear lab
goggles and separate physical eyes. A solid, rounded speech bubble above him turns its
front toward the player. It keeps the existing application-owned guidance, experiment
objectives, captions and recovery notices. Caption and text-size preferences enlarge the
bubble instead of reducing the requested type size. Close disperses the bubble into twelve
short-lived faceted cream, mint and lilac smoke puffs; Dr. Mole remains in the scene, with
a Talk control to reopen it. New objectives, requested experiment hints and new recovery
notices reopen the bubble; routine caption polling respects dismissal.

During spoken dialogue, Dr. Mole looks toward the player and loops an authored four-second
phrase with jaw movement, short pauses and a paw gesture. He settles when the line finishes,
the player chooses Read all, or the bubble closes. Silent lab notices and experiment text
leave his mouth at rest. Reduced motion keeps the neutral pose throughout dialogue.

Breathing is interleaved with paw drumming, looking around and an occasional complete
two-flask experiment (pour, small reaction, soot, shake, return to rest). The performance
is cosmetic and never changes lab chemistry. Limited, eased head following yields to the
authored look-around and experiment. Reduced motion holds the neutral pose and dismisses
speech immediately; focus, tracking and recenter interruptions clear transient effects and
return props to rest. The character retains the guide's carry/stow/recovery ownership and
has a static miniature in the Toolkit. Editable source and export provenance live in
`ArtSource/DrMoleCharacter/`; the import builder is
`Assets/DrMole/Editor/DrMoleCharacterAssetBuilder.cs`.
</dr_mole_character>

<chemistry_tool_art>
2026-11-08 user direction: the chemistry toolkit uses Village Lab pottery and wood forms,
chunky beveled edges, broad low-poly planes, cream, leaf green, mint, peach and butter accents.
The authored Dr. Mole guide and digital workbench are excluded from this replacement.
The complete set includes the preserved guide,
construction cradle, Matter Maker, thermal chamber and dial, Why Lens and dock, comparison
stand and reference vials, reaction station, discovery cabinet, recovery tray and
digital workbench. Tools no longer carry grip bars (2026-11-11). Decorative geometry must leave working areas and reading surfaces clear.

Tool art is cosmetic. Existing roots, pick-up volumes, hit targets, sample/docking coordinates, live
temperature pointer rotation and return-to-toolkit ownership remain authoritative. The
thermal vessel, lens stencil and vial contents stay live; element category colors, molecule
geometry, chemical labels and measurements are not replaced by decorative representations.
The MR digital fallback uses its original surface and legs. The physical-table mode hides both.
The lens's docked pose clears its support surface and is the center of its redock radius.
The periodic table leans back 3 degrees from vertical and faces the user from its default
slot beside the cradle. Each tile is 29.5 mm square, with 4.5 mm of open space to the next tile.
Each tile shows its atomic number, symbol and full localized name. A pinch at the clear upper
edge lifts the freestanding grid. The family legend sits above the transition metals. Its sharper
corners and 11.5 mm clearance from adjacent elements distinguish the controls. Press a family,
Metals or Nonmetals to keep matching tiles in color. Press it again to restore all families.
Metalloids have their own key.
Search sits to the left of the two detached rows and matches the displayed language's element names,
English names, symbols and atomic numbers. The toolbox inventory uses six dedicated cartoony
3D instrument symbols in a three-by-two grid with persistent names. The inventory symbols have
chunky proportions, dark-brown silhouette edges, broad colored faces and small cream
highlights so they remain recognizable at menu scale. They illustrate each tool's purpose;
they do not display live samples or chemical evidence. Dedicated invisible poke/ray targets provide
selection; cosmetic meshes never duplicate tool logic. A shared action tray below the
cream panel shows the selected instrument's description and operates on that instrument.
The existing icon catalog and the guide and workbench assets remain the source assets for
their respective presentation.

Inventory icon sources and exports are separate from the functional tool art:
`ArtSource/ToolboxIcons/`, `tools/art/toolbox_icons.py`, and
`Assets/DrMole/Art/ToolboxIcons/`. `ToolboxIconAssetBuilder` imports the nine cosmetic
prefabs and their own palette into `Resources/ToolboxIconAssets.asset`. Only the toolbox
uses this catalog; the lab's existing tools retain their geometry, controls and state.

Editable Blender sources: `ArtSource/ChemistryTools/`; generator:
`tools/art/chemistry_tools.py`. FBX models, shared URP materials and cosmetic prefabs:
`Assets/DrMole/Art/ChemistryTools/`. `Resources/ChemistryToolAssets.asset` includes sixteen
models in both players: the original Guide, Workbench and Grip remain, while VillageGrip
serves the other tools. Separate VillageTool materials avoid recoloring protected furniture. Unity's builder validates source units, axes, bounds, triangle
budgets and absence of behavior/collider components before saving prefabs. Headset checks
for target alignment, stereo/readability and frame time remain part of T11/T7.
</chemistry_tool_art>

<bubble_menu_art>
2026-11-05 user direction: the palm menu becomes a circle of bubbles above the palm;
contextual trash appears in front of the user while moving a tool or molecule. Each bubble
contains a small original Village Lab 3D sculpture (selected 2026-11-08): pottery, carved
wood, chunky softened corners and matte cream, leaf green, mint, peach and butter accents.
Icons include a cottage, lunchbox toolkit, carved arrows, cozy book, sculpted mittens,
corked vials and a hollow peach bin. Each symbol must remain recognizable at its menu size.
The shell follows the supplied soap-bubble references: a mostly clear center, broken pastel
cyan/pink/yellow reflection ribbons and curved white highlights. Its smooth surface has a
very slight, slow distortion (at most 1.2% of radius), rather than staying perfectly spherical.
Hover enlarges both shell and sculpture slightly, adds a teal glow and gentle pulse, and
plays the sculpture's action (Home opens its door). A tooltip appears only after more than
two seconds of continuous hover. Selection pops the bubble with a short sound.

Trash contains a slowly turning/bobbing, hollow lidded can. A valid held item in range opens
the lid and enlarges/tints the bubble red. Retreat cancels and returns to idle without deleting
anything. A confirmed disposal shrinks a visual copy into the can with a swoosh, closes the
lid, then pops the shell. Tracking loss, focus loss and cancelled selection cannot confirm
disposal. Tools must use their existing return/stow ownership; molecule removal must remain
an explicit application/domain command. Cosmetic animation never authorizes a deletion.

The initial model/animation asset stage provided 20 authored icon concepts covering the
existing 22 conditional menu actions plus trash, with on/off pairs sharing geometry. Source,
clip map and regeneration instructions: `ArtSource/BubbleMenu/README.md`. Unity prefabs and
an isolated art-review scene: `Assets/DrMole/Art/BubbleMenu/`. The live `HandMenu` now uses
65 mm action bubbles on a 115 mm-radius ring above the menu hand, with at most eight actions per
page and separate 50 mm previous/next controls. Back-of-hand/controller opening and the
guide's Menu fallback remain. Actions execute after the selection pop; closing, focus loss,
pause or tracking loss cancels a pending selection. Tooltips require more than 0.5 continuous
seconds of hover. Conditional visibility is rechecked before an action executes.

Contextual trash stays fixed in front of the user for each grab, adjusted for handedness,
seated mode and short reach. The held atom or the tool's grab point must move at least 4 cm and enter
the target's 55 mm ready radius; the ready state must be displayed before release. Release
rechecks position, owner, tracking and space revision; molecule removal also rechecks the
captured workspace revision. Merely entering the target does not delete anything. Tool
disposal returns the existing instance and companions to the Toolkit. Molecular disposal
removes one complete connected component through `GraphCommand.RemoveModel`, and Undo
restores its identity. The suction effect uses a non-interactive render copy after a successful
commit. Reduced motion retains static hover/ready cues and suppresses continuous
motion, including freezing the current soap-film deformation without a shape jump; audio
respects the user's volume. Physical reach, two-eye rendering and interaction comfort still
require device testing; Editor evidence is not headset verification.
</bubble_menu_art>

<complete_journey>
The start screen offers New Lab, Load Lab and Settings. New Lab confirms replacement when a saved lab
exists, opens the name keyboard and offers Tutorial and Sandbox. Load Lab shows the saved name and time.
Name labels default on for new preferences, retain saved choices, and float name/formula above recognized models or symbol/name above a lone atom. Recognized structures show their compound name (water uses “Dihydrogen Oxide · H2O”). Unrecognized structures show only their formula; no “Building” placeholder or guessed compound name. Turning name labels off hides structure labels; only standalone atoms fall back to a symbol. Palm menu Main menu saves the lab and returns here.

First launch: introduce Dr. Mole, establish readable text/captions and comfortable reach,
choose MR or VR, explain only the permissions needed for that mode, then enter the replayable
interaction onboarding inside the sandbox, with Skip immediately available. Do not front-load
a wall of settings or permission prompts.

Both choices give access to the tools from entry onward. Tooltips, lab status and explicitly requested
experiment objectives are available in Sandbox. The guided lesson library is a later version (FEATURES F10).

Implemented experiment library (F10 first slice, 2026-10-27; retained, no further work, not release scope): hand menu Experiments opens a movable
panel with one card per experiment, ten as of F11 (title, question, Start/Replay, and a status line: Done with a round marker, In progress,
Challenge, or "Suggested after" a prerequisite). Every card starts; nothing is locked. Starting from the
introduction skips the rest of it and keeps the lab as it is. The guide panel shows the title, step count and
current objective; hand menu Hint reveals three levels of help one at a time, reset for each objective. The
Here marker and the Toolkit follow the objective (Build: periodic table and cradle; Sample: the combined
Sample chamber; Compare: comparison stand; Lens: chamber and lens; Save: cabinet, pointing at
the menu hand for a few seconds, never while it holds something). Completion shows the sourced explanation and saves progress, or says it could not. Hand menu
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

Return visit: resume the saved sandbox or start fresh; preserve settings and discoveries.
The cabinet pages/searches the complete collection beyond its six visible cards. Rename,
delete, replacement and incompatible-save states explain the outcome before destructive actions.
Help, pause, mode switch and settings remain reachable with either hand or controllers.
</complete_journey>

<chemistry_feedback>
Target CHEM11: distinguish a known compound name from an estimated shape or sourced fact.
Keep one compact name/formula label per structure; detailed model status, open-site/lone-pair
overlays, measured references and estimated angles appear on request in inspection. Avoid
persistent diagnostic text over every atom. A missing name or property never stops building.
Approximate geometry uses a readable qualifier; an unsupported parameter says what is missing,
not "unstable". No guessed compound names or fake numerical confidence scores.

Settling is restrained and anchor-preserving; reduced motion shortens/removes cosmetic bounce
without disabling chemistry or feedback. Joining, cutting, order/charge/stereo edits and Undo
recalculate the appropriate geometry; plain movement and scale do not alter identity. Red
connector strain remains a detach affordance, not a temperature, energy or stability indicator.
The optional attraction overlay is visually distinct from editable covalent connectors, never
steals the user's grip, and never auto-joins nearby models. Save accepts unnamed/unfinished work.

F19 electron view (Settings > Electrons, hand menu Electrons on/off; off by default): atom spheres
shrink toward nuclei, shared and lone-pair clouds appear with drifting electron dots, and a join
preview lights the electrons the bond would use. Committed edits fly the moved electrons (about
0.6 s) into their new groups. Reduced motion stops the drift and skips the flight. Grab colliders
keep full size, so interaction is unchanged.
</chemistry_feedback>

<polish_acceptance>
Use finished authored assets with consistent scale, materials, visual hierarchy and animation.
Dr. Mole has readable attention, demonstration, success and recovery behaviors. Audio/voice,
captions and visual feedback agree with the actual action; transitions never hide a failure.
Glass, transparency, particles, lens layers, text and hand overlap must work in both eyes
against bright/dark passthrough and the VR environment. Assess at headset resolution and reach.

Settings include handedness, seated/standing reach and height, text size (Normal/Large/Largest)
and caption size, reduced motion, hint level, separate voice/effects/ambience/music volumes and the
interface language (English or Simplified Chinese, F20). Language and text size lead the main
Settings page; the language is also a start-screen button named in both languages so either
reader finds it.
Preserve them across launches.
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
