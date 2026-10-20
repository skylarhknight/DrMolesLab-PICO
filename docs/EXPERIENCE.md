# Experience and hand interaction

<summary>
Use a small, reachable bench and a consistent take/join/place/turn/inspect vocabulary.
The introductory payoff is seeing intact water molecules through a phase change.
Essential actions must not depend on long-press, eye tracking, controller input, or a
vendor-specific gesture. Preserve the same interaction vocabulary on PICO and Quest.
</summary>

<layout>
Foreground: active element rack and construction cradle. Center: model/workspace.
Side within easy reach: sample chamber and dockable lens. Back: compact reference table
and discovery shelf. Mirror the arrangement for handedness; allow bench height/orientation
adjustment. Page reference content rather than surrounding the user with targets.

Use detected bounds only when available; keep targets comfortably sized. Manual placement
is a first-class path, not an error screen. With passthrough active, keep targets above the
physical surface. Avoid forced locomotion. Do not substitute a fake camera background when
passthrough is unavailable: pause tabletop interaction and explain recovery. Any future VR
mode requires explicit scope approval and its own safety design; it is not implicit parity.
</layout>

<interaction_contract>

| Intent | Action and commitment | Feedback/recovery |
| --- | --- | --- |
| Take atom | Grab raised atom and pull from tile; dispense once per completed take. | Socket replenishes; cancel returns the preview without duplicating atoms. |
| Inspect element | Poke tile face, separate from raised atom target. | Small local card; poke again to close. |
| Join | Bring valid connection sites together; release to commit the preview. | Magnetism plus ghost bond; no bonding from incidental contact. |
| Move | One-hand grab moves the connected model as a unit. | Topology never changes from movement alone. |
| Detach | Dock-and-pull baseline. Optional two-hand separation only when one bond is unambiguously targeted. | Preview highlights the exact bond; retreat cancels. No force measurement claim. |
| Control temperature | Grab/turn a large constrained dial. | Visible setting, affected sample, and supported range. |
| Inspect sample | Move or dock lens; pinch highlighted representative molecule. | Enlarged copy stays tethered and read-only; return removes the copy. |
| Save/open | Place specimen card in cabinet; take saved card to restore. | Clear save confirmation; restoring offers to preserve unsaved work. |

</interaction_contract>

<state_rules>
Per interaction: Idle → Hover → Selected → Preview → Commit or Cancel. Preview does not
mutate chemistry. Movement and topology edits are separate intents. Only one topology
preview may commit per workspace revision; stale previews refresh.

No two-hand resize gesture: it conflicts with detachment. No essential hidden dwell,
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
unsupported or disabled, show a truthful recovery/unsupported state; controller or emulator
input does not satisfy the hands-first acceptance gate.
</failure_and_comfort>

<visual_direction>
Miniature cabinet-of-curiosities lab: restrained enamel, glass, warm trim, clean molecules.
Distinguish element symbols, editable models, real-material representations, and lens views.
Dr. Mole points and demonstrates instead of lecturing. Short settling sounds and local
animation mark successful actions; effects never obscure a target or imply hand haptics.
</visual_direction>
