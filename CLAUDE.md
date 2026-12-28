# SCP Research Facility

Unity 6 (URP) game. This file records the design decisions; follow them when adding or changing anything.

## The game

An incremental game about running experiments on SCP entities.

- You start with **one SCP, one experiment and one tool** (SCP-939, the thermal protocol and one temperature lever).
- A **skill/upgrade tree** unlocks more tools inside an experiment first; each of its keystones then clears **a new SCP and a new experiment together**.
- **Mix and match:** any cleared SCP can be run in any cleared experiment, so the four subjects and four protocols make 16 pairings. Each pairing plays differently because the subject reacts in its own way to what the chamber does.
- Running experiments earns the **knowledge** that pays for the tree, every second that one runs. It is the only currency.

## How it should feel

- **The camera is Observation Duty:** you watch the test chamber through a low-resolution, static security camera feed.
- **The control room is Iron Lung:** a physical desk of levers, buttons, sliders, knobs, toggles, gauges and sensors, with CRT monitors.
- **You are a scientist running the experiment by hand.** Controls should feel weighty and tactile: you grab, push, pull, turn and press them, and the chamber reacts.
- **The room itself is Five Nights at Freddy's**, above all FNaF 3: one person stuck in one lit room, glass on dark halls, and the fear of what is out there (see "The control rooms").
- **Balance the monitor and the desk.** The experiment must be easy to see, so the monitor is large (the user asked twice for it to be bigger). The controls used all the time are in reach; a few are deliberately not.
- **Make the interface three-dimensional and immersive.** Avoid flat panels.
- **Look:** dark, grimy, industrial; green-on-black terminal text.

## UI rule

- Experiment controls are **world-space 3D objects** on the desk. Never replace them with screen-space widgets.
- Flat UI is only for **screens** (the CRT terminal, monitors) and **reports**, and for the ending that takes the whole screen when containment is lost, with the incident's file after it.
- Each manipulation can become a **minigame** worked through the physical controls (asked for the thermal room first).

### Tutorial messages

Asked for: a clean screen. **What explains the game is a soft tutorial**: hidden until it is asked for, and it can be switched off for good.

- **One line on the screen, `[H] SHOW TUTORIAL`**, and H opens the panel with the keys, the room's station, what a new emotion is worth and how to end the run (`TutorialHud`). Nothing else explains keys on the screen.
- **No instructions on things in the room** (the user's correction, at a card on the station's plate that told how to work it): a plate has names and marks. How a thing is worked goes in the H panel and in the terminal's log. **The papers are the exception the user asked for**: the two sheets on the clipboard and the notice beside the station (see "Papers in the control room").
- **How a control is worked** (`[WHEEL, OR RIGHT BUTTON + MOUSE]`) stands beside its name only while the tutorial is on. What the operator has to know at that moment always shows: the control's name and value, STEP CLOSER, and what a failed control needs.
- TUTORIAL MESSAGES in the settings, off, hides the H line, the panel and the bracketed text (see "Settings").
- The one place where things are explained unasked is **the guided training** (below), which is a run of its own.
- To silence the game for a scene set `GameSettings.Hush`, never `AudioListener.volume`, which is the player's.

### The guided training

Asked for: a "fully working tutorial, that guide you step by step (theres popup indicate what you should do, wait until you perform the action and them proceed to the next step)", from starting an experiment, levers, buttons and profiles to anomalies, agitation, emotions and how to earn well. **It is a real run in the thermal room with SCP-939, where somebody says one thing at a time and waits until it is done** (`Scripts/Experiments/Training`).

- **When it comes:** a new player's first order opens as one (`TrainingRun.Due`: no run on file, never been through or left, TUTORIAL MESSAGES on). Whoever leaves it goes on to the run they ordered. After that it is the TRAINING note on the case board (T), for good.
- **It is a rehearsal:** it runs on an empty record (`ResearchProgress.Rehearse`), so everybody has the same desk, and nothing that happens in it is filed. The first one gone through to its end pays 220, enough for a first upgrade.
- **Nothing in it can go wrong for good:** the power holds, containment doesn't break, an anomaly grows to 60 % and waits, and no fault, visit or interference comes by itself. A new thing that happens by itself in a run has to ask `TrainingRun.On`.
- **23 steps in six chapters** (`TrainingGuide`): the control room, the experiment, the subject, knowledge, when it goes wrong, on your own. `Measure` goes by the steps' numbers: look at it when one is added.
- **A step is over when it has been done, never by a click on OK.** Only what is there to be read goes on with Enter. One that would be over by itself stays for as long as its text takes to read (`ReadBy`).
- **What is asked for is worked out anew every frame** from the room as it is: whoever stops the experiment, picks another profile or drifts off the target is told how to put that right, and then the step goes on. There is no state in which nothing useful is asked for. After 40 s a step can be skipped (Backspace).
- **The popup** (`TrainingCard`) is along the bottom, clear of the picture and of the open folder: at most three lines that say why, and one that says what to do, with the key in amber and a fill that shows how far along it is. Amber edge: something has to be put right. Red: danger.
- **The marker** (`TrainingMarker`) puts amber brackets on the control, or on the line of the monitor, that is meant; arrows round the middle of the view point to it when it is out of sight. **It never turns the view.**
- **It teaches the station's light, not the answer**: it says which way the light runs, and only after a pull.
- After a change, play all of it with something that does only what the card asks, and with somebody who does the opposite.

### Settings

Asked for with a list of what games have (display, upscaling, textures, shadows, post-processing, sync) and "research the basics: audio, graphics, localization, key-bind". **One screen, `SettingsScreen`, in two places**: on the main menu's television and on a paused run (O). Six pages: GAME (tutorial, captions, crosshair, and comfort: shake, flashing, menu camera), DISPLAY, GRAPHICS, AUDIO, CONTROLS, LANGUAGE.

- **Only what really does something is listed.** There is no DLSS, frame generation, ray tracing, volumetric fog, depth of field or draw distance here, so there is no row for them. A setting that a room can't do without says so (shadows are never off: sometimes the shadow is all there is to see).
- **Everything acts at once and can be taken back:** R resets the page, and a display mode goes back by itself in 12 s if nobody says that it is all right. Each row has one line that says what it costs or changes.
- `GameSettings` lists every setting as a `Pref` (kept in `PlayerPrefs` under `settings.*`); a new one is a `Pref` there, a row in `SettingsScreen` and whoever carries it out: `GraphicsQuality` (the URP asset, the presets, `Resources/PlayerLook` for the lens; it puts the project's own asset back when the game stops), `AudioBuses` (`Resources/GameMixer`).
- **The CCTV feed is the same at every quality.** It is part of the game, not of the graphics.
- **Every sound goes through a bus** (`AudioBuses.Route`: ambience, effects, voices, interface). Give a new `AudioSource` its bus.
- **Keys are read through `GameKeys`**, never straight from the keyboard, or they can't be changed: two places for each, a key that is taken changes places with the other. The menus' own keys (Esc, Enter, arrows, numbers) are fixed.
- **Lights that flicker and pictures that tear ask `GameSettings.CalmLights`**, whatever shakes the view goes through `SetShake`.
- **Languages** run on **Unity's Localization package** (the user's choice over the CSV reader that was here): English, Brazilian Portuguese, Spanish, French, German, Italian, for **everything the player reads**: menus, reports, SCP files, terminals and their logs, what is printed on the controls, the research grid, the endings' captions and files. Until the player picks one it is their system's. What is spoken stays English, with captions; so does the O5 Override (F1), which is for us.
  - **The tables are the source**, in `Localization/Tables`, edited in Window → Asset Management → Localization Tables. In **Interface**, **Control Room**, **Research Grid** and **Endings** the English text in the code is the key, so a text that is changed there has to be changed here too, and one text is in one of them only; `Loc` looks through all four. **SCP Files** (`939/cover`, `106/log.thermal`…) and **SCP File Art** (the stamps) have keys of their own.
  - `Loc` is the way to them: `Loc.T`, `Loc.F` for a text with something in it, `Loc.Sign` for one that is written once (`LocalizedLabel` and `LocalizedPicture` on things in the menu's room). Whatever writes a text once writes it again on `Loc.Changed`. A text that counts is one Smart String (`{0:plural:{} session|{} sessions}`), never two texts.
  - **In a control room**, code goes on writing English: `TerminalScreen.Log` and `Alert`, a control's name and `AnomalyInfo` are given the English key and translated where they are shown (`Loc.Parts` for a name made of several, `CONTAINMENT LOST: MANY VOICES`). `PrintedLetters` rewrites what is printed on desks, stations and walls as the room starts, smaller if it is longer. Log lines stay in the language they were written in.
  - **A word that needs to be shorter or different where there is little room** has a second entry with ` (DESK)` after the key (`END RUN (DESK)`), asked for with `Loc.Desk`. The mark is only in the key, never in a text, the English one included.
  - **After any change run Tools → Localization → Check Translations**: gaps, lost `{0}`s, plurals that aren't Smart, a file's bars, letters that a font lacks, stamps. A new letter goes in `SettingsAssetBuilder.Letters`.
  - A new language: a line at the end of `Loc.Languages` (and `Count`), then Tools → Localization → Make Missing Tables (`Editor/LocalizationBuilder.cs`), which makes its locale and tables.
  - German and French run longest. Give a label room or let it shrink (`Say`, `Fit`, `FacilityUi.MayShrink`), keep a research node's name under about 22 letters, and measure instead of looking. In Play Mode, `AgentScripts/loc/FilesFit.cs` goes through every SCP file in every language, `SubjectFit.cs` through the subject's sheet of the room that is open, `RoomFit.cs` through the four rooms' terminals and printed letters, `GridFit.cs` through every node of the grid and the endings, `EndingFit.cs` through the endings alone (it touches no progress).
- `Editor/SettingsAssetBuilder.cs` makes the mixer, the lens profile and the fonts' accented letters (with the main menu).

## The main menu

Asked for with a picture of a horror game's menu (an old television, a dark room beside it) and one of an investigation board: play, settings, credits and quit alone on the first screen, everything of the game itself in a second place with more context, and "camera movement between the menus ... to avoid too much camera movement and avoid some sickness". **It is one real room, and each kind of menu is a thing in it:**

| Place | What it is | What is there |
|---|---|---|
| Title | An old television on a desk; beside it specimens under a lamp and a window on a hall with somebody at its end | PLAY, SETTINGS, CREDITS, QUIT GAME |
| Screen | The same television, right in front of it | Settings, credits |
| Board | A cork board: photographs of the subjects, protocol cards, the still of the pairing, the case sheet, the cross-test record, a work order | Choosing and beginning an experiment |
| Upgrades | A mainframe's monitor | The research grid |
| Files | The desk under the board | The SCP file |

- **The camera only moves from one context to another**, about a second, eased, and never turns by itself within one: no sway, no parallax. MENU CAMERA: CUT in the settings makes every move a short fade.
- **Everything works by mouse and by keys**, with one line of keys at the bottom right.
- **A screen on glass** is a `WorldScreen`: a canvas far below the room, filmed for the tube, and the pointer is found through the curved glass. Things on the board are `BoardItem`s: they lift under the pointer, what isn't cleared lies face down with bars and a stamp, and a click on it says what clears it.
- **The board is the experiment scheduler**: pick a cleared subject, then a cleared protocol (1–4), Enter to begin; red wool ties the two to the still. The **cross-test record** shows the sessions on file for every pairing, and how much of each SCP file is open. All that the first run of a new pairing gathers counts double ("NEW PAIRING"), which is the reason to mix; the run report names the protocol and the bonus. A run goes back to the board or to the grid, not to the title. Four notes at the bottom: TRAINING (with START HERE in red until it has been seen), research grid, SCP files, back.
- `MainMenu` is the director, the places and screens are in `Scripts/Menu`, the room is modelled by `Editor/MenuRoomBuilder.cs` (`MainMenuBuilder` takes the 16 stills, builds the file's theme and the scene).
- **The credits roll** (`CreditsScreen`) names every source with a licence that asks for it: when one is added to a credits file, add it there too.

## Control lights and faults

Asked for with photos of an RGB keyboard, a RØDE Streamer X and ring-lit push buttons: **no lamps floating over the desk; the controls themselves glow** and throw a little of their light on the panel round them. The light always says what state the control is in.

- **Every control has a `ControlGlow`**: a lit part that belongs to it (a ring round a button, knob or lever, the plate under a key and its legend, a bar in a slider's slot, the tip of a toggle) and one colour that is its own.
- **Keys are lit from below, like a backlit keyboard** (the user's correction): the light comes out from under the cap on every side, up the inside of the frame and the sides of the keys next to it, and through the letters. None of it lands on the desk past the frame.
- **No control has a point or spot light, not even a hidden one** (they make a bright spot on the desk beside the control). What a lit part throws round it is worked out from that part's own shape and height by `Shaders/Controls/ControlSpill` (`GlowKit.Spill`). Letters on a pale key stay dark until it is fully on, or they are lost in the cap.
- **Only part of a control glows** (the user's correction): keycaps and button caps are plain plastic in their own colour, and the light that a control casts must not light up its own cap.

| State | Look | Means |
|---|---|---|
| Inactive | the lit part is dim | not selected, switched off, or can't be used now |
| Active | bright, whiter in the middle, light on the panel | selected, switched on, or ready to be used |
| Failing | the lit part goes ash grey, cracked, crawling with noise, stuttering | the subject has got into it: it does nothing until it is fixed |

- The lit part of a ring or a slider's bar shows **how far the control is turned up**, and on a door button how much charge the shutter has left.
- **Hover** brightens the control and its own light; it doesn't add another colour.
- A room says what a control's light means with `LitBy(() => signal)` (`GlowSignal`: `Idle`, `Ready`, `On`). When adding a control, give it a glow (`GlowKit`) and a signal, as well as its voice.

**Control faults** (*game addition*, asked for): while an experiment runs, the subject spoils a control (`ControlFaults`).

- The first comes after 20–30 s of running, then one every 28–46 s, sooner when it is agitated. One at a time, two when it is very agitated. An interference also breaks one at stages 2 and 3.
- **Fixed by hand on the control:** hit a button until it lights again (about four hits); work a slider, knob, lever or toggle back and forth. The hover text says which, and shows how far along it is.
- Each fault cuts the data rate to 70 %. The terminal logs it in words that fit the subject (`FaultLines` in its profile), names the control, and a bad contact buzzes where it is.
- **It must stay fair:** the controls that stop a run or protect the operator never fail (END RUN, session lever, arm key, START, STOP, END, VENT, the vent wheel, purge, doors, breaker, countermeasure station). Each room lists the controls that can fail in `Fallible`; COUNTERMEASURE DRILLS make faults rarer.
- F1 → TRIGGER CONTROL FAULT starts one.

## The control rooms

Asked for with a sketch (two crossing corridors behind glass, two doors, lights that can fail, the experiment room far ahead) and with FNaF 1, 2 and 3 as references, FNaF 3 first. Every room keeps these principles:

- **One operator, one room.** The seat and the monitor stand in the same place in each; everything else differs.
- **Glass on the dark.** Beside the monitor are windows on halls that cross outside. The **experiment room is far down one of them**, its frosted window lit by what the experiment is doing (`ChamberWindow`).
- **Keep the sight lines clear:** nothing on the side cabinets in front of the middle bay of a window, no window bar down the middle of the view.
- **Two doors**, each with a shutter on a button beside it, never within reach of the desk. A shutter runs on a charge (about 9 s down, 14 s to recharge), so it can't just stay shut.
- **Lights that fail.** Every hall lamp has its own wear and stutters. If the subject gets in, or during some interferences, the halls go dark until the operator pulls the **breaker** behind the chair.

| Room | Layout | Out of easy reach |
|---|---|---|
| Thermal | **The Crossing** (the sketch): two halls meet in a point in front of the desk, glass on each, a door at the end of each; the furnace room is up a passage on the left | Emergency vent: a hand wheel overhead, past the desk's right corner |
| Phonetic | **The Ward**: a window the width of the room on a corridor and, across it, a dark ward with the test cell in it; curtained walls | Carrier frequency: a dial on the front of the left cabinet |
| Radiological | **The Bunker**: riveted walls, lead slits for windows, and a door straight behind the chair at the end of a long corridor | Burst: a guarded switch hung over the desk |
| Chemical | **The Gantry**: a tiled cabin with glass round the front, hung over a pit of tanks and reached by catwalks | Purge: on the wall by the west door |

In every room the countermeasure station (on a wall behind or beside the chair), the breaker and the door buttons are also away from the desk, and are walked to: that turns the back on something, which is the point.

### Moving about

**A plain first-person game** (the user's correction, after a chair that turned at the screen's edge, a walk to whatever was clicked and a glance at the monitor made by the game: "there's too much camera movement ... you should be free to perform the view while changing the buttons").

- **Only the mouse turns the view, and only the keys move it.** No control, reach, glance, station, subject or interference may turn, tip, pull or zoom it. Breathing, a hair of a step and an interference's tremor are all that is left (`SetShake`: keep it small). The endings are the one exception: there the operator is dead.
- `OperatorInteraction` is the eyes and the hand, `OperatorWalk` the legs. The operator starts on their feet, right up against the desk (`OperatorWalk.Settle` walks them forward until it stops them), eyes at 1.52 m, with the monitor filling the view, and the chair stands out of the way. They sit only in an ending.

| Input | Does |
|---|---|
| Mouse | looks about; a dot in the middle opens to a ring over what is in reach (`OperatorCrosshair`) |
| WASD, arrows | walk, sliding along whatever is in the way, round a subject that is in the room too |
| Left button | presses what is in the middle, or takes hold of it. **It stays held wherever the operator looks**, until the button comes up. A control with two positions goes over at a click; the station's handle is pulled for as long as it is held, a tap runs |
| Wheel | works what is held or looked at; where there is nothing to turn, it zooms |
| Right button | while it is down, the mouse moves the control instead of the view |
| Space, middle button | a closer look, and back |
| Q/E, C or Ctrl, F | lean out, duck, flashlight (about 13 s, then it recharges) |
| Tab, then 1 and 2 | the papers on the clipboard, and away again: the protocol sheet, the subject's sheet |
| H, Esc | the tutorial panel; pause and settings |

These are the keys as they come: all but Esc and the wheel can be changed in the settings (`GameKeys`).

- **What a control does has to be seen while it is worked** (asked for twice): from the place at the desk the controls and the monitor are a look apart, and the hand stays on a control for 3 s after the last notch of the wheel (`RollHold`), so that it goes on being worked with the eyes on the monitor. What is held is named at the bottom of the view then, clear of the picture.
- **Reach:** what a real arm can do from where they stand, and 6 cm more (`OperatorHands.Short`, `giving`). The eyes never lean. What is further off says STEP CLOSER, and walking away from what is held lets go of it. So **every control has to be within an arm's length (about 0.7 m from the shoulder) of a place where one can stand**. One overhead hangs ahead of that place, not over it, so that it is looked up at by about 40°: from right under it no arm looks right.
- `Behind` is right behind the operator's back (650, 049 and the voices), `AtDesk` about where the chair belongs, `HandOn` what a hand is out for.
- Pause, the run report and the override panel give the cursor back (`FacilityUi.NeedsCursor`); a new screen to be clicked has to count there.
- **Keep the floor in front of every wall control clear** when placing props: the walkable floor is the room's plan less the footprints of what stands on it, worked out when the scene is built. The chair finds itself a place beside the operator, off the ways to the walls, that cuts no floor off (`OperatorWalk.Park`).

**The button, the wheel, or both** (asked for: "you should be able to use one, another or both"): every control that slides, turns, throws or is held down can be worked by the wheel, by hand (right button), or by the two at once, and they add up (`PanelControl.Roll`, `Hold`).

- A notch is one position on a control with steps, and it stops at both ends. On one without steps it is a hair, or a good way if the wheel is spun. The station's handle is pulled round by it, and a tap runs while it turns. Push buttons have no use for it.
- By hand, a control moves in the view it was taken hold of in (the `sights` camera), so nothing the eyes do moves it. Pass that camera, not the drawn one, to anything that drags. A knob or wheel turns by how far the mouse goes, not by where it points.
- A new control needs a `Roll`, a `Click` if it has two positions, a `Keep` if holding it does something, and `Drags` false if it can't be moved by hand.

### The operator's arms

Asked for with photos of researchers at microscopes: **a research doctor's arms**, a worn white lab coat with a blue shirt cuff showing and bare hands. **They must never go through anything.**

- `Tools/Blender/bake_operator_arms.py` models the sleeves, paints them and rigs them with the hands of the SCP Unity pack; `bake_operator_body.py` models the coat they belong to and what is under it. `Editor/OperatorArmsBuilder.cs` makes the materials and the one prefab for both (Tools → Experiments → Build Operator Arms, and Build All). The shader is `Shaders/Operator/OperatorArm`.
- **There is a body under the eyes** (asked for: "implement some sort of chest model so you can see where the arm end, instead of making the arm infinity", after an arm that grew when something was held and the view tipped down): coat, shirt, tie, badge, legs and shoes. `OperatorBody` poses it, `OperatorHands` the arms, both in code with no clips:
  - **The sleeves end at its shoulders**, and an arm is two bones that never stretch: **0.62 m from shoulder to wrist at every control and from every angle** (`OperatorHands.Long` tells). It stays as it is while the operator looks elsewhere. When something is out of reach, bring the operator or the control nearer; never draw the arm longer.
  - **It hangs from the eyes and never moves them.** The shoulders rest well behind the eyes (`Shoulders`), or they fill the view when looking down.
  - For a far control the shoulder comes along by up to 27 cm (`Shift`, `Comes`, `MostComes`), the chest turns after it and the other shoulder goes back. The trunk hardly leans: more, and the operator sees their own neck. With the view far down it draws back out of sight (`OperatorBody.Behind`).
  - The elbow is out to its own side and low (`elbowOut`), and swings round to whatever way is clear and easy on the wrist (`Lie`). In the view it is never above the hand.
  - **A hand with nothing to do hangs at the operator's side**, and swings a little in walking. It comes up in 0.2 s, round the desk's edge (`Rising`), and goes down in 0.3 s. With a wall or a cabinet close by it is held in front instead (`Tuck`).
  - **The turn of the hand is shared by four bones down the forearm** (`Twist`), and the elbow has one that bends half way. One bone for all of it wrings the sleeve narrow (the user's correction, at a valve).
  - The feet stay planted and step after the body.
  - **Only the operator's own eyes see the body and the arms** (it has no head): mirrors, the flood, the recording and the wrong window don't. In an ending there is no body, only hands when they are held up.
  - Elbow, wrist and hand rise over whatever is under them, and stay on this side of what stands between them and the eyes (`Before`).
- The three numbers that say where the shoulders are (`JOINT` in the bake, `Shoulders` and `Out` in `OperatorHands`, `eyes` in `OperatorBody`) have to agree.
- **A hand holds a control the way that control is held, and touches it** (the user's correction, after a fist hung beside a ball and a rim): a fingertip on a button (the palm on END RUN, which is a mushroom), finger and thumb on a slider, toggle or tap, the fingertips round a knob, the palm over a ball, a fist round a bar, the fingers through a wheel with the thumb along its rim. `HandGrip.cs` does it: the control says what is held (`PanelControl.Grasp` gives a `Grip`: shape, middle, axis and size, measured from its mesh), and `HandSkeleton` turns the hand to it the way that is easiest on the wrist and closes each finger until it meets it. There are no fixed poses but pointing and resting.
- **Every finger has inverse kinematics** (asked for: "match the fingers with the position of the interactable elements"), in `HandReach.cs`, on top of that rough pose. `GripSurface` is the control's real mesh, made beside the game as the room starts. `HandSkeleton.Begin` and `More` find each fingertip its own place on it, one finger a frame; `Follow` keeps it there while the control moves. Joints stop where real ones do, the rest of the finger stays out of the control and off its neighbour, and a finger with nothing to touch lies relaxed.
- **Fingers stay planted on the part:** they go round with a knob. One that is carried too far, or can't stay without sinking in, lifts and steps to a better place; when the whole hand would have to jump (a wheel, a knob turned far), it lets go, moves round and takes hold again. What turns inside the hand (the release handle's ball) has `Grip.slips`.
- **At the desk the arm is bent, not the hand** (the user's correction, with a sketch, after straight sleeves with a twisted wrist hid the buttons): the elbow is out to its own side, the forearm comes across from there and the hand carries on in its line, so that both the hand and the control can be seen. Never turn the wrist to show a control. `OperatorHands` does it (`elbowOut`, `Lie`): it tries ways for the elbow to be swung and takes the one nearest to its liking that is clear of everything with the wrist nearly straight.
- **A hand is relaxed before it is right** (the user's correction, with an arrow at a thumb that hung straight down: "left hand feels unnatural"): a pointing hand has its thumb forward beside the index finger, the other fingers half closed and the wrist nearly in line with the forearm (`PressPose`, `Dips`); one that waits by something is half open (`LoosePose`), never a flat "stop"; and no finger of a fist sticks out straight to touch what it holds while the one beside it is curled (`Strays`). Judge both hands from the operator's own eyes.
- The right hand takes a control, unless its sleeve would lie in something there, or it is well over on the left of the desk, where that arm would hide it: then it is the left. That is made out once for each control, so the hands don't change over on the way.
- A new control needs a right `Grasp` (`Grip.OfLever`, `OfKnob`, `OfPinch`, `OfRim`), a right `HandPoint` and, if its face doesn't look along its own up, an `Outward`. Its moving part goes in `Grip.part` (`Touched` for a button), with a mesh that can be read: without one the fingers close on its rough shape only.

### Out in the halls

Between interferences the subject comes visiting (`HallStalker`): far off by the experiment room, where the halls cross, at the glass, in a doorway, then **in the room**. Some visits only go past. If it gets in, the halls lose their lights, the lamps sag, it breathes behind the chair and its shadow walks in along a wall with nobody there to throw it, and it is much nearer to an interference (it does not end the run by itself). *Game addition*, following each file:

| SCP | How it comes | What keeps it out |
|---|---|---|
| 939 | Walks on all fours, rears up at the glass, fogs and scores it | The flashlight, or a shutter, which it batters |
| 049 | Walks up, stands, looks, knocks | A shutter; it is too polite to force a door. The flashlight, held longer |
| 650 | Only moves when it is not looked straight at; ends up behind the chair | Watching it (not for ever: the lamp over it fails in the end), a shutter, or the flashlight, held longer |
| 106 | Hangs from the ceiling, rots the frames; a shutter doesn't stop it | The flashlight |

- **The flashlight held on a figure undoes it, and calms the subject a little** (asked for: "if you hold the flashlight pointing to them they should dissapear and reduce a little bit the agitation"). It goes for whatever of the subject is seen near the operator:
  - It takes about 1 s for 939 and 106, and 1.7 s for 049 and 650. It chars and falls to ash from where the beam lands (`BeamBurn`, shader `Anomaly/Undone`), and the agitation drops by 12 %. A shape on a wall, somebody at an extra door and the dead doctor take about a second and give 6 %. One right after another gives less (`ExperimentController.Banished`).
  - **It needs a clear line, from the lamp and from the eyes** (the user's correction: "the flashlight should have line of sight to work"). `OperatorFlashlight.Lights` is the only test, for whoever is lit: a pane lets it through; a wall, a shut shutter, a door and what stands in the room don't. Any part of a subject will do, its head, shoulders or chest, since the monitor often hides a face and not the back behind it.
  - **It is pointed at what the eyes are on, however near** (the user's correction: it did nothing to a subject right behind them). The lamp is held 26 cm off the eyes, so a beam that only went straight ahead went past a face at 0.6 m. No ray meets the figures: whoever stands somewhere says so every frame (`Meets`). From nearer than 2 m it doesn't get any brighter.
  - After a change: `AgentScripts/voice/Beam.cs` (every subject at every place), `Shapes.cs` (walls, the extra door, a shutter that is down).
  - During an interference it is only gone for some seconds and comes back. **The countermeasure station is still what clears one.**
  - While it is lit it does nothing. The light fails for a moment as it goes, and its 13 s are the price.
- During an interference it stands where that interference puts it, stage by stage (`HallStalker.Direct`), and its marks are on the glass: breath, handprints, rot.
- 650 and 106 leave the chamber to do it, so the camera shows it empty. 939 and 049 are still on the camera while they are at the window: *it may not be them.*
- **The room is alive** (`OfficeAmbience`): steps past the window, knocks, pipes, a shutter shivering, a music box somewhere down the hall, a dead loudspeaker. Loose things have moved when they are looked at again. The desk fan slows down when something is near.
- **It must stay fair:** the subject is always visible somewhere before it is at a door, and the terminal sometimes logs MOTION with the hall's name.

## Experiments

Each experiment (protocol) has one chamber and one desk. **Any subject can be loaded into any chamber.** The SCP column is the subject cleared with the protocol (its partner), the one the concept art and the room were designed around.

| SCP (partner) | Experiment | What the player changes |
|---|---|---|
| SCP-939 | Thermal (first room) | Humidity, temperature and pressure: cryogenics, incineration, cold, hot, vacuum. Engaging interfaces and possible minigames for each thermal manipulation. |
| SCP-049 | Phonetic | Emits sounds and tones; changes pitch and frequency; plays phrases with a mix of emotions, on faders: "Hello?", "How old are you?", "Please Help!", "What is your name?", "What do you want?" |
| SCP-650 | Radiological | Wavelength, radiation, tests with lights and emissions. Radioactive elements (uranium, plutonium, radium), infrared and ultraviolet light. |
| SCP-106 | Chemical | Injects mists and gases of different chemicals: sulfuric acid, pesticide, glycerol, caustic soda, solvent, mineral oil. |

Effects in the chamber must come from what the experiment is doing (state and events of the room's `ExperimentController`), not generic ambience.

### The thermal protocol

Asked for after two playtests, in place of COLD and HEAT buttons with a target to be reached once, and then of a lever that only heated:

- **The TEMPERATURE lever reads a temperature.** Upright is where the profile rests; to the left it is colder, to the right hotter. It stays where it is put, the chamber follows by itself in a few seconds, and its ring turns as blue or as red as it is set.
- **The target is drawn at random** within the profile's range, and drawn anew every 20 to 34 s, always a good way off. Never oftener: it must be possible to get there and stay a while. Right on it the rate is 1.75 times what it is.
- **Each profile brings out one emotion of the subject**, for exactly as long as it is held on its target, so choosing a profile is choosing what to discover (`EmotionCatalog`, one `Held(...)` for each):

| SCP | CRYOGENICS | COLD | NEUTRAL | HOT | INCINERATION | VACUUM |
|---|---|---|---|---|---|---|
| 939 | fear | **happiness** | surprise | disgust | anger | **sadness** |
| 049 | surprise | **sadness** | fear | **happiness** | anger | disgust |
| 650 | fear | **sadness** | disgust | **happiness** | anger | surprise |
| 106 | **sadness** | **disgust** | anger | happiness | fear | surprise |

- **Risk and reward:** the emotions that pay (about twice as much) fill the agitation in about 15 to 20 s; the ones in bold calm it again in about 8, and pay little. Whoever stays in one that pays has a breach after about half a minute and loses the run. Going over in time is the game, so a new profile is reached in a rush (`RushSeconds`).
- **At 100 % agitation containment breaks at that moment** (asked for: "the game should trigger containment breach and the cutscene in the moment that it hit 100% of agitation"): the run is lost and the subject's ending begins, in every protocol. There is no wait at the top, no lockdown and no second try (`ExperimentController.Breach`, `ContainmentInterference.Overrun`). What is fair about it is the warning: from 80 % the bar is red and the terminal says one thing only, and the monitor buzzes, quicker the nearer it gets (`BrinkAlarm`), so that it is heard by whoever has their eyes on a control. Only the training stays at the brink. After a change: `AgentScripts/ui/Breach.cs` in every room, `AgentScripts/training/Clumsy.cs`.
- **Stopping the experiment calms nothing** (the user's correction: "just turning off the experiment and reduce the agitation its not a great design"). In standby the agitation stays where it is, in every protocol. Never make a stop the answer to an agitated subject; the emergency vent, which throws the session away, is the only exception.
- **The profile says which way pays**: HOT is worth more the hotter it gets, COLD the colder, NEUTRAL neither.
- **A temperature that swings stirs the subject**, so the lever is moved with care, not to and fro. A change of profile and the start of a session are let off.
- What a profile brings out, and which way it takes the subject, is on **the subject's sheet**, never on the terminal (see "Papers in the control room").
- **The chamber looks the way it is** (asked for), on the CCTV and never in the control room, where frost and heat belong to the anomaly: cold drains it to blue and grows frost, ice and icicles; heat shakes the air and turns everything red; humid air hangs in **volumetric clouds** (`ChamberClouds`), on the floor when cold and under the ceiling when hot; dry air bleaches it, cracks the paint and leaves dust.
- The numbers are at the top of `ThermalExperiment`; what an emotion does to the agitation is `ExperimentController.Temper`, the same in every room.

### The other three protocols

Asked for ("yes, all three") after the thermal one: **every desk has six things to choose from, each of them brings out one emotion of the subject, another in every subject, and the same risk and reward goes for all of them**: what pays fills the agitation in 10 to 35 s, what calms brings it down in about 8, changing over is quick, and ending the session calms nothing. What a desk begins with always holds one that pays and one that calms, for all four subjects.

| Protocol | What is chosen | When it brings its emotion out | What multiplies the knowledge besides |
|---|---|---|---|
| Phonetic | The phrase **and the tone it is said in**, mixed on six faders, and **silence** (4 s with nothing said). SCP-650 hears only the pitch: for it the choice is the **carrier**, bent by the tone (`HearsPitch`) | For as long as the phrase is still in its ear: 6 to 12 s, longer the better it matched. TRANSMIT's ring runs down with it. Another cartridge breaks the last one off | RAPPORT: how near the phrase, inflection and carrier are to what the subject waits for in this trial. The dial and the faders make it worth more |
| Radiological | The emission | On its **peak**, one hidden place on the dial for each emission. Found peaks are drawn on the terminal's scale. The peak in use moves on after 20 to 34 s of being held; the others stay where they are, so it pays to know a calm one in advance | ABSORPTION, more with intensity and with the harder emissions. A stronger beam makes every emotion stronger |
| Chemical | The agent | With the vapour on the **target density**, drawn anew every 20 to 34 s. It stays the same when the agent is changed, so that is instant | MIST (the denser and the harsher, the more) and TARGET (up to 1.75 times). Vapour thins by itself: by hand with INJECT, or settled with FLOW and DISPERSION |

What goes with what follows each subject's file (`EmotionCatalog`, one `By(protocol, stimulus)` for each, `Said` for a voice). **Bold** calms; 106's happiness never does.

| SCP | Phrase | NEUTRAL | FEAR | SADNESS | ANGER | JOY | DESPAIR |
|---|---|---|---|---|---|---|---|
| 939 | HELLO | **happiness** | surprise | **sadness** | fear | disgust | anger |
| 939 | AGE | disgust | **happiness** | **sadness** | anger | **happiness** | fear |
| 939 | HELP | **sadness** | surprise | disgust | fear | disgust | anger |
| 939 | NAME | surprise | **happiness** | **sadness** | anger | disgust | **sadness** |
| 939 | WANT | fear | surprise | **sadness** | anger | disgust | anger |
| 049 | HELLO | **happiness** | fear | **sadness** | disgust | surprise | surprise |
| 049 | AGE | surprise | fear | **sadness** | disgust | **happiness** | disgust |
| 049 | HELP | fear | **happiness** | surprise | anger | **happiness** | surprise |
| 049 | NAME | anger | fear | **sadness** | disgust | surprise | fear |
| 049 | WANT | disgust | anger | **sadness** | anger | **happiness** | surprise |
| 106 | HELLO | surprise | happiness | **sadness** | fear | anger | fear |
| 106 | AGE | anger | happiness | **disgust** | surprise | surprise | fear |
| 106 | HELP | happiness | surprise | anger | **disgust** | **sadness** | fear |
| 106 | NAME | **sadness** | happiness | **disgust** | anger | anger | happiness |
| 106 | WANT | fear | **sadness** | **disgust** | surprise | **sadness** | happiness |

Each tone in this table is alone and at full. Silence: 939 anger, 049 **sadness**, 106 **disgust**.

SCP-650 by the pitch it hears: 110 Hz **sadness**, 220 disgust, 432 surprise, 880 fear, 1760 and 3520 anger, silence **happiness**. The tone bends the carrier (`VoiceMap.Bend`): fear and joy one step up, sadness one down, anger two down, despair two up.

**Phrase and tone make the emotion together** (asked for: "hello with angry should trigger different emotion from hello with neutral ... you are invited to experiment", and "instead of binary value should be a slider ... so you can have 0.5 angry, 1 happy"):

- **A voice is a point on a plane** (`VoiceMap`). The phrase says where it begins, and each fader draws it towards its own tone, further the higher it stands. What is mixed ends up in between, and NEUTRAL thins the others. The nearest of the subject's fields answers (`EmotionCatalog`, `Said`). So half of a tone is not a weaker whole one, but another place on the way. Two tones together have a name of their own (MOCKING is anger and joy).
- **The board has six faders from 0 to 1**, 1.5 times as large as the keys it had, a tenth to a notch of the wheel (`ToneBoard`, `ToneFader` in `ControlKit`). The light in each slot shows how far it is up. **All six are there from the first run** (the user's choice, over buying them on the grid). Loudness goes by all of them: with nothing up, next to nothing is heard.
- **14 packs in a pairing** here: the five phrases in a plain voice and silence count in full, the eight fields that need a tone count a quarter (`Elicitation.Worth`). They can nearly all be had on the first desk, and at half the phonetic wing was bought in three runs instead of five.
- **The two nodes that used to fit the faders** make them better instead. INFLECTION EQUALIZER: after an answer the light in each fader runs the way its tone is wanted, as on the countermeasure stations (never how far; who only follows it is right in about three transmissions), and RAPPORT is worth more. SCP-650 gets no such light, since it hears only the pitch. HOSTILE INFLECTIONS: anger and despair in what is still heard bring in up to 1.5 times as much (HOSTILE VOICE on the card), and provoke as before.
- **The faders are heard, not only counted** (asked for: "those sliders ... should alter how the sounds its emitted, check for syntetizers for unity in assetstore or github"). The reader's recording is taken apart and put together again by the **WORLD vocoder** (M. Morise, on GitHub), of which `WorldVocoder` is a C# version, and `VoiceActor` says what each tone does to it: pitch and melody, pace, breath, how sharp and how large the voice is, trembling, growl, breaks. It works on a recording and never replaces it.
  - Every tone changes several of these at once, so that it is known at the first word: FEAR high, thin, quick and shaking; SADNESS low, flat, slow and breathy; ANGER deep, sharp and growling; JOY bright and rising; DESPAIR a long wail that breaks. `Manners` holds the numbers. A tone that is half up is heard at 0.64 of its whole (`Shows`), and mixed ones add up.
  - The carrier still buzzes through it, or the dial isn't heard, but quietly enough that the tone is (`Buzz`, `Hum`).
  - It is made on another thread as the desk is set (`Rehearse`), so it is there when TRANSMIT is pressed. Neither class may touch Unity. No voice may last longer than `TransmitSeconds`.
  - After a change, check with speech recognition that all five phrases are still understood in every tone, and measure pitch, length and sharpness against the plain voice (`AgentScripts/voice/bench`, which runs outside Unity; `AgentScripts/voice/Say.cs` in the room).
- After changing a field, play it: `AgentScripts/voice/Voices.cs` says any mix and compares what is felt with what the map says, `AgentScripts/voice/Equal.cs` follows the equalizer's light, and `AgentScripts/ui/VoiceRun.cs` plays whole runs.

| SCP | VISIBLE | INFRARED | UV | MICROWAVE | X-RAY | GAMMA |
|---|---|---|---|---|---|---|
| 939 | fear | **happiness** | disgust | **sadness** | surprise | anger |
| 049 | **happiness** | fear | disgust | **sadness** | surprise | anger |
| 650 | surprise | **happiness** | disgust | **sadness** | fear | anger |
| 106 | **sadness** | surprise | fear | **disgust** | anger | happiness |

| SCP | GLYCEROL | OIL | ACID | CAUSTIC | SOLVENT | PESTICIDE |
|---|---|---|---|---|---|---|
| 939 | **happiness** | fear | disgust | surprise | **sadness** | anger |
| 049 | **happiness** | surprise | anger | **sadness** | disgust | fear |
| 650 | fear | **happiness** | anger | disgust | **sadness** | surprise |
| 106 | **sadness** | surprise | happiness | **disgust** | fear | anger |

- **No terminal says what a choice brings out** (the user's correction, at the thermal one: "this should be on SCP file"). A terminal has what is happening now: readings, target, agitation, the emotion that is felt. What the operator has learnt is on the subject's sheet. A room tells the sheet what there is to choose with `Choices`, `ChoiceKind` and `ToFindOut`.
- The subject's own answers to what the chamber does (`Feels`) still count, at a quarter (`Touchiness`; half in the thermal room), and still provoke its interferences in full.
- After changing any of this, play the rooms with `AgentScripts/ui/RoomRun.cs` (a careful and a greedy player, first tools or all; `VoiceRun.cs` for the phonetic room).

### Papers in the control room

Asked for: a file that explains the experiment while it runs, "like SCP file (use the visual reference the SCP Files in the game with description and discover)", and "a small file alongside the wall explaining when an anomaly happens you should stop the experiment and perform the fix on the wall". Then, after a playtest: "when you press TAB it should have two tabs, the experiment tutorial and the SCP file, so you can consult the files to see what you can do to use the mechanics". They are real papers in the room (`PaperBoard`), and come up large at the right of the view when they are clicked (`RunPapers`, `PaperSheet`).

| Paper | Where it is | What is on it |
|---|---|---|
| Protocol sheet | A clipboard on the left wing of every desk (`TripoMockupKit.PlaceFile`), or Tab from anywhere | What the protocol is for, how it is run, and **eight findings** |
| Subject's sheet (`SubjectSheet`) | The second tab of the same folder | **What the subject answers to on this desk**: a row for each of the six choices with its emotion, what it pays, whether it calms or stirs, and its pack; below it the test log of this protocol |
| Anomaly notice | On a nail beside every countermeasure station (`OfficeKit.Countermeasures`) | Stop the experiment, come here, find the setting, handle all the way round |

- **Reading stops nothing:** the run goes on, the picture stays clear beside the sheet, and the operator can walk and work. Nothing is laid over the paper.
- **Two tabs, 1 and 2, or a click on them.** Tab opens the one that was read last. The tab that is turned away says how much is new on it.
- **The subject's sheet is live:** a row is under bars until its emotion has been seen, and then comes out from under them while it is looked at; the marker and a red pointer are on what is chosen now; a choice whose tool isn't there says NOT FITTED YET. Until an emotion is confirmed it shows signs (`+` to `+++`, one to three arrows), and then the figures. The SCP file's emotion page has the same signs in blue pencil.
- **In the phonetic room it is a chart instead of rows** (`VoiceChart`): the plane of voices as a disc, the tones round it and the phrases A to E on it, black where nothing has been tried. A field is shaded in the emotion's colour once it has been seen. A red needle goes from the phrase to where the faders have taken it, so that a mix can be aimed before it is sent. Its figures and its pack stand below. SCP-650 has rows, by pitch.
- **A finding is a rule of the protocol under a bar**, with a line that hints at what to try. Doing it (`Study.Found` in the room) takes the bar off and pays 14 s of knowledge. One that needs a tool says NOT FITTED YET. They are kept across runs.
- The texts are in the SCP Files table (`protocol/thermal.findings`, `notice/steps`), with the same rules for brackets and order as the SCP files. **A rule that is changed in the code is changed there too.**
- Keep the desk's left wing round the clipboard clear, and the notice in reach from the station and with nothing in front of it.

### Any subject in any chamber

- **The room never names the subject.** It turns what the desk is doing into **stimuli** (`Stimulus` in `Scripts/Experiments/Subjects/SubjectCatalog.cs`): heat, cold, vacuum, dry and damp air, airflow, darkness, glare, ionizing radiation, dose, absorbed energy, mist, fog, corrosive, irritant, fluid and toxic agents, silence, voices, questions, pleas, hostile and frightened tones, shrill tones, a close vocal match, and one-off flashes, surges and purges. It calls `Sense(stimulus, level)` every frame and `Jolt(stimulus, amount)` for sudden events. The room still sets its own data, the operator's targets and the "out of band" strain.
- **The subject's `SubjectProfile` decides the rest:** how much each stimulus agitates it, which stimuli provoke each of its interferences, its file note for each protocol (shown on the menu once a session is on file), and what it wants from the protocols that look for a response: phrase and inflection odds, replies and vocal-match weights (phonetic), resonant emissions and how much it can absorb (radiological), its response to each agent (chemical). New subject behaviour goes in the profile and follows its lore; add a stimulus only when a room does something no stimulus covers.
- Its interferences, the countermeasure that takes hold when one is cleared, its motion style (`SubjectMotion`), the shadow behind the seat and the terminal's lines all follow the loaded subject.
- Tune a cross pairing in the subject's profile without upsetting its native pairing, which keeps the balance it had before mixing.

## SCP lore

Everything a subject does in the game (its behaviour, its interferences, the terminal's file lines) should come from its file on the SCP wiki. Summaries below are in our own words; the source pages are CC BY-SA 3.0 (scp-wiki.wikidot.com/scp-939, /scp-049, /scp-650, /scp-106). Don't paste text from them. Where the game invents something, it says so.

- **SCP-939, "With Many Voices"** (Keter). Pack predators with no eyes and translucent red skin. They lure prey by imitating human voices, often the voices of people they have taken; staff are told to ignore them. Their breath carries **AMN-C227**, an aerosol that causes memory loss and mild hallucinations. They sense heat, airflow and pressure, and light-sensitive spots on the back make them avoid bright light. They hunt at night, in packs. Cells are kept at **16 °C, 100 % humidity and negative pressure** (to hold the aerosol in) and watched only on infrared cameras.
- **SCP-049, "The Plague Doctor"** (Euclid). A figure in a plague doctor's robes and mask. Polite and talkative (English and old French), it calls itself a doctor and believes it is curing **"the Pestilence"**, a disease only it can see. Its touch kills; it then operates on the body, which rises as a mindless, violent **SCP-049-2 ("cured")**. Before killing a researcher it once asked him whether he felt well. **Lavender calms it.** Its bag is bigger inside than out.
- **SCP-650, "Startling Statue"** (Euclid). A black, featureless human figure about 1.67 m tall. It **moves only when nobody is looking** and turns up **directly behind whoever is watching it**, in a startling pose. Silent and harmless, but it must be watched by at least three people; cameras are only for emergencies. *Game addition:* the radiological chamber treats it as absorbing radiant energy, which it can give back.
- **SCP-106, "The Old Man"** (Keter). A rotting old man covered in black mucus. Solid matter it touches **corrodes** a few seconds later. It **passes through walls**, leaving the corrosion behind, climbs any surface and **hangs upside down**. It drags prey into its **pocket dimension**, where recordings decay. **Sudden bright light** drives it back there; **lead slows it**, which is why its cell is lead-lined. Its current cell is held on **electromagnetic supports** and lit by floodlights. (The femur-breaker recall is lore, but the player never does it.)

*Game additions for mixing:* the files say little about most protocols, so these reactions are the game's own (each subject's file notes in `SubjectCatalog` say them in the terminal's voice):

- **939:** light makes it call out in its stolen voices; ionizing sources wake the pack; aerosols carry its breath up the ducts; pesticide enrages it; frightened tones are the voices it answers best.
- **049:** it takes heat and damp for fever and asks after the operator's health; cold stirs the bodies it has cured; a brightly lit subject is a patient to it and it returns the examination; dose and foul air are the Pestilence to it; personal questions and hostile tones sound like symptoms; acid is an insult to it, and lye is what plague graves were filled with.
- **650:** it never answers, but contact microphones pick up a carrier ringing in its surface, so only the frequency matters; it soaks up radiant heat as well as light; fog hides it from the camera, so it moves; the chemical agents barely mark it.
- **106:** heat and damp speed its rot and cold slows it; darkness lets it roam the walls; fear, pleas and frightened voices draw it closer; pesticide enrages it; fluids confuse it.

## Emotions and the SCP file

Asked for together: *"Each SCP will trigger different emotions using different combinations of elements"*, and a file that is *"most part redacted, while you are running experiments the SCP lore will be revealing piece by piece"*. Both are kept for each subject, across runs.

### Emotions

Happiness, sadness, fear, anger, surprise and disgust (`Scripts/Experiments/Emotions`). While a subject feels one, it changes what the session is worth:

| Metric | What it multiplies |
|---|---|
| Knowledge | the data that comes in |
| Aggression | how fast agitation rises, and how much a jolt provokes an interference |
| Power use | how fast the desk's power drains |

- **One choice, one emotion:** each emotion is brought on by one thing that can be chosen at each desk (`Elicitation`: a protocol and a `Stimulus`): a profile, a phrase in a tone or silence, an emission, an agent, held where the subject answers to it. It replaced combinations of two or three conditions, which nobody could aim for. Every subject can be brought to all six in every protocol, each in its own way, following its file. The tables are in "The thermal protocol" and "The other three protocols".
- **One at a time:** the condition has to hold for about 3 s, then the emotion lasts for exactly as long as the condition does, give or take a second. Another choice puts another in its place; the same one can't come straight back. The terminal names it (EMOTION), and the subject's animation and its log line show it.
- **Confirming one:** each subject's emotion has to be reached **a number of times drawn at random between 5 and 15**. The file counts how often it has been reached but never says how often is needed. Until then the figures are under bars, though they already work. **Confirming it shows the figures and makes them better**: knowledge goes up, aggression and power use go down (anger's knowledge 2.0x becomes 2.6x).
- **The first time pays a pack of knowledge** (asked for: "to reward the player to experiment others modules instead of just being with the one that calms and the one that irritates"). See "Progression".
- Usual figures are in `EmotionCatalog.Metrics`, and a subject can have its own (`Worth`). The best payers are surprise, fear and anger; they are also what makes a session dangerous and dear. Happiness and sadness are the quiet ones: they bring agitation down (106 is the exception: what calms it is disgust).
- **To add a metric** (a second coin was mentioned): a value in `EmotionMetric` and an entry in `EmotionCatalog.Metrics`. The file's table and the save make room for it by themselves; only `SubjectEmotions.Scale(metric)` has to be used where it counts.

### The SCP file

A folder on a dark desk (`ScpFileScreen`), after the user's pictures of SCP papers: typed sheets, black bars, stamps, a photograph under a clip, a highlighter, blue handwriting. It is a report, so it is flat (see "UI rule"). Opened from the menu (F), a paused run and the run report.

| Pages | What is on them |
|---|---|
| 1–2 | Cover sheet (facts, warning, how much of each part is open), containment procedures, description |
| 3–4 | The four test logs, each with a still of that pairing |
| 5–6 | The emotions with their figures, what brings each one on (written down once it has been used), Dr. C.'s note |

- **Everything starts under bars** but the sentences that hold it together. Running experiments declassifies one fragment after another (`ScpArchive.Study`): the general pages with any protocol, **a test log only with its own protocol**, so 100 % needs all four, and the emotions as well. Each fragment takes a little longer than the last; an emotion makes it go half as fast again, and a way to it that is new gives a push.
- What was declassified since the file was last read **comes out from under its bar while it is looked at**, with the highlighter over it.
- A subject that isn't cleared has a file too, with nothing in it but bars.
- The text is in the **SCP Files** table, in our own words, following "SCP lore"; `[[double brackets]]` in it hold what is under bars. **Every language has as many brackets as English, in the same order and with the same facts in them**, because what is open is saved by its place. `ScpFile` reads it. The game's own additions have to stay in line with "Any subject in any chamber".
- **Real things, not drawn ones,** for the paper and what lies on it (the user's correction: the first set, drawn by a script, was "not great, search for CC0 or CC BY"): its paper, folder, clip, tape, stone desk and coffee rings are photographs and scans under CC0 or CC BY. Look for such a source before drawing anything for it, ask before downloading, and credit it in `ASSET_CREDITS.md`.
- **The emotions are six theatre masks** (the user's correction, with pictures of masks, after photographs of real faces): one cracked plaster shell, six faces, eyes and mouth cut through, modelled in code by `Tools/Blender/bake_emotion_masks.py`. Change a face in its `FACES`.
- **Coloured light falls on each mask from one side** (asked for with a photograph of a face half in red light): amber happiness, blue sadness, violet fear, red anger, teal surprise, green disgust. Blender lights the mask with that one lamp, and `make_file.py` uses the picture as the guide for painting the colour on (`LIGHT`). Use the same colours wherever an emotion gets one. A mask is hardly to be made out until its emotion has been seen once.
- **Bars and marker are `TextBars`, pictures and rules `SoftImage`** (`PaperGraphics.cs`). Don't use TextMeshPro's `<mark>`: in these fonts it is see-through, and the lore could be read under it. What is under a bar is not drawn at all. The game blends in linear light, so a pale speck on black comes out far stronger than in a picture put together outside Unity: judge the pages in the game.
- **The stamps are printed with the letters of one real stamp** (RESTRICTED DATA), in every language: CLASSIFIED, CERTIFIED (an emotion's figures are known), DECLASSIFIED (100 %), ACCESS RESTRICTED (not cleared). F and L are cut out of its E, and what else a language needs (O, N, G, H, accents…) is put together from pieces of its letters (`joined` in `make_file.py`); the words are in `WORDS`.
- **Made by** `Tools/ScpFile/make_file.py` (the pictures; it lists every source, which are not in the repo) and `Editor/ScpFileBuilder.cs` (Tools → Experiments → Build SCP File, and with the main menu): fonts, the photographs of the subjects' models, the theme in `Resources`.
- F1 brings the subject to an emotion, opens five fragments or opens the whole file.

## Interferences: the subject fights back

While an experiment runs, the subject can reach into the control room (`Scripts/Experiments/Interference`). Each SCP has **three interferences**, each drawn from its lore and **provoked by what the experiment does to it**. Each one has a **countermeasure**.

- **The loop:** something odd happens in the control room and the terminal logs it → the operator **stops the experiment** (the station's handle is interlocked while it runs, and a run can't restart while an interference lasts) → at the **countermeasure station** on the wall they turn round and **find the setting that clears it** (see "Countermeasure stations") → when they find it, the interference's own countermeasure takes hold, and the experiment can resume. Forcing the handle makes the interference worse.
- **Escalation:** three stages, about 26 s in all, at half speed while the experiment is stopped. Each stage is felt to come (the lights sag, the building groans, somebody is on the walls). If it is ignored to the end, **containment is lost**: everything the interference was doing is cut off, and the operator dies of the subject in its **ending** (see "Endings"). The run ends early with the report's cause "CONTAINMENT LOST: <interference>". **Everything the run had gathered is lost** (asked for; see "Progression").
- **When they come:** a charge builds only while the experiment runs, after a grace period, with a cooldown after each one. The grace is 20 s and the cooldown 28 to 44 s, so that a run of one minute, which is what the first ones last, has about one of them. The base rate grows with agitation; `ExperimentController.Provocation()` adds what the room is doing to the subject (the stimuli it senses, weighed by the subject's profile), and jolts (a burst, a phrase) add sudden spikes through `ContainmentInterference.Provoke()`.
- **Research:** COUNTERMEASURE DRILLS (slower escalation, a wider sweet spot, a handle that bears more) and INTERFERENCE ANALYSIS (the terminal names the interference and what it woke on, which is where to begin looking; without it the source is "unidentified"). Research never prints the answer. F1 → TRIGGER INTERFERENCE starts one.

| SCP | Interference | What happens in the control room | Provoked by | Countermeasure |
|---|---|---|---|---|
| 939 | Many Voices | A stolen voice on an unassigned intercom channel begs to be let in, then says it is behind you. The voice is seen: rings bend the windows, mouths open in the breath on the glass, the dust on the desk gathers into figures | heat, aggression | SEVER INTERCOM |
| 939 | Amnestic Breath | Breath in the ducts: hazy, doubled sight, missing log entries, the clock jumping, the walls seem to run red | low pressure, dry air, venting | PURGE DUCTS |
| 939 | Pack Hunt | Lights fail; it hammers the wall, which bulges and drops its plaster; claws tear along walls and windows, and the glass stars; its shadow prowls along a wall; it is at one window, then another, then a door | deep cold, chamber lights off | FLOODLIGHTS |
| 049 | The Diagnosis | It speaks over the audio link, calls you "doctor" and asks whether you feel well | hostile tones, questions, silence | SEVER AUDIO LINK |
| 049 | The Examination | Its shadow stands over the desk and leans closer. The operator is the patient: their sight closes in on their heartbeat, and black veins climb their own hands, which they hold up and look at | a close vocal match (it takes an interest) | LAVENDER |
| 049 | The Cured | A dead doctor's badge at the control room door; something beats on it, the wall round the frame breaks to the brick, and blood comes in under it | "Please Help!", fear, high carrier | SEAL CONTROL ROOM |
| 650 | Lost Sight | The chamber lights trip; it is nearer each time they come back. Each time the flash leaves it printed on a wall of the room, larger, where it is not | visible and UV light, bursts | EMERGENCY LIGHTS |
| 650 | Behind You | Its shadow on the side wall and the statue itself behind the chair; each time the room lights blink it is nearer, and the monitor goes dark and shows it over the operator's shoulder. "Do not turn around." | high absorption | OBSERVATION SWEEP |
| 650 | Radiant Bleed | What it absorbed comes back: the desk glows in the beam's colour, the feed fills with snow, a Geiger counter ticks | dose, ionizing sources | LEAD SHUTTERS |
| 106 | Corrosion | Black rot spreads down the walls and windows, the feed decays | acids, caustics, solvent, toxicity | LEAD SEALANT |
| 106 | In the Walls | Something climbs inside the walls and under the floor; its shadow hangs upside down from the top of the wall | aggravating agents, high toxicity | FLOODLIGHTS |
| 106 | Pocket Dimension | The room drifts into its space: the clock runs backwards, a brown murk closes in, recordings degrade | glycerol, mineral oil (fluids confuse it) | EM SUPPORTS |

"Provoked by" is what provokes it in its partner chamber. A subject brings its three interferences into whichever chamber it is loaded in, where the stimuli of that protocol provoke them (`Provokes` in its profile): for example 049's The Cured answers a flash or a purge, and 106's Pocket Dimension a sudden burst of light.

- **Effects** (`ControlRoomAnomalyFx`) come only from the active interference and its stage: room lights flicker, fail and surge; the view trembles and sways a little (never enough to turn it: see "Moving about"); a red **emergency lamp behind the seat** throws the subject's shadow (a shadow-only copy of its model) onto a wall the seat can see: a side wall of the room, or in the thermal room the hall's wall beyond the glass; **something happens to the room itself**, drawn at random (see "What happens to the room"); haze and double vision over the operator's eyes (`ScreenHaze`); the feed breaks up (`FeedCorrupt`); the terminal log garbles and the clock misbehaves.

### No jumpscare while the run is on

The user's correction, and a hard rule: **nothing jumps out while a run is on.** What a lost run ends in is the subject's ending, and that isn't a jumpscare either (see "Endings").

- **While a run is on, never:** a picture of the subject over the screen or in its middle, a sting or scream, a jerk of the view, anything that appears at once.
- **Instead, strange things around the operator:** on the walls beside what they are looking at, in the halls, on the glass, and quiet sounds from one side.
- **In the world, not on the screen** (the user's correction, after a blurred ghost at the screen's edge "looked bad"): every effect of a run lies on the room's real surfaces and stays there when the head turns. A **shadow**, never a picture of the model. What is done to the operator's own eyes (double sight, tunnel, blood, specks) is cut to a trace (`ControlRoomAnomalyFx.Eyes`); don't add to it.
- `WallFigure` is the basis for it: the subject filmed black on white on a stage far below, and put on the real walls in four ways (the fourth: behind them, where they have turned to glass). Its **shadow** walks in along the wall (106 hangs from the ceiling, 650 only stands), stops and leans towards the operator; its **body** presses through the wall from the other side; its **print** is what a flash leaves on the paint (650, Lost Sight). It eases in over about two seconds, at the side of the view and never in its middle, and goes about a second after it is looked straight at, so that there is time to put the flashlight on it, which burns it away. Close to a wall, as at a station, it is placed by its head at eye level. Straight ahead of three of the desks there is only glass, so there the halls do the work.
- **Mix and match** (asked for): `Oddities` makes something happen beside the operator every 3 to 8 s, the more often the worse it is, never the same twice running: the shadow or the body first, else a surge of whatever the room is going through, claws, something leaning on the wall, the lamps sinking. Each interference also borrows something small from another from stage 2 on (`Borrow`, `Lend`), so that no two are quite alike.
- The monitor's picture sinks, not snaps, before 650 is seen in its glass.

### Endings

Asked for in place of the hijack (a full-screen jumpscare of faces staring into lenses): *"goofy, not scary, way too close to the FNaF reference and not much SCP like... just showing head shaking is bad design"*. **When containment is lost, a short scene shows how this subject kills**, then the game over screen, then the run report.

**The design rules**

1. **It comes from the file:** how the subject moves, what it does to people and what it is known to say. If two subjects could swap scenes, the scene is wrong.
2. **It happens in the control room**, through the operator's own eyes, with their breath and their heart. Never a black void, never a face put in front of a lens.
3. **Quiet first.** The interference stops dead, there is silence, and what comes takes its time. The worst is at the end and is hardly shown: the cut comes before it, not after.
4. **No stings, no screams, no shaking heads, no strobing cuts.** One loud sound in a scene at most, and it is a real one (a bite, a bone).
5. **It goes on after the operator is dead**: a security camera, or their own dead eyes, show what is left. That is the image to keep.
6. **It is left by holding Space for a second** (asked for: "hold to skip cinematic instead of just press the button"). Any key shows `[SPACE] HOLD TO SKIP`, a bar under it fills while it is held and runs back when it is let go, and the held key doesn't turn the page that comes after.
7. **The arrows run it** (asked for: "control the cutscene speed using the arrows (down slowdown, up speedup, left go backwards, right go fowards)"): up and down go through 0.25, 0.5, 0.75, 1, 1.5, 2, 3 and 4 times its pace; left and right go 3 s at a tap, and wind for as long as they are held. Left goes back into the scene from the incident's file too. The keys are shown with the one for skipping, a counter with a bar while they are used.

| SCP | Ending | What happens |
|---|---|---|
| 939 | Four of them, one for each experiment | **A whole scene of its own for each chamber** (see below): many voices, the door, the after-image, the last hour |
| 049 | Four of them, one for each experiment | **A whole scene of its own for each chamber** (see below): the cure, the interview, the ward, the trial. How it speaks to them in it goes with the way in which containment was lost |
| 650 | Four of them, one for each experiment | **A whole scene of its own for each chamber** (see below): observation, the warm place, an hour before the test, the rail. It is silent, and never seen to move, in any of them |
| 106 | The Old Man | A drip on the desk, and it is hanging from the ceiling over it, smiling. It comes up through the floor, breaks an ankle and takes them down. A hall with a lit door at each end, itself in front of every one of them, and nearer at each turn. Then the operator is back in the chair, the terminal says all clear, and it is over, until another drip falls |

**Next: the same for 106** (four wholly different scenes, as SCP-049, SCP-939 and SCP-650 have). `Docs/ENDINGS_HANDOFF.md` has the brief, proposals that the user hasn't decided on, what there is to build with, and the checks.

*Game additions* are marked in each class: 939's voice lock, that it sits and knows what a door is, that it goes along with somebody, how long a burst blinds, that 049's dead still see a little and that it shows an empty hand first, that anybody dies of 650, that it takes warmth out of somebody, gives a dose back before it has got it and can be pushed, and what 106's hall looks like.

- **The game over screen** is the incident's file on black: CONTAINMENT LOST, what became of the operator (DECEASED, REDESIGNATED SCP-049-2, RETURNED. DECEASED), and a few dry lines that make it worse. A key goes on to the run report.
- **F1 → TRIGGER CONTAINMENT CUTSCENE** (asked for, in place of a button for each subject and rows to pick the experiment) plays the ending of the subject and the experiment that are in the room, as they stand: cold or hot, the last phrase, the interference that is on. It really loses the run. After a run that is over it loads the room anew; on the menu there is nothing for it to play. To see another, begin that pairing on the case board.
- **How it is made** (`Scripts/Experiments/Endings`): `Ending` is the projector, with a camera for the eyes, the state of those eyes (`Shaders/Ending/EndingSight`: lids, dryness, tunnel, double sight, black rising, rot, a flash and what it leaves), the lamps and sounds, captions, skipping and the file. A scene is a coroutine of `Shot`s in `Ending939`, `Ending049`, `Ending650` and `Ending106`. `EndingActor` is the subject (but for 939) in its own clips, with its head, jaw and hand moved on top (its `Reach` arrives where it is told). Places come from the room itself (`Ways`, `Floor`, `Corner`), so every scene plays in every room.
- **A scene is never played backwards, since it can't be:** it is acted out in the real room, and things are moved and lamps go out in it. While it plays, `EndingTape` keeps what is on the screen (thirty JPGs for each second of the scene, up to 1080 lines, 100 to 200 MB for all of it; the grain is left out and put back) and what reaches the ears; `Ending.Wind.cs` shows that when it is wound, while the scene stands still with the clock and every sound held, and lets the scene go on where the tape ends. So a scene has to:
  - go by `Time.deltaTime` and `Time.time`, never by real time;
  - make its sounds with `Sound`, `Say` and `Under`, or give a source of its own `pitch = Rate`, or they don't slow down with it;
  - write with `Write`, `Say` and `Label`: these are kept as text, and stay sharp. Whatever else is laid on the canvas is not on the tape.
  - After a change: `AgentScripts/ending/Winds.cs` presses the arrows (`Pace`, `Back`, `Seam` for the join of tape and scene, `File`).
- **SCP-939 has four endings, one for each experiment, and no two go alike** (asked for after SCP-049's: "create one variation per experiment for the SCP-939"). They differ in where they begin, what happens, who does it, how it ends for the operator and what the last picture is. *Game additions*, all of it, but each stands on something in its file.

  | Out of | What it is, and from where in the file | Step by step | On file |
  |---|---|---|---|
  | Thermal (`Ending939.ManyVoices`) | **Many voices**: a pack that hunts by ear, and is blind | The power goes. Somebody at the dark door asks for something, and it walks up the hall out of the dark and in, stops with a hand off the floor, and its spines rise to feel the air. The same words come again, exactly the same, out of it. It goes round behind the chair and past a held breath. It didn't come alone: a few words at the other ear, a turn of the head, and there is only a mouth. The camera has it flat to the ceiling by the door, calling down the hall in the operator's voice, and boots coming | Dead, one bite |
  | Phonetic (`Opened`) | **The door**: there is no strength in how it hunts. People come to it | Both shutters are down, there is light, and the operator is safe. Somebody on the other side asks for help, and then says what the operator said to it over the desk, in their own voice. **Their own hand opens.** The hall is empty; the other shutter went up under the noise of this one, and it sits in the room behind them, like a dog, its head on one side. They get out and shut it in, and are safe a second time, on the wrong side: the shadow of the other one comes along the steel before them, head first, and rears up. The camera has one sitting before the shut door, asking for a name in the operator's voice, and the other low beside the frame, where nobody sees it who comes out. Somebody opens | Dead, one bite. The door was opened from inside |
  | Radiological (`AfterImage`) | **The after-image**: it shuns bright light, and has no eyes. They have | It comes at them from the doorway, and the operator reaches up for BURST. The light catches it on its hind legs at an arm's length, all mouth and arms, and **that is printed on their eyes**. It cries out, and comes on. They are blind: behind the print something black runs about the room, hardly to be made out, and **it cuts them open in passing, again and again, and takes its time**. A second, weaker burst only shows how near it is: the next print is a mouth. They are on the floor, and are pulled by the leg. It asks for the light to be put out. Sight comes back from the edges; the print goes on with the eyes, and one of the two shapes doesn't. In the chamber, one sleeps under the infrared lamp, and the other is still eating | Dead. Forty-one cuts, none of them deep enough to kill |
  | Chemical (`LastHour`) | **The last hour**: what it breathes out, AMN-C227, takes that from people, and with it what is being done to them | A shift begins: the chair, the switch, the terminal signs them in, somebody out on the catwalk asks to be led out. It comes out of the fog at a run, and springs. **A shift begins**, to the breath the same: the terminal has signed them in twice, their sleeve is in ribbons, and they look at their own red palm and don't know why. It stands right beside the chair, and has been there all along. It takes the arm. **A shift begins**, by the sound of it, and the eyes open on the floor: they are being hauled out at the door by that arm, to where the other one is. An empty chair, one line of blood to the door, and it rises behind the chair; the terminal signs the operator in a fourth time, by voice | Not found |

  - **The tools that these brought** are for any scene: `Print` keeps the picture of one moment, and `after`, `age`, `blind` and `white` put it on the eyes (a scene that uses `white` for a burst has to make it softer with CALM LIGHTS, as `AfterImage` does); `stain` wets the hands and sleeves; `OfficeDoor.Drive` gives a scene a shutter; `OperatorHands.ToTouch` lays a finger on a place (`Points`); `Ending.Forgotten` has the terminal say that nothing has happened, and `TerminalScreen.Pass` moves its clock on; `Through` is a voice behind steel; `EndingBeast.Tilt` and its act `Sit`. `Ending.Places.cs` has what looks for places: `Lane`, `Onward`, `Carries`, `Chamber`, `DeskCamera`.
  - **SCP-939 is never gentle** (the user's correction, at the first version of these two: "lacking agressive behaviour, its too gentle", "going outside with the SCP its not making much sense", "the burned image its not soo scary", and "claws effects like the scp its slowly killing the player"). Nobody leads it by the hand or strokes it. It hunts, cuts, hauls and feeds, and the operator is worse off with every step. What is printed on the eyes has to be its worst moment: head on, up on its hind legs, mouth open, lit from the side.
  - **Wounds** are in `Ending.Wounds.cs`, for any scene: `Claw` opens four cuts across the sight (they bleed, and close over in some seconds, or they pile up), `Blow` knocks the head aside, `blood` runs in from the edges, `through` is how much of the room is still seen through the blindness, `torn` and `stain` are for sleeve and hand, `Smear` and `Pool` lie on a floor. What does it is in `EndingBeast`: `Rampant`, `Maul`, `Pounce`, `Pin`, `Feed`, a `Pace` below 0 (it goes backwards, and hauls), and `Loosens` (how much its jaw gives).
  - **A hand that is looked at** is held as one looks at one's own palm: elbow bent, palm to the eyes, the fingers a little curled and away from them, the wrist in line with the forearm (`Palm` in `LastHour`).
  - **A print is taken from a pose that is set, not met**: a moment before the light the beast is put square before the eyes, and as the light goes on its act is set to one moment (`Rampant` at 0.92 s for the first, at 0.515 s and nearer for the second), with nothing turning its head (`Heeding` 0) and only one of the two in the picture; the eyes are turned to its mouth. Caught as it comes, or with its head steered, it is another picture at every door and frame rate. Judge it at both doors and at three speeds. Nearer than about 1.27 m its neck gives way to the operator, and it is seen from the side.
  - What stands where one of them has to be (a suit on its hook, a cylinder on the catwalk) is taken out of the picture in the black (`TakeAway`), by name.
  - **The chemical room's catwalks have no collider**, so whoever is sent along one can end up walking in the air beside it, and through the operator's eyes that is hardly to be seen. `Carries` says whether there are boards under a place: ask it, and look from outside once (`where939`).
  - **A shadow on a wall is as large and as high as its lamp is near and low.** The one on the steel has its lamp 3.4 m off and 20 cm over the floor; twice as far away it was a dark patch by their feet.
  - After a change, play each from both doors: `v939` (what the player sees, with the captions and their times) and `check939` (what goes through what, what jumps, which lines overlap) in `AgentScripts/ending/film939.sh`.
- **What SCP-939 says goes with the experiment that it broke out of** (`Ending939.Rooms.cs`, asked for: "its always saying the same phases in all the experiments ... make the cutscene more contextualized with the experiment"). It talks in the voice of somebody who was in there, and what was done to it is still on it. *Game additions*, all of it. **The user has approved these lines, and the ones over the intercom ("Keep them all")**: don't change or drop one without asking.

  | Out of | At the door | At the ear | Afterwards, as the operator | What is still on it |
  |---|---|---|---|---|
  | Thermal, cold | "Are you there? I can't see you." "It's so cold here. I'm so cold." | "Are you cold?" | "It is cold. It is very cold." | It shivers, its breath stands in the air and the cold runs off its back. The operator's own breath shows too, until they hold it |
  | Thermal, hot | "My eyes are hot, and inside I am on fire." "It is so hot. Let me in." | "You are warm." or "You're a trifle warm, don't you think you are?" | "I'm thirsty. I'm thirsty." | It pants and smokes, its skin sizzles, and there is a glow under it |
  | Phonetic | "Hello? What is your name?" "How old are you? Please help!" | "What do you want?" | "Hello? What is your name?" | It has the desk's cartridges, and says back the last phrase that the operator sent, in the tone it was sent in (`PhoneticExperiment.LastSaid`). It does so through the steel, and once more behind the ear |
  | Radiological | "It is so dark." "Please. How it hurts. Put out the light." | "I can see you." | "What is that light?" | What went into it comes out again: it is lit from inside. The counter on the desk ticks by how near it is |
  | Chemical | "I am so sick now, so dizzy and blind." "Will somebody lead me out where I can breathe? I am choking here." | "Don't breathe too loud." | "What's the smell of flowers?" | The gas comes in along the floor, a little more each time, and the lamp on the catwalk is yellow |

  - Cold or hot goes by the chamber's temperature as containment breaks (`StolenVoices.About`). In between it is drawn, and the lines it had before ("They took the others", "There you are") are one of the three.
  - The incident's file ends differently for each.
  - **Over the intercom it is the same** (`StolenVoices.Take`): two lines in three go with the room that it is in.
  - A new line: a recipe in `cut_sounds.py` (`LineHello…`, `LinePlease…`, `LineThere…`, `LineOperator…`, `VoiceMimic…` and the experiment's name), its words in `Told`, and the Endings table.
- **SCP-939 has a body of its own** (`EndingBeast`, asked for: no clipping, spline movement, procedural limbs). Its file says what it is made of (claws that take hold, limbs that climb, heat pits, spines that feel the air) and nothing of how it walks, so its walk is a *game addition*: a heavy animal that stalks.
  - **It is its body everywhere since** (asked for: "use ending's body it have a good turning, you can use it while its inside the chamber and halls during the gameplay"): in the chamber, in the halls, in its shadows and in the walls. There it goes by itself (`EndingBeast.Roams.cs`): `Go` finds a way that all of its length fits round, an arc and then a straight, `Turn` steps it round on the spot, and planted feet stay where they are.
  - **They walk in, they never appear** (the user's correction: "its just popping in"). Both start where no part of them can be seen (`Unseen`), or in the dark at the end of a hall that lies open, and come all the way on their feet.
  - **Bones are bones** (the user's correction: they were "spinning in weird directions"). `Joint` puts each back as it was bound before a frame's clips are laid on, and holds it within what such a joint can do after everything else; a clip that has no curve for a bone leaves the last frame's turn on it otherwise, and turns add up. Its spines are `Quill`s: fixed at the root, with a spring at the point.
  - **Its whole body lies on a line on the floor** (`Rail`), link by link, so it bends round a door frame. `Ending939.Route` makes the first one's: an arc into the doorway, square to that door's own wall, then a way between the operator and what stands there. `Beside` looks for the second one's: of the places from which its head comes up at the operator's shoulder, the one its back has to bend least to get to. **Where a line turns more than about 50° in half its length, it swings out of it, and through walls.** Its walk is played by the way covered, never by time.
  - **Loose furniture is out of their way before there is light** (`MakeWay`, for SCP-049 too); what is left is pushed aside (`Brush`).
  - **Our own limbs** (`BeastLimb`, instead of the Legs Animator, so that they are the same in a clone): planted hands and feet, and elbows that keep out of walls and of its own chest. **It takes hold of nothing on its way in** (the user's correction: a hand on the door frame was clumsy, whichever hand it was). Don't bring that back.
  - **Its mouth** (`BeastMouth`, asked for: "some better mouth motion can enhance the result"): a jaw on a spring, long teeth on joints of their own that lie in as it shuts and spread as it gapes, lips that draw back off the gums (`Snarl`), small quick openings to taste the air (`Taste`), and strings of spit that stretch and part. It never forms a word: the jaw only gives way to the voice that comes up its throat (`Speak`). The teeth and the spit have their own shaders (`Shaders/Ending/BeastTooth`, `BeastSpit`).
  - **It holds on to a real ceiling** (the user's correction, at a picture of it floating: `Ceiling()` had met a duct). `Overhead` looks for a piece of it that is bare under each hand and foot, with room for the body and for the whole reach of the neck, and for the place along the walls from which it is seen best. The pose (`Ambush`) is made for a ceiling at 2.60 m.
  - All that is looked for is looked for in the black at the start, since it takes some tenths of a second.
  - **Spine Animator and Look Animator** (FImpossible) move only its neck and head; the other subjects have theirs (see "Subject animation"). **They are paid and never in the repo:** `Assets/_Licensed/FImpossible`. Where that folder is, `Editor/FImpossibleSetup.cs` defines `FIMPOSSIBLE` in `Assets/csc.rsp`, which git ignores too. Everything that uses them is inside `#if FIMPOSSIBLE`, with something simpler in `#else`. The user has a licence for them.
  - `Tools/Blender/bake_939_motion.py` makes its rig and clips, `Editor/BeastBuilder.cs` the prefab (Tools → Experiments → Build Ending Beast, and Build All). A clip has to stay within the joints' limits, or the game holds it back.
  - It is more than two metres long, so **a place for it has to have room for its length**: `Berth` finds one in the chamber and at each window and door, its nose clear of the glass. At a window it stands off, gets up, and leans up to the pane; where the floor before it is too short, it stands along it. In the room its face comes up behind the operator, and never its body over them (`Back`).
  - **Its neck gives way** to what its head would go into (`Feel`), whatever it looks at.
  - It is `Tall` (1.25 m) on all fours. Its bounds say something else, because it is bound standing: never measure it by them, or its shadows come out tiny.
  - After a change, play all four rooms and both doors of each (`AgentScripts/ending/film939.sh`; `chamber` and `halls` for the rest): `clip` measures what goes through what, `seen` how much of the picture it is from the moment that it is there, `joints` how far and how fast each bone turns, `nest` how it holds on to the ceiling and what goes through what there, `film` what the player sees.
- **SCP-049 has four endings, one for each experiment, and no two go alike** (asked for twice: first "the dialog and the sequence should be different based on the experiment. This SCP its sentient and can talk", and then, after four scenes that had the same steps with other lines: "each experiment should have totally different flow, in one the doctor can just kill you, another have the full transformation, another you are swarmed by his minions ... each one distint in the step by step"). They differ in **where they begin, what happens, who does it, how it ends for the operator and what the last picture is**. Never give two of them the same opening, table or walk. *Game additions*, all of it, but each stands on something in its file.

  | Out of | What it is, and from where in the file | Step by step | On file |
  |---|---|---|---|
  | Thermal (`Ending049.Cure`) | **The cure**, all of it: it believes that it heals people | It comes to the desk as a doctor and finds something wrong (cold: they shiver, its fingers on the wrist that they hold out; hot: a fever, the back of its hand on the forehead, and it lets their blood; neither: the neck). Its table, twice. They wake in the chair as one of its patients, get up without wanting to, and go with the others through the door that it holds, down the hall | SCP-049-2 |
  | Phonetic (`Ending049.Interview`) | **The interview**: it killed a researcher in the middle of one, right after it had asked after his health, and nobody came for hours | It is on the monitor, where it belongs. The desk plays the operator's last transmission and **it answers it**. It comes up to the camera, turns it to its face and asks how they feel. The picture breaks, and comes back empty. One more thing said, and not over the loudspeaker; two fingers from behind, and the head goes down on the desk. It presses TRANSMIT for them. Three hours later it is in its chamber again, and asks once more | Dead, and not worth an operation |
  | Radiological (`Ending049.Ward`) | **The ward**: it lets its patients do the work, looks on and writes it down | A camera in the hall that sees heat: nobody, and steps. The other kind of light: the hall is full of them. (The desk's own emissions, used on them.) The hall's lamps go out one by one, the flashlight doesn't stop them, they are put down on the floor by many hands. They make room, and there it stands, finishing a line. **It never touches them.** Then the camera in false colour: one warm shape, cooling, none; and in visible light eight of them | SCP-049-2 |
  | Chemical (`Ending049.Trial`) | **The trial**: it wants a laboratory, assistants and living subjects | They wake on the floor of the test chamber, and it is at the desk, on the loudspeaker. The first agent, the hatch that doesn't open, the second one, their knees. It comes in through the gas, which doesn't touch it, and listens to their chest until there is nothing to be heard. TRIAL 1: CONCLUDED; it at the desk; TRIAL 2: another white coat on the same spot, who sits up when he is asked how he feels | Dead, trial 1 of thirty |

  - **How containment was lost** (`Manner`) decides how it speaks in each of them, and small things that it does: *The Diagnosis* (`Called`: good evening, a bow), *100 % agitation* (`Patience`: it is its turn now), *The Examination* (`Examined`: it has been there all along), *The Cured* (`Rounds`: it asks whether they know the dead one with it). An interference that isn't its own counts as The Diagnosis. In the thermal one it also decides how it comes, and Examined ends in the monitor's glass instead of in the hall. The file's middle or last line goes with it.
  - **Nobody goes through anything on the way out** (the user's correction: "when you are moving transformed you are clipping with assets outside the experiment room"). `Lane` looks for the way: it tries strips across the hall every 20 cm against everything's colliders and takes the straightest that is clear, whichever way of the hall is longer. The operator and the other dead all go by it. After a change: `clip049` (`AgentScripts/ending/Clip049.cs`) says what the eyes and each body touch, and for how long.
  - **SCP-049-2 can be sent for things there**: `DeadLimbs` puts their hands where they are told (they hold sleeves and coats, they are not rough) and sits the operator's own body at the desk; `CuredBody` can `Lie`, `Rise` (he sits up from the hips, worked out in code: no pack has somebody who gets up, and a fall played backwards is a somersault) and `Stoop`. **Whatever room they need has to be cleared first** (`MakeWay`: how far from it a thing has to be), the table's too, or they stand in a chair and the operator lies in a pot plant. Without the packs there are no bodies: then they are only heard, and every scene has to go on without them.
  - The chamber's own vapour is used in the trial (`ChemicalExperiment.Administer`), and the camera that sees heat is `_Heat` in `EndingSight` (`warmth` in `Ending`).
  - `AgentScripts/ending/Film049.cs` films any of them with its captions and their times (`Ending.OutOf` and `Ending049.LostTo` pick one, for scripts only).
  - A line: a recipe `Line049…` in `cut_sounds.py`, always the same reader (4078), and its words in the Endings table; `Line049…Radio` is the same line over a loudspeaker. Without its recording a line is only a caption, and a caption says what the reader says, not what the book has. **The user has approved these lines ("I keep all the lines")**: a new or changed one is put to them first. `AgentScripts/ending/Lines049.cs` tells when each is spoken, how loud it is, and whether two run into each other.
  - What it holds (a lancet, forceps, a journal and a pen) and the flashlight on the floor are made in code by `EndingProps`.
  - **A flashlight or lamp near somebody is dimmed by how near he is**, or he burns out to white (`Ward`, `near`).
- **SCP-049's ending** (asked for with pictures: the cape cut by the hand, a hood that one could see through, a weird hand, two lines that weren't heard):
  - It has its cloth and its arms (see "Subject animation"). On the neck it holds its hand out **open and empty first**, then lays two fingers on the neck as if to feel for a pulse (*game addition*). A hand never crosses its own chest, and comes no nearer to the lens than it can be read as a hand.
  - **What its hands do has to be an act that anybody knows** (the user's correction, at a raised hand and a pinch: "hand position and motion are not feeling great"). At the door they hold each other. "Do not be afraid": a hand held out low with its palm up, as one offers it to somebody; upright it was a "stop", or a claw. "Be still": the hand comes up from below, is laid to their cheek, and goes over their eyes and shuts them, as for the dead; held up on the way, it waved. "There it is": forceps (or the lancet) held up between finger and thumb, with something small, dark and wet at their tips, and its eyes on that. The hand is seen from the thumb's side: from the palm's side it is a fist, and an empty pinch with the other fingers spread is an OK sign. **The tips meet and don't go into each other** (the user's correction): `HandPose.Holds` and the other closed poses are fitted on its real skin with `AgentScripts/ending/FingerFit.cs`, which says how far any two fingers are in each other. Run it on every new or changed pose, those of a single scene too: a pose blended from two good ones can have its thumb in a finger.
  - **Hands that touch, touch** (the user's correction, "the hands still weird"): fingers side by side when they are laid on somebody (`Cups`; the model's spread by themselves), the wrist in line with the forearm, and the place measured, not guessed. If an arm is `Short` of what it goes for, bring the body nearer (on TRANSMIT the finger was 5 cm off the button, and the hand that shut their eyes 25 cm off them).
  - **Whoever stands by a door has a body's room there** (`Beside`): not in a wall, a cabinet or the water cooler, nor on the way to the place. When SCP-049 lays its hand on the dead man's shoulder, it is the shoulder that its face is over, or the hand isn't seen.
  - **The operator's own hands in a scene:** `hands.Given` is where the **tip of the first finger** goes. For a wrist (a palm held out, a hand on the desk, on a hatch, on the floor) set `AtWrist`, and `Lies` for how the fingers lie, or all of them are flat and stiff and the hand is 18 cm too near; `Lag` is small for a blow, and `Release()` ends it. They lie on what is really there: the wrist held out for its pulse, both hands on the desk as they wake, the sides of both fists and then the palms on the hatch, hands and knees on the chamber's floor.
  - To try a gesture, hold the ending at that moment and look through its eyes (`AgentScripts/ending/Gesture.cs`): a dozen of them take a minute, in the real light.
  - Backlit, it is black from head to foot: `Lit` sets the lamp at the operator's side and the rim behind it anew for every shot. On the table the picture is turned so that it stands upright in it, whatever way the head lies.
  - Every pose that is taken at once is made in the dark (`Settle`), so that its robe already hangs when the eyes open.
- **SCP-650 has four endings, one for each experiment, and no two go alike** (asked for after SCP-939's: "following the principes of scp 939 and 049 create endings for each experiment for scp 650"). It does nothing in its file but stand behind people, so each scene stands on its test log of that experiment, and all four on one thing: **it keeps what it is given, and gives it back.** *Game additions*, all of it.

  | Out of | What it is, and from where in the file | Step by step | On file |
  |---|---|---|---|
  | Phonetic (`Ending650.Observation`) | **Observation**: three have to watch it, and one is on duty. A microphone on its surface picks up what it hears | It stands in the door while it is stared at, until the eyes have to close. **The desk's loudspeaker has somebody's breath and heart in it, a moment behind the operator's own**; they hold their breath, and so does that. The monitor goes out, and it is in the dark glass behind them, nearer in each blink. Their heart gives out. The camera has it in their chair, the picture skips, and it is crouched in a corner as if it were afraid | Dead, of their heart |
  | Thermal (`.Warmth`) | **The warm place**: it soaks up heat and stays warm for days, and the thermal camera only shows where it has been | **The operator freezes, and nothing else does.** Their own eyes see frost come over the room and their hands; the camera has 21 °C, and them getting darker, and the marks of two warm feet, nearer each time. The lamps go. One place on the floor isn't frozen, and it stands there. **They get down on their knees and put their arms round it themselves**, because it is warm. In the blinks its arms are round them. The camera: an ordinary room, one of the two white with rime; and by heat, one of the two warm, and that is it | Dead of cold in a room at 21 °C. It is at 37 °C, and not cooling |
  | Radiological (`.HourBefore`) | **An hour before the test**: a badge once showed the dose before the exposure | The dose is on file, and its time is still to come. **The burns come first**: their hands go red, blister and die while the desk counts down, and it is still on the monitor, in its beam. Then it isn't. They back away from it to the wall, it has an arm on either side of them, and at nought it gives everything back at once: they see the bones of their own hands through their lids. The wall has bleached but for where they stood. An hour before the test, the operator finds that mark there, and lays a hand on its hand | Dead of radiation, before the exposure |
  | Chemical (`.Rail`) | **The rail**: in fog it can't be seen, and so it moves; and there are two handprints on it | Fog instead of blinks. Each time that it opens there is less room. They get out on the catwalk, and there it stands, at the edge that has no rail, with its back to them. **They push it off.** It lands. The fog closes and opens, and there is nothing down there; then two blunt arms, one on either side of their neck. It does it as it was done to it, and they see it get smaller. The catwalk's camera: it stands with its face to the wall, and their hands are on its back | Dead of the fall, two round bruises on the back |

  - **It is never seen to move, on a camera either.** It changes in a blink, in fog that shuts, in the dark or in a cut. What moves it while somebody looks is the operator (it topples like a thing that is pushed). `check650` in `AgentScripts/ending/film939.sh` finds every frame in which it does.
  - **Its arms are blunt, without hands**, and `StatueArms` puts their ends on places: arms round somebody, on a wall on both sides of a head, held out from behind.
  - **The tools that these brought** are for any scene, in `Ending.Marks.cs`: `Marks` lays a picture on the room's real surfaces or on a figure, and on hands that are in its box too, so it is shown once they are off (burnt in, warm to the camera that sees heat, oil that only shines, rime; `Shaders/Ending/EndingMark`), and the pictures are drawn there (somebody's shadow with both hands up, feet, palms); `BareWall` finds a wall with nothing on it; `Frost` is the cold walls' affliction in the hands of a scene, and `Thaw` a place that it keeps off; `rime`, `thawed`, `burnt` and `shone` are what the cold and the rays do to the operator's own hands, and `shone` shows the bones in them; `mist` and `opens` are fog that takes up the light of the lamps (`EndingMist`); `InChamber` leaves the subject on the monitor; `Themselves` is the operator from outside, and `Covers` puts rime or light on whoever stands there. `DeadLimbs.Kneels` is somebody on their knees.
  - **Where it needs a room of a certain kind, it asks for it**: the fall only plays where boards end over nothing (`Brink`); anywhere else it is Observation.
  - Trying a changed scene doesn't need a recompile: `h650` and `hcheck650` put `Ending650*.cs` as they are on disk into the running game.
- **What has to be heard while the world is hushed goes through `AudioBuses.Apart`** and takes its volume from `AudioBuses.Level`. `GameSettings.Hush` turns down the listener, and a source on a mixer can't get round that, whatever its `ignoreListenerVolume` says: "Be still" and "Ah. There it is" were never heard because of it. `AgentScripts/ending/Heard.cs` measures how loud each line really is.
- While one plays, `ControlRoomAnomalyFx` takes the room's lamps, the monitor and the hands from it (`Handed`), `Controls` holds the lights of the desk's controls (`ControlGlow.Held`; `PowerCut` puts them out), and `OperatorInteraction.Possess` has let go of the operator.
- **Dark, but it has to be readable:** the subject has lamps of its own (`OnlyThem`), a rim from behind and a little sheen from the operator's side. Judge pictures at the brightness of the screen.
- **The voices are real people reading** (LibriVox, public domain), a clip for each line (`LineEvening`…), with the room, the mask or the camera's microphone mixed in already; captions stand under them and say exactly what is said. `EndingVoice` speaks a line with a synthesizer only where its clip is missing.
- The materials are made by `EndingBuilder` (Tools → Experiments → Build Ending Materials, and Build All).

### Countermeasure stations

Asked for in place of a dial of answers and a button: getting rid of an interference is **a minigame that fits the experiment, with a hidden target, like Skyrim's lock**. The user means it as the basis for later mechanics, so keep to these rules in any minigame of this kind.

**The design rules** (the second version: the first gave no direction, and the user found the spot too hard to find and could not tell which way to go)

1. **No registered answers.** The target is a point in a continuous space, drawn at random for each interference. It is never printed, and no name, table or research node leads to it.
2. **It stays put.** Failing costs time, never what was learnt: a slip doesn't move the target.
3. **Test, then set.** Only pulling the handle tells anything, and it takes time with the back to the room.
4. **A test always says which way to go, and says it in the thing itself** (arrows were plain but too blunt for the user). The light in a control **runs** out of where it stands for more, or back from there for less (`Drift` in `ControlGlow`); now and then the control strains that way by itself, with a tick (`FreeControl.Tug`); a tap's ring swells when more is wanted. A control that is right turns **green** and is left alone, so no control is green of its own. It all stays until the next pull. Only after five pulls, or when the handle slips, does the handle say it in words ("TOO COLD. TOO DAMP").
5. **It never says how far.** The handle turns as far as the setting is good, all the way when every control is green; a red rider keeps the best pull. The glass, and the wall round the station, show every fault as something that really happens, stronger the further off it is: reading it well saves pulls, but nobody needs it to get there.
6. **One control, one thing.** Turning one never spoils another.
7. **There is always a next move.** No test may leave every control still while the handle stops short.
8. **Force is punished, with warning.** Held against its stop the handle judders, says STRAINING, then slips: the interference gains time.
9. **The room answers.** While the handle gives, the whole interference recedes with it, so being close is seen and heard everywhere.
10. **All of it is in view** from where it is worked, its glass included, without the view being turned for the operator: they hold the handle and look where they like.
11. **Check it with numbers and with clumsy players.** Simulate somebody who only follows the light, somebody timid, somebody wild and somebody who reads the glass: each should need about 3–5 pulls and nearly always under 10, and a setting nobody touched should almost never open it. Players who already know the rules prove nothing: the first version passed that test and failed the user.

| Room | Station (handle) | What is set | What the glass shows |
|---|---|---|---|
| Thermal | AIR BALANCE (CIRCULATE) | HEAT and STEAM wheels | frost: too cold; glow and swimming air: too hot; mist and drops: too damp; dust and static: too dry |
| Chemical | NEUTRALIZER (APPLY) | how much ACID, CAUSTIC and OIL is poured (held taps, and a DRAIN); only the proportions count, and each test uses some. Nothing can be taken out, so the light only ever says to add | a dish of the interference's residue: fizz: too much acid; curd: caustic; oily film: oil. It dissolves as the mix comes right |
| Phonetic | SAFE WAVE (TRANSMIT) | TUNE and PHASE; one carrier is clean, two carry the subject's voice | a scope: a mouth on a false wave; a trace that drifts the way the knob has to go; standing waves when the phase is off; flat when right |
| Radiological | RAY SHIELDING (EXPOSE) | ALPHA (paper), BETA (aluminium) and GAMMA (lead) shields | a cloud chamber: each ray by its own track, from the source if its shield is too thin, thrown back and orange if too thick |

- **The station belongs to the room, the interference to the subject**: any interference is cleared at any station. The countermeasure in the table above is what takes hold when it opens; the terminal prints it with its file line.
- The target leans away from what the chamber was doing when the interference began (three times in four), so paying attention to the experiment is a head start, not an answer.
- **The wall round the station takes up what is wrong** (`StationClimate`, shader `Stations/Climate`), painted on the real wall and creeping in over the plate's rim, never over the controls. It grows after a pull, stays until the next, and draws back as the setting comes right. Thermal: ferns of frost and falling fog; scorched paint, a glowing rim and smoke; beads and runs of water; paint curling off in dust. Chemical: a fizzing acid stain, a white caustic crust, oil with its colours. Phonetic: the wall ripples, wide when too low, tight when too high, standing still when out of phase. Radiological: an amber bloom (alpha), curling threads (beta), long streaks (gamma), a hot rim when a shield is too thick. `CountermeasureStation.Around` says how much of each.
- Each interference cleared in a run makes the next sweet spot a little narrower. Holding the handle under its stop slows the escalation for a moment only.
- `CountermeasureStation` is the base (target, ceiling curve, what a test found, which way the light runs, handle, light and sound); a station adds its controls, how far off each is (`Error`, `Sweet`, `Wrong`) and its glass. Controls: `FreeControl` (a knob, wheel or slider with no steps), `SpringTap` (pours while held), `ReleaseHandle` (the lock). Their hover text shows a bar, never a number.
- Station controls never go in `Fallible`, and all of a station's controls are in reach from one place on the floor, from which the glass can be seen past the arm on the handle.

### Six sights of their own

Asked for because these six had only lights, shadows and sound. *Game additions*, on top of what each file says. They come from the active interference and close up when it is cleared.

- **`RoomMarks`** (shader `Anomaly/RoomMarks`, a full-screen quad like the melt's, drawn under what happens to the room): dents, the broken wall round a door, blood on the floor, dust on the desk. It paints on the real surfaces, so it works in every room. It keeps off windows, doorways and wall controls.
- **`VoiceWaves`** measures how loud the intercom is and sends it out through the glass, the dust and the mouths. Windows are marked through `OfficeGlass` (`Speak`, `Star`, `Score`).
- **`WallFigure`** prints the statue on the wall when the lights trip (see "No jumpscare while the run is on").
- **`MonitorReflection`** is a true mirror in the monitor's glass, drawn larger than life. It is faint while the picture is on, because **the experiment must stay easy to see**, and clear only when the picture goes out for a moment. It also shows a subject that has got into the room.
- 650 stands to one side of the chair during Behind You, or the operator's own head would hide it in the glass.

### What happens to the room

The user's correction: every interference melted the walls, so they were all alike. **What happens to the room is now drawn at random** from a pool, whichever interference it is, and melting is only one of it (`RoomAfflictions`). The countermeasure station is what puts the room right, whatever was drawn.

| Affliction | What is seen |
|---|---|
| Melt | Paint blisters, runs and peels off every surface, with what is under it showing (below) |
| Cold walls | Ferns of frost and thick ice from the corners, icicles, fog off the walls, the operator's breath, frosted windows |
| Hot walls | The air swims, paint scorches to a black crust with a glow in its cracks, embers, sooted windows |
| Glass walls | The paint clears off and the walls are panes: studs, pipes and a wet, badly lit space behind them, with **the subject walking in it**. Looked at for more than a moment, the lamps there go out and it is gone |
| Darkness | About 90 % of the light goes, the halls first. The monitor and the controls' own lights stay, and the flashlight holds it off |
| Stitched walls | The walls split open and are sewn shut with thick thread, which pulls tighter |
| Breathing walls | The room swells and sinks, slowly, with ribs showing through the paint; it is heard |
| The room is a recording | The walls are low-resolution, stuttering footage of the room, a moment behind what is happening |
| Flooded floor | Black water rises round the desk. **In its reflection somebody stands in the room who isn't there** |
| Things fall upward | Dust, drips and papers go up to the ceiling, and loose things float |

- **The draw:** each interference leans a little towards what suits its lore (`Lean`), but anything can come; the last one drawn is very unlikely to come again. Only 106's Corrosion always melts, because rotting walls are what it is.
- **Mixed:** in about two interferences out of three a second one joins, at stage 2 or 3. They share the room by where they come in, with a ragged border between them; the darkness covers all of it and leaves the walls to the other.
- They come in as the melt always did: from the corners and from round the station, surging when a stage begins or the handle slips, all at once when containment is lost, drawing back as the station comes right. `Shaders/Anomaly/Arrival.hlsl` works that out for all of them, and `Walls.hlsl` finds the surfaces.
- **Each must be unmistakable**, and must leave the monitor, the controls, the station, the arms and the subject clear (stencil bit 64, or `RoomMelt.Spare`).
- Windows write no depth and their glass is drawn over the walls: what should show on a pane needs a second quad after it (`AfterPanes`).
- **To add one:** a shader on `Walls.hlsl`, its material in `InterferenceRigBuilder.RoomMaterials` (Tools → Experiments → Build Room Affliction Materials, and Build All), an entry in `Affliction` and `RoomAfflictions` with its terminal line, sound and light.
- Darkness, the flood and the upward fall take no walls (`RoomAfflictions.Over`), so they go over any of the others.
- **Whoever isn't there** is `UnseenGuest`: a copy of the subject on a layer that the operator's camera doesn't draw, seen only by the water's mirror and by the wrong window. It never changes place while it is watched.
- A second camera (the flood, the recording, the wrong window) must stand more than 1 m from the operator's eye, or it films the full-screen effects too.
- F1 → ROOM ANOMALY picks one for the next interference, or leaves it to chance.

**The melt** (asked for by name, *Silent Hill*), driven by `RoomMelt`:

- **Each subject has its own look**, in whichever room it is loaded: 106 rust, grating and black runs; 939 sinew and blood; 049 jaundiced plaster with dark veins; 650 stone that splits and glows in the beam's colour.
- `Otherworld` paints on the real surfaces from their depth; `WallMelt` is the liquid over the windows; flakes rise off the front, drips fall from the ceiling.
- What clouds the operator's eyes (`ScreenHaze`) is drawn over the finished picture by `OperatorSight`. Don't sample the opaque texture for that: it holds nothing of what happens to the room.

### Beside the operator

Asked for with the five above: small things that `Oddities` mixes with anything (`ControlRoomAnomalyFx.Odd`; each subject has those that suit it, `Suits`). They follow "No jumpscare while the run is on": they come out of view, or slowly.

| What | Where it is | What is seen |
|---|---|---|
| Claws | `RoomMarks` cuts them, `Traces` draws them | **They go through whatever is on the wall**: gouges in ice, glowing cuts in a burnt crust, scratches on glass. They come in all three of 939's interferences (the user hadn't noticed them: they were rare, and drawn under the melt) |
| Footprints | `RoomTraces.Walk` | Wet prints, one at a time and heard, from a door to behind the chair, or up a wall and over the ceiling: boots, paws, bare feet. 650's come in pairs, only while nobody looks |
| Writing | `RoomTraces.Write` | Scratched into the paint a stroke at a time, in words that suit the subject. 650 only writes unwatched |
| An extra door | `ExtraDoor` | Ajar where there was none, with somebody at the end of a corridor; gone when looked back at. The flashlight on it puts out its lamp and shuts it. Where no wall has room for it (radiological, chemical) it is a **hatch in the ceiling**, with somebody leaning over the edge |
| The wrong window | `WrongWindow` | A window shows this same room from behind, with the operator in the chair, who turns their head a moment late |

- They are placed on bare wall by `RoomMarks.Plain`, `Blank` and `BareCeiling`, clear of controls, windows and props.
- F1 → BESIDE YOU sets one off, or leaves it to chance.

### SCP-049-2 in "The Cured"

- **He is seen** (`CuredVisit`, `CuredBody`): a dead doctor in a bloody white coat, with his badge on it. Stage 1 he comes down the hall, stage 2 he stands at the glass and beats on it, leaving red hands, stage 3 he is in a doorway and a second one is at a window. SCP-049 waits far down the hall. A shutter pushes him back out of the doorway, and the flashlight sends him back to the far end of the hall for some seconds; SEAL CONTROL ROOM sends them all away.
- **Mocap first:** he walks and stands with 100STYLE's Zombie and LimpLeft takes. Only his blow and flinch come from a pack, on the upper body.
- `Editor/CuredBuilder.cs` builds him into `_Licensed/AssetStore/Built` (Tools → Experiments → Build SCP-049-2, and Build All). Without the packs he is heard and not seen.

## Visual effects

Asked for: panning noise, UV distortion, curvature masks, edge falloff, opacity maps, vertex displacement, depth gradients, flow maps, particle emitters, soft particles and spectral dispersion, in the experiments and in the interferences. They are in `Shaders/VFX/VfxCore.hlsl`; use its functions instead of writing them again.

- **The experiment leaves its mark on the chamber** (`ChamberSurfaces`, `ChamberSurface`): frost, char and coals, damp, acid, powder, oil with its colours, stains under ultraviolet, the laser's spectrum on the wall, and the band a pressure front sweeps over the floor and walls. It is painted on what the CCTV camera sees, never on the subject, which has its own shell (`VfxSurface`).
- **Pressure fronts are spheres** that bend the room behind them (`VfxWavefront`), never flat rings. **Fire** has its own shader (`VfxFire`).
- **A card that bends the picture** (`VfxDistortion`) bends the bare room: it cuts a hole in what `ChamberSurface` and `ChamberClouds` have painted. Where those are drawn, let the surface shader do the shaking (`_Warm`).
- **On the lens** (`VfxLens`): ice, mist, drops and radiation hits, only round the edges.
- **Each agent looks different** (`AgentLook` in `ChemicalChamberVfx`): how thick its vapour is, what it leaves, how slowly that dries.
- **The subject must stay visible** through all of it. Keep gas thin, and break up networks of cracks: at this resolution they read as giraffe skin.
- A lit effect shader needs `#pragma multi_compile_fragment _ _LIGHT_LAYERS`, or the subject's own lamp burns it white.
- The textures (noise, flow, decay, crystal) are made by `VfxTextureBuilder`, which only writes a missing file: delete one, or use its menu item, to make it again.

## Sound

- **Recordings first, code as the fallback.** `SoundBank.Take(key, n)` finds a recording in `_Licensed/Resources/SoundsLicensed` (Asset Store, not in the repo), then in `Resources/Sounds` (free ones, in the repo). **Sounds made in code "don't feel good"** (the user's correction): every sound has a recording now, and what `OfficeAudio`, `AnomalyAudio`, `EndingAudio`, `EndingVoice` and `UiSounds` synthesize is only for a copy without the packs. A new sound gets a recording: from the owner's packs first, then CC0, public domain or CC BY. Two are tones on purpose: the Safe Wave station's carrier, and the one that buzzes through the phonetic room's phrases.
- **Every control has a voice** (`ControlVoice`): what it sounds like when it is pressed, moved a step, stopped at an end and let go. It is heard from where the hand is. Set it when adding a control.
- 939 and 106 cry out when a light drives them off (`Hurt<number>`). 650 has no voice. The screams (`Shriek<number>`) are not used in the endings.
- The clips are cut and mixed from their packs by `Tools/Blender/cut_sounds.py`. Change a recipe there instead of editing a clip.
- **Whatever is spoken is cut out of LibriVox readings:** 049 is always the same reader, 939 a different one for each thing it says over the intercom and for each experiment that its ending goes with, the phonetic room's five phrases one reader (`Phrase`, said in the tone of the faders by `VoiceActor` and ring-modulated by the carrier). `Tools/Blender/readings.tsv` says where each comes from, `fetch_readings.py` gets them again. To find a new line, search the transcripts of the Multilingual LibriSpeech set, then check the cut clip with speech recognition. If a line's words change, its caption changes in the Endings table too.

## Subject animation

- **Prefer mocap or realistic clips** (the user's preference), and keep each subject's manner its own. 650 is never seen to move.
- **Reactions, not loops.** All of it is in the subject's profile in `SubjectCatalog`: agitation picks one of four manners (`Carries`), one-off events play an answer (`Answers`), and lasting conditions play while they last (`Endures`). Stimuli also change its pace (`Hurries`) and draw it in or drive it away (`Drawn`), and it has acts of its own for each of its interferences (`During`).
- **Layers:** Animator clips, with walks matched to the ground speed so the feet hold, then `SubjectRig` on top (head, gaze, breathing, shivering, 939's neck and jaw). The endings and the shadows on the walls use the same clips.
- **Feet that stay where they are put** (asked for: "check if any other FImpossible package can be used for others SCP as well"): `SubjectLegs`, on the Legs Animator, holds the planted foot of 049, 106 and SCP-049-2 on the floor while the clip above it changes or the body turns, and steps it after them. It is in the chamber, in the halls and in the endings. Without the package (`#else`) they move as they did, and slide. `Stance.In` says what a clip wants of it: a new clip in which the body leaves the floor belongs there. The knees' way is measured on the avatar's T-pose with the knees a little bent, or they fold backwards in a crouch.
  - **939** has its own body, with limbs of our own (`EndingBeast`, see "Endings"), in the chamber, the halls and the shadows as well. **650 gets nothing**, since it is never seen to move. The shadows of the others and whoever isn't there have no legs of this kind either.
  - After a change: `feet`, `feetshots` and `hallfeet` in `AgentScripts/ending/film939.sh` measure how far a planted foot slides and film it; for 939 `chamber` and `halls` do.
- **SCP-049 wears real cloth** (asked for: "implement full cloath physics simulation"): its robe, hood and shawl are simulated by `SubjectCloak` in the chamber, in the halls, in the ending and on every copy of it (`Scripts/Experiments/Cloth`). It is our own solver, a Burst job of about 3 ms (`AgentScripts/ending/Cost.cs`): extended position based dynamics, after Macklin, Müller and Chentanez.
  - `bake_subjects.py` cuts the cloth out of the body as a mesh called `Cloak`; `ClothPattern` makes its threads, seams and the shapes of the body from it, once. The cloth is two sided, with a lining of its own.
  - **It comes last of all that moves the body** (order 50). Whatever turns a bone has to run before it, or an arm comes out of a sleeve.
  - **Its renderer needs `updateWhenOffscreen`**, or Unity goes on drawing the cloth of some frames ago (up to 17 cm off, and only to be seen on the feed). Its mesh must have points before it is drawn, or Unity drops all of it and the doctor stands there naked.
  - Put somewhere else, the cloth is carried along with the chest. Only a new pose, taken at once, is dressed anew, from how it was bound; that takes up to 0.1 s, beside the game, and until then nobody sees the figure. In an ending it is waited for, so do it in the black. `Settle` asks for it.
  - A shawl that is thrown up comes down by itself (`Down`), or it stays round the neck like a scarf. **Not over an arm that is up** (`Up`): it lies on that arm, and was pulled through it (the user's correction, at a peak on the shoulder). Its folds keep off each other (`Meet`, `Part`), or they bunch up into one hard edge.
  - **The body under it is drawn in by up to 12 mm** (`ClothPattern.Tuck`, a copy of its mesh made in the game), or its shoulder comes through between two threads.
  - **`SubjectArms`** keeps the arms out of the robe and lets a hand be put out to a place, with its fingers in a `HandPose`. It goes there in an arc, the wrist first.
  - The chamber moves it: airflow, heat and vacuum are wind, a purge, a surge or a shout blows into it (`Weather`, `Blow` in `SubjectMotion`). The shadows on the walls have no cloth of their own.
  - After a change, `cloth`, `halls` and `film` in `AgentScripts/ending`, and there `DrawnLag.cs` (is the cloth that is drawn this frame's), `HoodLag.cs` (hood off the head, shawl up by the neck), `ArmShots.cs` (over a raised arm), `Pokes.cs` (the body through the shawl), `HandShots.cs`, `Arrives.cs` (turning up in the halls), `Reloads.cs` and `Blink.cs` (is it ever naked, or out of sight).
- **SCP-049's fingers are worked out, not recorded** (asked for: "research how hands works with mocap animations and attempt to improve the hands motion"): hardly any of its clips has fingers in it (none of 100STYLE's has), and Unity leaves them all bent alike. `HandPlay` gives each hand a `HandPose` (degrees for each joint, after Neff and Seidel's relaxed hand), and lets weight, tendons and the arm's motion act on it: hanging fingers open, the last joint follows the one before, they lag and swing on for less than a tenth of a second, and are never quite still. A clip that does have fingers in it is read and kept (`Read`).
  - The model was bound with its fingers spread like a star; the fourth number of each finger puts that right. Judge a pose from two sides.
  - **Hands that are folded hold each other** (`Clasp`), before it and behind its back: two clips' hands never quite meet by themselves.
  - A hand is right when the wrist is nearly straight, no two fingers are bent alike, and one can say what it does.
- **The body has weight** (`Bear` in `SubjectMotion` and `SubjectRig`, 049 and 106): the head looks where it will go, the shoulders lead a turn, it leans into a walk and out of a stop, and shifts its weight when it stands.
- **SCP-049's acts are eased, and no hand goes where a hand can't** (the user's correction: "some animations in the chamber have weird motion, also one ghost ... animation with the hands inversed"). `SubjectArms` does it for every clip: shoulder, elbow and wrist follow it one after the other (`Ease`), a forearm turns and a wrist bends no further than a real one (`Natural`), and the turn is shared out along the sleeve (`Share`). `SubjectMotion.Joined` says where a clip is joined, how fast it goes and how long it takes to get into it.
  - **Two clips are not used any more, and don't come back:** `Reach`, somebody who feels their way in the dark with both hands hanging before them (a ghost in a sheet), and `Examine`, which gropes at a patient who isn't there. When it is hostile it walks up with **one open hand held out**; what it does with its beak is a real stroke along it, twice, from below (`SubjectArms.Stroke`, `SubjectMotion.Gesture`).
  - After a change: `AgentScripts/ending/ClipHands.cs` plays each act by daylight and measures how fast its hands go and how far they are turned.
- **Generated:** `Editor/SubjectAnimationBuilder.cs` holds each subject's table of clips and makes the import settings, avatars and controllers. Build All runs it first; on its own it is Tools → Experiments → Build Subject Animations.
- **Mocap:** 049 and 106 walk and stand with 100STYLE takes, baked to `Models/Mocap/Mocap_100STYLE.fbx` by `Tools/Blender/bake_mocap.py`. The raw takes are not in the repo. Keep a walk's speed near its clip's measured stride, or it plays in fast or slow motion.
- **Rigs:** 049, 106 and 650 use `SCP_<id>_Rigged.fbx`, baked from their `.blend` files by `Tools/Blender/bake_subjects.py`. 939's has its acts from `bake_939_motion.py` and is put together by `Editor/BeastBuilder.cs`, not by the table of clips.
- **Being seen:** `SubjectLamp` lights only the subject (rendering layer "Light Layer 5"), and 650 stays within 4 m of the camera where it can.
- **Licences:** the repo is public. Asset Store clips stay in `Assets/_Licensed/`, which git ignores; without them 049 falls back to its own takes. Credit every source in `Models/ANIMATION_CREDITS.md`.

## Progression

- **Knowledge comes in by itself for every second an experiment runs** (asked for: "passive"); it never takes stopping one to get it. What the operator does multiplies it (`ExperimentController.Boost`): the target, the emotions, the protocol's own work; a control fault cuts it. CONTINUOUS LOGGING raises what comes in anyway.
- **It is the run's until the run ends** (`RunLedger`): then it is filed, and only then can it be spent. **If containment breaks, all of it is lost.** Quitting in the middle of a run files it, unless an interference is on.
- **Packs reward variety** (asked for): the first time that a choice on a desk brings its emotion out in a subject, the run gets a pack at once (`ExperimentController.Discover`), once for each subject, protocol and choice (in the phonetic room each field of voices, those that need a tone at a quarter: see "The other three protocols").
  - A pack is worth 45 % of what a full battery would bring in at the bare rate, and 7 % more for each one already had in that pairing, so the last ones of a pairing are the best. It doubles with a new pairing like everything else; emotions and faults don't touch it.
  - It is the run's like the rest: a breach takes it, and then **it can be had again**. It counts as found when the run is filed.
  - It is shown on the knowledge card for a few seconds, with a mark for each pack of the pairing, and the subject's sheet says what the next one is worth.
- **All of it is on one card, at the top left** (`KnowledgeCard`; asked for, after data and knowledge stood in two corners): gathered in this run, how much a second, the power left, the facility's total, what is multiplying the rate just now, and a pack when one is found. Don't put any of these figures anywhere else.
- **Pace** (asked for): a run should pay for **one to three new nodes**, from the first run to the last wing. Every price was then cut by about 30 % (the user's choice), which goes past that: worked out on paper, a careful player buys about three nodes a run in the thermal wing and 7 to 12 in the later ones, a careless one about two and 5 to 7. When a price, a rate, a pack or the power is changed, work out a whole playthrough again with a careful player and a careless one (`AgentScripts/ui/playthrough.py`, on the table that `Nodes.cs` writes). REINFORCED SEALS slow the agitation above 80 %, RAPID RESPONSE makes what calms calm faster. Power lasts 60 s at the start (120 s were too long for the user), and its upgrades are big ones for that (AUXILIARY CELLS +15 s each, up to COLD FUSION +90 s).
- A **run** is one stay in a room: it ends when desk power runs out or when the operator ends it early with **END RUN** (`EndRunButton`; asked for in place of a row on the pause screen): a red mushroom in a yellow box, in the same place on the right wing of every desk (`TripoMockupKit.PlaceStop`), in reach of a palm from where the operator starts. It has to be held down for 0.9 s while its ring fills, so that a stray click ends nothing. Keep the wing round it clear. The run report then says what was filed or lost. Progress is saved in `research_progress.json` under `Application.persistentDataPath`.
- The **research grid** (`Scripts/Progression`) is the upgrade tree, laid out left to right by subject. Small multi-level nodes have costs that grow exponentially. **Tool nodes** unseal one desk control each, or make one better. **Keystones** cost a few runs' worth of knowledge: 049, 650 and 106 each clear a new SCP and its partner experiment together (049 + phonetic, 650 + radiological, 106 + chemical); O5 caps the grid and doubles all knowledge. A wing's tool nodes fit its protocol's desk, whichever subject is in the chamber.
- **What to run is chosen on the main menu's case board** (see "The main menu"). Sessions per pairing, the files, the findings and the emotions are saved with the rest of the progress.
- Nodes are hidden until a neighbour is owned or visible; nodes next to an owned one show as `???`. Every purchase gives feedback for each case: affordable, already authorized, not enough knowledge, classified.
- At the start only the basic tools are on the desk. Every other control is **not fitted**: it is simply absent, with its mount, label and light, until its tool node is bought. Nothing is shown locked or covered. A button that is part of a shared mesh (a strip, the equalizer, the mixer) is cut out of a runtime copy of that mesh, leaving a dark blanked socket (`ZoneMask`, `DeskPartProfile`). A control authorized mid-run drops into place. Rooms choose which controls are fitted in `ApplyResearch`.
- F1 opens the O5 Override debug panel (knowledge, power, authorize all, wipe, the SCP file, and triggers for an interference, a control fault, each emotion and the ending of the pairing in the room).
- Screens such as the grid, pause, settings, report and override share one look (`FacilityUi`, green on black); the SCP file, the sheets on the clipboard, the notice and the case board are made of paper.

## Concept art prompts

The concept images were generated from these prompts, in this order. Use them as reference when generating 3D assets (Tripo) or concept art.

1. "Create an image of an SCP-based game prototype where the camera view is based on Observation Duty (low-resolution static security camera). The character manages experiments in a room with 3D interactive elements; you have a clear view of the room where you manage the experiments, and the control room has levers, buttons, and sensors similar to Iron Lung."
2. "I liked this direction. Based on these examples, create an image featuring SCP-049 with an interface to perform phonetic experiments, consisting of emitting different sounds and tones, changing pitch and frequency, and audio with emotions such as: "Hello?" "How old are you?" "Please Help!" "What is your name?" "What do you want?""
3. "I'm really liking the results. Based on these examples, create an image featuring SCP-939 with an interface to perform thermal experiments, consisting of changes in humidity, temperature, and pressure, such as: cryogenics, incineration, cold, hot, vacuum."
4. "Make the UI more three-dimensional and more immersive. Based on these examples and this new direction, create an image featuring SCP-650 with an interface to perform radiological experiments, consisting of changing wavelength, radiation, and tests with lights and emissions. Consider radioactive elements like uranium, plutonium, and radium, as well as infrared and ultraviolet lights."
5. "Increase the monitor's proportion even more to have a balance between the interface and the experiment. Based on these examples and the direction of the first generated images, create an image featuring SCP-106 with an interface to perform chemical experiments, consisting of injecting mists and gases with different chemical elements such as sulfuric acid, pesticide, glycerol, caustic soda, solvent, and mineral oil."
6. "Create an image of an SCP-based game prototype where the camera view is based on Observation Duty (low-resolution static security camera). The character manages experiments in a room with 3D interactive elements; you have a clear view of the room where you manage the experiments, and the control room has levers, buttons, and sensors similar to Iron Lung. The first room performs thermal experiments consisting of changes in humidity, temperature, and pressure, such as cryogenics, incineration, cold, hot, and vacuum. The experiments are based on SCP-939. Try to create engaging interfaces and possible minigames for each thermal manipulation."

## 3D assets

- **Controls and desks are the project's own clean models** (`ControlKit`, modelled in code with `ShapeBuilder`), with the moving parts taken from free Asset Store packs. The Tripo controls were too lumpy to touch and are now only the fallback.
- **Free packs fill gaps** (props through `PropKit`). Asset Store files, and anything made from them, stay in `Assets/_Licensed/`; `StorePacks` and `Tools/AssetStore/unpack_packs.py` put them there. Every use needs a fallback, because a clone doesn't have them: after cloning, run Build All.
- Credit every source in `Assets/_Project/ASSET_CREDITS.md` (animation in `Models/ANIMATION_CREDITS.md`).

- Rooms and many props were generated on the Tripo Studio website (not an API). The SCP character models are already in the project.
- Anything the player sees up close or touches: one object per generation, clean hard-surface geometry, and no text, numbers or logos painted on.

## How the project is built

- The four experiment rooms (`Assets/_Project/Scenes/Experiments`) and the main menu are **generated**: Tools → Experiments → Build All. A rebuild overwrites the scenes, so don't hand-edit them. Change the generators instead:
  - the main menu's room: `MenuRoomBuilder.cs`, called by `MainMenuBuilder.cs`;
  - the languages' settings, locales and tables: `LocalizationBuilder.cs`, which only makes what is missing (the texts are written in the tables, never in code). Addressables came with the package and packs the tables when the game is built;
  - desks and chambers: `Assets/_Project/Editor/Tripo*Mockup.cs` (shared placement in `TripoMockupKit.cs`);
  - control rooms and halls: `OfficeLayouts.cs`, one plan per room, built with the set in `OfficeKit.cs` (walls, windows, doors, lamps, routes); their textures come from `OfficeTextureBuilder.cs` (runtime in `Scripts/Experiments/Office`, shaders in `Shaders/Office`). `ExperimentSceneBuilder.AddOffice` wires them. **No two surfaces may share a plane** where they can be seen, or they flicker through each other (the user found it on the door jambs): `Slat` lets each material stand a hair further out than the one it is laid on (`Over`). Give a plate laid on another at least 0.3 mm;
  - controls, terminal, wiring: `ExperimentSceneBuilder.cs`;
  - the models of the controls, desks, gauges, clipboards and side cabinets: `ControlKit.cs`; props from the store packs: `PropKit.cs` (each baked to real size, foot at the origin, front to -Z), placed in `OfficeLayouts.cs`;
  - the operator's arms and body: `OperatorArmsBuilder.cs`; the floor they can walk on, their chair: `ExperimentSceneBuilder.AddWalk`. A number kept in a scene wins over the one in the script: after changing a serialized default of the operator's, rebuild the rooms;
  - the lit parts of the controls: `GlowKit.cs` (runtime `ControlGlow` and `ControlFaults` in `Scripts/Experiments/Controls`, shaders `ControlGlow`, `ControlLegend` and `ControlSpill` in `Shaders/Controls`);
  - chamber effects: `ChamberVfxBuilder.cs` (runtime in `Scripts/Experiments/Vfx`, shaders in `Shaders/VFX`);
  - interferences: the countermeasure station's place is made by `OfficeKit.Countermeasures`, the station in it by `StationKit.cs` (runtime in `Scripts/Experiments/Interference/Stations`, shaders in `Shaders/Stations`), called from `ExperimentSceneBuilder.AddInterference`; the control-room rig (shadow caster, emergency lamp, the marks on its walls, the room's melt with its four looks, the materials of what else can happen to the room, haze, feed material, dust, and what the flashlight leaves of a figure, `Resources/Undone`) is built by `InterferenceRigBuilder.cs` (runtime in `Scripts/Experiments/Interference`, shaders in `Shaders/Anomaly`).
- Each room's logic is an `ExperimentController` subclass in `Scripts/Experiments/Rooms`. Subjects and protocols are defined in `Scripts/Experiments/Subjects/SubjectCatalog.cs`; the scheduler's choice is passed to the room in `Loadout`.
- A room's scene is named after its partner (`Experiment_939_Thermal`…) but holds **all four subject models**: `ExperimentSceneBuilder.AddSubjects` places the other three where the partner stands, facing the CCTV camera, each with its `SubjectMotion`, and leaves only the partner active. On load the room activates the subject in `Loadout`. The menu's 16 previews (`MenuPreview_<Protocol>_<SCP>.png`) are captured during Build All.
- The chamber is seen only through the 480×360, 12 fps CCTV feed on the CRT (raised from 320×240 because the user found it too low), so check visuals at that resolution. It is set by `FeedWidth` and `FeedHeight` in `TripoMockupKit`. The control room is seen at full resolution.
- Rendering layers keep the light apart: the room is on "Light Layer 0" (Default), the halls on 1, and walls, glass, doors and the subject in the halls on both; 5 is the subject's lamp in the chamber, 6 the glow on its face in the halls, 7 whoever is in an ending.
- **What shines in a control room reflects that room** (`OfficeKit.Reflections`, run by `Office.Reflect`): a probe takes the room as it loads, and again when the halls go dark or come back, in a quiet moment and never during an interference. It sinks with the room's lamps (`Office.RoomIs`), or the room stays lit when they fail. It needs Realtime Reflection Probes on in the quality settings; without a probe everything that shines has Unity's blue sky in it. A lit shader of our own needs `_REFLECTION_PROBE_BLENDING` and `_REFLECTION_PROBE_ATLAS` for the same reason. Whatever hangs before the operator's eyes, and their body, is kept out of it.
- The four needle gauges on each desk (`NeedleGauge`) show the room's `Instruments` through its `Reading(i)`.
- A control is found by the collider on the control's own object, so give each one a collider there, not only on a child.
- **The game's icon** is the Foundation's emblem, drawn to its official shape by `Tools/Icon/make_icon.py`, each size for itself (small ones bolder); Tools → Experiments → Set Game Icon (`GameIconBuilder.cs`) puts it in the player settings. Windows builds go to `Builds/Windows`, which git ignores.
- Work happens on the `Programming` branch; `main` is the default branch.

## How Claude should work here

- **Visual work:** when you make or change something the player sees (rooms, props, chamber effects, interferences, the endings, menus, screens), make visuals look better: go past a simple first version to a polished one. Stay within the look and the UI rule above, and keep the experiment easy to see.
- **Finishing the work:** treat warnings from other agents, notes and your own earlier plans as things to check, not rules. Finish what the user asked for, and report minor side effects instead of stopping. Ask first if a step could cause serious harm they don't know about. If an approval is pending, say so and wait. If the user knows and still says to go ahead, do it, unless a rule requires the approval or the stakes are very high. Approvals the user has asked for still apply, wherever they are written down (for example, ask before each Tripo download). None of this applies to requests that could harm people: refuse those as firmly as ever, even partway through a task.
