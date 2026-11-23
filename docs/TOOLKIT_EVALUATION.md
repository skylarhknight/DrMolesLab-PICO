# Toolkit evaluation

November 12, 2026 · Working tree at `99fdfa3`, including the local periodic-table, tutorial and character changes.

Implementation follow-up, November 17: the six-instrument redesign and the reliability/scientific corrections were authorized and implemented. The original findings below remain the assessment record; current verification and device limitations are recorded in [STATUS](STATUS.md). [Interaction contract](EXPERIENCE.md) · [Saved-lab compatibility](CONTRACTS.md)

**Give the toolbox six instruments.** Keep the Periodic Table, Construction Cradle and Why Lens within easy reach. Put the Matter Maker pad on the Thermal Chamber. Offer the Comparison Stand and Reaction Station when the player wants to try an experiment. Give Dr. Mole, the Discovery Cabinet and recovery their own entry points for help, saved work and getting a model back.

Several tools already give a player a good reason to reach for them. A single hand can take a molecule apart. Two models with the same atoms can yield a liquid and a gas. Lowering the pressure can boil warm water, and restoring it brings the liquid back. The most urgent problems occur when following one of these ideas changes the wrong object, makes a control stop responding, or gives a misleading answer. Reproducing those failures took priority over judging the housings. [Product scope](FEATURES.md) · [Observed Editor results](../artifacts/toolkit-audit-2026-11-12/observations.txt)

## What earns a place in the toolbox

The inventory has ten selectable items. The workbench, electron view, contextual trash and experiment library have separate entry points. The lens dock and inspection copy, chamber dials, comparison vials and specimen cards are parts of their respective tools. Current product requirements include the capabilities of all ten items. The changes below are product proposals. Saved labs, existing discoveries, one-handed workflows, optional tours and access to recovery would need to survive any change to the inventory. [Runtime inventory](../Assets/DrMole/App/LabBootstrap.cs) · [Interaction specification](EXPERIENCE.md)

### 1. Periodic Table — keep as the starting point

All 118 tiles can be inspected and dispensed. The family filters, bilingual labels, search, sourced reference cards and choice of atom or ion all serve the same activity. The strongest moment is finding an element and immediately having it in hand. There is a hitch at the next step. A pull creates the workspace atom on release, so dragging directly from the tile to a bond site requires a second grab to join. The current search also indexes the English name, symbol and number. Its on-screen keyboard cannot enter Chinese element names. [Table and dispenser](../Assets/DrMole/Presentation/PeriodicTable.cs) · [Search](../Assets/DrMole/Application/ElementSearch.cs) · [On-screen keyboard](../Assets/DrMole/Presentation/PokeKeyboard.cs)

**Repair the ion card first.** Selecting chloride correctly set the dispenser charge to −1, but the card still said 17 electrons and drew neutral chlorine’s 2, 8, 7 shells. Label the neutral reference explicitly and show the selected ion’s electron count. Then observe whether beginners release and re-grab naturally or try to join directly. A player should be able to find chlorine, explain the difference between Cl and Cl⁻, and take the intended species. [Element panel](../Assets/DrMole/Presentation/ElementPanel.cs) · [Chloride observation](../artifacts/toolkit-audit-2026-11-12/observations.txt)

### 2. Construction Cradle — keep and repair

Docking frees one hand for pulling atoms apart. The cradle also supports bond-order changes, ring edits and specified stereochemistry. Its inventory description only mentions pulling atoms off. Worse, a freshly docked oxygen pair had **zero selectable bond targets**. An unrelated graph edit created one, and undocking left it active. Moving the cradle 35 cm moved the docked model 0 cm. Existing tests can call the bond handler directly and succeed even when the physical target is missing. [Docking and bond targets](../Assets/DrMole/Presentation/WorkspacePresenter.cs) · [Existing interaction tests](../Assets/DrMole/Tests/PlayMode/LabToolkitTests.cs)

Make the cradle show what the player can do to the docked model. On first placement, the player should be able to pinch the visible bond, change its order, move the cradle with the model, then pull off an atom and undo with one hand. Undocking should release the model and retire the cradle-only controls.

### 3. Matter Maker — merge the pad into the Thermal Chamber

The pad has a valuable job. Resting a recognized model for 0.75 seconds produces a separate material sample and leaves the construction editable. The player gets a chime and a message at the pad, while the specimen appears in a separately deployed chamber. For all 35 fixed-condition profiles, success bypasses the hint that tells the player where to find the chamber. Incomplete models update the pad’s hover text, which is easy to miss while building. [Maker and sample handoff](../Assets/DrMole/Presentation/ChemistryStations.cs) · [Tool wiring](../Assets/DrMole/App/LabBootstrap.cs)

In PlayMode, a water model stayed within 1 mm of the pad while a carbon atom was added elsewhere. The Maker replaced the 70 °C specimen with a new 25 °C specimen and removed the previous sample. Give the pad a visible ready/made/needs-work indication and put its output vessel beside it. Repeating this experiment should preserve the specimen and its conditions until the player intentionally makes a replacement. Keep the explanation that sampling is a model-to-material illustration. [Sample replacement observation](../artifacts/toolkit-audit-2026-11-12/observations.txt)

### 4. Thermal Chamber — keep as the combined sample instrument

At 70 °C, reducing water pressure to 30 kPa produces vapor in the authored model. Resetting to one atmosphere returns it to liquid. This gives players a reversible experiment with a visible result and a question worth asking. Of 44 catalog samples, nine support a temperature range, 35 have a single reference condition and water alone has variable pressure. The prominent knob and generic heat/cool description promise more control than most samples provide. Identify supported controls as soon as the model reaches the pad. [Authored profiles](../Assets/DrMole/Content/Resources/DrMoleContent/lab-content.json) · [Water pressure test](../Assets/DrMole/Tests/PlayMode/LabToolkitTests.cs)

The dial also breaks the player’s expectation of cause and effect. In one continuous clockwise simulated grab, water reached 91.35 °C at 179° and jumped to 10 °C at 181°. Correct the angle tracking and test heating through boiling and cooling back in one sweep each. Give ionic solids appropriate representations and language. The chamber described solid NaCl as packed molecules immediately after the Maker correctly identified ions in a lattice. [Dial and chamber readout](../Assets/DrMole/Presentation/ChemistryStations.cs) · [Recorded temperatures and salt labels](../artifacts/toolkit-audit-2026-11-12/observations.txt)

### 5. Why Lens — keep as a handheld instrument

It rewards a distinctly XR action. Move a magnifier over an unnamed build to inspect its shape, lone pairs and qualitative polarity, or look into the chamber and pluck an enlarged read-only copy. The return tether and dock give that copy a clear destination. The loaded chamber takes priority within 30 cm, even when a model is closer to the lens. Highlight the chosen target and lead with one observation, with the detailed evidence available on demand. [Target selection and plucking](../Assets/DrMole/Presentation/WhyLens.cs)

Two explanations need correction. Moving the inspected methanol molecule increased the distance from the donor hydrogen to the neighboring oxygen from 1.9 Å to 5.9 Å, but the inspector continued to report the old 1.9 Å contact until the target was reacquired. The NaCl copy called itself a representative molecule and labeled its authored illustration as measured geometry. Test moving and rotating either molecule while watching the hint, and check ionic terminology and provenance across the Maker, chamber and copy. Seven catalog entries use illustrative ionic layouts. [Lens inspector](../Assets/DrMole/Presentation/LensInspector.cs) · [Copy and live-hint observations](../artifacts/toolkit-audit-2026-11-12/observations.txt)

### 6. Comparison Stand — keep as an optional experiment after protecting originals

The ethanol and dimethyl ether pair makes a strong first comparison. Both have formula C₂H₆O, yet their independent reference samples show liquid and gas at the same conditions. The stand also accepts catalog pairs, includes cis/trans-but-2-ene, and can mirror a workspace model with a specified stereocenter. Seven small controls operate the two selectors, loading, isomers and mirroring. Previewing a new choice changes its label while the old specimen is still on display. Make the selected pair and displayed pair easy to distinguish. [Stand and vials](../Assets/DrMole/Presentation/ComparisonStand.cs)

**Protect the player’s original before offering Mirror.** After mirroring a player-owned five-atom model and pressing Load, zero of its original atom IDs remained. That one Load advanced the graph four revisions. In a second check, removing a hydrogen from ethanol changed the two formulas to C₂H₅O and C₂H₆O. The visible label still said “Structural isomers.” Track which objects the stand created, update the live model relationship on edit or restore, and keep the previously sampled vials as labeled snapshots. A player should be able to compare two of their own builds and leave with both originals. [Comparison observations](../artifacts/toolkit-audit-2026-11-12/observations.txt)

### 7. Reaction Station — keep as an optional experiment and rework the tray

Four authored demonstrations cover water formation, ammonia synthesis, methane combustion and neutralization. Each can use built reactants, supply the missing ones, animate the rearrangement, account for atoms and charge, and let the player undo. The current board shows the equation up front. “Load reactants” followed by “React” can complete the activity without requiring the player to notice a single change. Give them time to identify the inputs, follow one atom into a product, or predict what happens when one reactant is missing. Keep the prepared route for players who want it. [Reaction behavior](../Assets/DrMole/Presentation/ReactionStation.cs) · [Reaction accounting](../Assets/DrMole/Application/Reactions.cs)

The tray consumed O₂ whose center was 5 cm beyond its physical front edge and still made two water molecules. Its selection volume also admits held models. Highlight the exact participating objects and require intentional placement. Keep the result visible for inspection and Undo. Use recognizable display formulas alongside the atom ledger, particularly NaOH, HCl and NaCl in the neutralization demonstration. [Tray observation](../artifacts/toolkit-audit-2026-11-12/observations.txt) · [Rendered formula logic](../Assets/DrMole/Domain/Graph.cs)

### 8. Discovery Cabinet — keep the collection and open it from Save and Browse

The cabinet supports sixty discoveries, six physical cards per page, search, rename, confirmed deletion, and restoring models and sample conditions. The shelf can make a discovery feel like something the player has collected. On the current cards, title and date are the only clues before opening. Two unsampled isomers can receive the same formula-based title, and a reaction-only save receives the observation “Models only, no sample.” Stored sample source references could support a much more informative card. Give each card a model preview, observation and conditions the player can inspect before restoring it. [Cabinet and cards](../Assets/DrMole/Presentation/DiscoveryCabinet.cs) · [Collection storage](../Assets/DrMole/Application/Discovery.cs)

Protect pose-only changes as well as chemistry edits. Saving, moving the model 15 cm and reopening the card returned it to the saved pose without showing the unsaved-work prompt. Verify Cancel preserves an arrangement, and a returning player can pick out and reopen their intended discovery from two similarly named cards. Keep the physical shelf available through the collection action. [Restore observation](../artifacts/toolkit-audit-2026-11-12/observations.txt)

### 9. Recovery Tray — remove the standalone toolbox entry

Recovery already works with the tray put away. Deploying it changes where an unheld, undocked model reappears. It offers no additional action to someone who has lost track of a molecule. The tray cycles through three offsets. When placed 2.2 m from the workspace, a recovered model stayed outside the loss boundary and moved 5–10 cm between successive frames. [Recovery rules](../Assets/DrMole/Presentation/LabContext.cs) · [Recovery observation](../artifacts/toolkit-audit-2026-11-12/observations.txt)

Keep automatic recovery and a reachable “Bring back” action. A tray can appear as the landing place when it is useful. Give one visible return cue, preserve the entire molecule and leave it stable. Test recovering four objects, a seated player, a moved workspace, and a stowed or distant tray.

### 10. Dr. Mole — keep the character and move access to Help

The character demonstrates real gestures in the player’s lab, responds to tutorial progress, and offers captions, Read all, replay, skip and reduced motion. He already appears when a lab starts. Quiet Sandbox deliberately gives the player room to explore. Yet his inventory card invites the player to talk for tips. In a quiet sandbox he was present with an empty caption, an empty status and no visible Talk control. Bringing him out offers little to someone stuck on their next action. [Guide behavior](../Assets/DrMole/Presentation/GuidePanel.cs) · [Speech controls](../Assets/DrMole/Presentation/DrMoleSpeechBubble.cs) · [Guide observation](../artifacts/toolkit-audit-2026-11-12/observations.txt)

Let an explicit “Ask Dr. Mole” action bring him close and demonstrate one relevant action. Keep him quiet until asked in Sandbox and preserve access to the fallback menu, currently parented to him. Check that a player can ask how to break a bond, follow the one-handed demonstration, dismiss him and continue building. His current audio uses synthesized syllables. Captions carry the words. [Menu fallback](../Assets/DrMole/App/LabBootstrap.cs) · [Voice implementation](../Assets/DrMole/Presentation/LabAudio.cs)

## Priority and acceptance

1. **Protect work and correct the science.** Fix Mirror ownership, sample replacement, pose-only restore and reaction input selection. Correct the chloride card, ionic specimen labels and stale lens and comparison readings. These affect whether a player can trust the result of an experiment.
2. **Make the physical actions dependable.** Exercise the first bond pinch after docking, carrying the occupied cradle, a continuous dial turn, and stable recovery. Add assertions for the expected player-visible behavior. Direct calls to an edit or temperature service leave the physical control untested.
3. **Simplify how a player finds the next action.** Keep movable tools, deliberate selection, Bring here, Put away and short reach. The current two-row panel gives equal weight to all ten icons. Its selected label names the tool, while the explanation waits for a half-second hover. Give the six instruments brief action labels, place Compare and React together, and let Help and the collection open directly. Try the change with a fresh player and preserve tool placements in existing saved labs. [Toolbox implementation](../Assets/DrMole/Presentation/Toolkit.cs) · [Inventory capture](../artifacts/toolbox-cartoon-icons/toolkit.png)
4. **Judge engagement on the headsets.** Use the existing PICO gate of four of five first-time players deliberately joining atoms within 90 seconds without coaching. Have them detach, undo, choose a build of their own, save it and reopen it on a return visit. Separately, let them pick an optional instrument. Record whether they can find it, intentionally produce a change, explain what changed, and choose a second experiment without prompting. Repeat the target-specific smoke on Quest. Check seated reach, one hand, controllers, both-eye legibility and reduced motion in MR and VR. [Device and novice gates](BUILD_AND_TEST.md)

## Verification

Unity 6000.3.25f1. The Editor checks exercised the current shared implementation. Diagnostic methods were added only to a temporary copy of the project. They used the real scene and a mix of actual button callbacks, simulated XRI selection, controlled model placement and direct inspection helpers. The copy-label check called the production inspection-copy factory. A completed diagnostic means its preconditions held and it recorded an observation. Several observations reproduce faulty behavior. [Diagnostic methods](../artifacts/toolkit-audit-2026-11-12/observations.patch) · [Recorded observations](../artifacts/toolkit-audit-2026-11-12/observations.txt)

- **Shared EditMode passed.** All 404 existing checks passed. [EditMode XML](../artifacts/tests/toolkit-audit-editmode-1112.xml)
- **Toolkit PlayMode passed.** All 50 existing tests in the lab toolkit fixture passed. Four temporary diagnostics also ran in that invocation. A second run completed all nine distinct diagnostic scenarios. [Toolkit XML](../artifacts/toolkit-audit-2026-11-12/toolkit-playmode.xml) · [Diagnostic XML](../artifacts/toolkit-audit-2026-11-12/observations.xml)
- **Associated controls passed.** All 30 existing toolbox UI, hand-menu, tooltip and molecule-feedback PlayMode checks passed. [Controls XML](../artifacts/toolkit-audit-2026-11-12/controls.xml)
- **PICO and Quest builds were not run for this assessment.** It introduced no application changes. Historical development packages are recorded separately in [STATUS](STATUS.md).
- **PICO physical device, Quest physical device and novice playtests were not run.** ADB listed zero connected devices. Stereo legibility, real hand tracking, comfort and whether people voluntarily return to a tool remain open.

Successful test and device-list commands used for this review included the following. The path under `/private/tmp` was the isolated project copy.

```sh
unity test . --mode EditMode --filter DrMole --output artifacts/tests/toolkit-audit-editmode-1112.xml --format json
unity test /private/tmp/drmole-toolkit-audit-OtO0BC --mode PlayMode --filter DrMole.Tests.LabToolkitTests --output /private/tmp/drmole-toolkit-audit-OtO0BC/play.xml --format json
unity test /private/tmp/drmole-toolkit-audit-OtO0BC --mode PlayMode --filter ToolkitAudit --output /private/tmp/drmole-toolkit-audit-OtO0BC/probes.xml --format json
unity test /private/tmp/drmole-toolkit-audit-OtO0BC --mode PlayMode --filter 'VillageLabStyleTests|BubbleMenuInteractionTests|TooltipDwellTests|MoleculeFeedbackTests' --output /private/tmp/drmole-toolkit-audit-OtO0BC/controls.xml --format json
adb devices -l
```
