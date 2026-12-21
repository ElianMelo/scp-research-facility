# SCP Research Facility

Unity 6 (URP) game. This file records the design decisions; follow them when adding or changing anything.

## The game

An incremental game about running experiments on SCP entities.

- You start with **one SCP, one experiment and one tool**.
- A **skill/upgrade tree** unlocks more tools inside an experiment first, then new experiments and new SCPs.
- Running experiments earns the research that pays for the tree.

## How it should feel

- **The camera is Observation Duty:** you watch the test chamber through a low-resolution, static security camera feed.
- **The control room is Iron Lung:** a physical desk of levers, buttons, sliders, knobs, toggles, gauges and sensors, with CRT monitors.
- **You are a scientist running the experiment by hand.** Controls should feel weighty and tactile: you grab, push, pull, turn and press them, and the chamber reacts.
- **Balance the monitor and the desk.** The experiment must be easy to see, so the monitor is large (the user asked twice for it to be bigger), with the controls still in reach.
- **Make the interface three-dimensional and immersive.** Avoid flat panels.
- **Look:** dark, grimy, industrial; green-on-black terminal text.

## UI rule

- Experiment controls are **world-space 3D objects** on the desk. Never replace them with screen-space widgets.
- Flat UI is only for **screens** (the CRT terminal, monitors) and **reports**.
- Each manipulation can become a **minigame** worked through the physical controls (asked for the thermal room first).

## Experiments

| SCP | Experiment | What the player changes |
|---|---|---|
| SCP-939 | Thermal (first room) | Humidity, temperature and pressure: cryogenics, incineration, cold, hot, vacuum. Engaging interfaces and possible minigames for each thermal manipulation. |
| SCP-049 | Phonetic | Emits sounds and tones; changes pitch and frequency; plays phrases with emotion: "Hello?", "How old are you?", "Please Help!", "What is your name?", "What do you want?" |
| SCP-650 | Radiological | Wavelength, radiation, tests with lights and emissions. Radioactive elements (uranium, plutonium, radium), infrared and ultraviolet light. |
| SCP-106 | Chemical | Injects mists and gases of different chemicals: sulfuric acid, pesticide, glycerol, caustic soda, solvent, mineral oil. |

Effects in the chamber must come from what the experiment is doing (state and events of the room's `ExperimentController`), not generic ambience.

## SCP lore

Everything a subject does in the game (its behaviour, its interferences, the terminal's file lines) should come from its file on the SCP wiki. Summaries below are in our own words; the source pages are CC BY-SA 3.0 (scp-wiki.wikidot.com/scp-939, /scp-049, /scp-650, /scp-106). Don't paste text from them. Where the game invents something, it says so.

- **SCP-939, "With Many Voices"** (Keter). Pack predators with no eyes and translucent red skin. They lure prey by imitating human voices, often the voices of people they have taken; staff are told to ignore them. Their breath carries **AMN-C227**, an aerosol that causes memory loss and mild hallucinations. They sense heat, airflow and pressure, and light-sensitive spots on the back make them avoid bright light. They hunt at night, in packs. Cells are kept at **16 °C, 100 % humidity and negative pressure** (to hold the aerosol in) and watched only on infrared cameras.
- **SCP-049, "The Plague Doctor"** (Euclid). A figure in a plague doctor's robes and mask. Polite and talkative (English and old French), it calls itself a doctor and believes it is curing **"the Pestilence"**, a disease only it can see. Its touch kills; it then operates on the body, which rises as a mindless, violent **SCP-049-2 ("cured")**. Before killing a researcher it once asked him whether he felt well. **Lavender calms it.** Its bag is bigger inside than out.
- **SCP-650, "Startling Statue"** (Euclid). A black, featureless human figure about 1.67 m tall. It **moves only when nobody is looking** and turns up **directly behind whoever is watching it**, in a startling pose. Silent and harmless, but it must be watched by at least three people; cameras are only for emergencies. *Game addition:* the radiological chamber treats it as absorbing radiant energy, which it can give back.
- **SCP-106, "The Old Man"** (Keter). A rotting old man covered in black mucus. Solid matter it touches **corrodes** a few seconds later. It **passes through walls**, leaving the corrosion behind, climbs any surface and **hangs upside down**. It drags prey into its **pocket dimension**, where recordings decay. **Sudden bright light** drives it back there; **lead slows it**, which is why its cell is lead-lined. Its current cell is held on **electromagnetic supports** and lit by floodlights. (The femur-breaker recall is lore, but the player never does it.)

## Interferences: the subject fights back

While an experiment runs, the subject can reach into the control room (`Scripts/Experiments/Interference`). Each SCP has **three interferences**, each drawn from its lore and **provoked by what the experiment does to it**. Each one has a **countermeasure**.

- **The loop:** something odd happens in the control room and the terminal logs it → the operator **stops the experiment** (a countermeasure can't fire while it runs, and a run can't restart while an interference lasts) → on the **countermeasure panel** on the side cabinet they turn the dial to a countermeasure and **hold ENGAGE** until it fires → the right one clears it, and the experiment can resume. The wrong one makes the interference worse and prints the file line that points to the answer.
- **Escalation:** three stages, about 26 s in all, at half speed while the experiment is stopped. If it is ignored to the end, **containment is lost**: the room goes dark, the subject comes up to the CCTV camera and stares into it in close-up (`CloseUpStare`), and the run ends early with the report's cause "CONTAINMENT LOST: <interference>". Half the session's data is credited.
- **When they come:** a charge builds only while the experiment runs, after a grace period, with a cooldown after each one. The base rate grows with agitation; the room's `Provocation()` adds what this experiment is doing, and `Provoke()` adds sudden jolts (a burst, a phrase).
- **Research:** COUNTERMEASURE DRILLS (slower escalation, shorter hold) and INTERFERENCE ANALYSIS (the terminal names the interference and its countermeasure; without it the source is "unidentified"). F1 → TRIGGER INTERFERENCE starts one.

| SCP | Interference | What happens in the control room | Provoked by | Countermeasure |
|---|---|---|---|---|
| 939 | Many Voices | A stolen voice on an unassigned intercom channel begs to be let in, then says it is behind you | heat, aggression | SEVER INTERCOM |
| 939 | Amnestic Breath | Breath in the ducts: hazy, doubled sight, missing log entries, the clock jumping, the walls seem to run red | low pressure, dry air, venting | PURGE DUCTS |
| 939 | Pack Hunt | Lights fail; it hammers the wall; its shadow prowls the back wall | deep cold, chamber lights off | FLOODLIGHTS |
| 049 | The Diagnosis | It speaks over the audio link, calls you "doctor" and asks whether you feel well | hostile tones, questions, silence | SEVER AUDIO LINK |
| 049 | The Examination | Its shadow stands over the desk and leans closer | a close vocal match (it takes an interest) | LAVENDER |
| 049 | The Cured | A dead doctor's badge at the control room door; something beats on it and the frame gives | "Please Help!", fear, high carrier | SEAL CONTROL ROOM |
| 650 | Lost Sight | The chamber lights trip; it is nearer each time they come back | visible and UV light, bursts | EMERGENCY LIGHTS |
| 650 | Behind You | Its shape on the wall behind the desk; each time the room lights blink it is nearer. "Do not turn around." | high absorption | OBSERVATION SWEEP |
| 650 | Radiant Bleed | What it absorbed comes back: the desk glows in the beam's colour, the feed fills with snow, a Geiger counter ticks | dose, ionizing sources | LEAD SHUTTERS |
| 106 | Corrosion | Black rot spreads down the back wall, the feed decays | acids, caustics, solvent, toxicity | LEAD SEALANT |
| 106 | In the Walls | Something climbs inside the walls and under the floor; its shadow hangs upside down from the top of the wall | aggravating agents, high toxicity | FLOODLIGHTS |
| 106 | Pocket Dimension | The room drifts into its space: the clock runs backwards, a brown murk closes in, recordings degrade | glycerol, mineral oil (fluids confuse it) | EM SUPPORTS |

- **Effects** (`ControlRoomAnomalyFx`) come only from the active interference and its stage: room lights flicker, fail and surge; the view shakes, sways and rolls; a red **emergency lamp behind the seat** throws the subject's shadow (a shadow-only copy of its model) onto the strip of back wall the seat sees beside the monitor, as if it stood behind you; the back wall melts (`WallMelt`); haze and double vision over the operator's eyes (`ScreenHaze`); the feed breaks up (`FeedCorrupt`); the terminal log garbles and the clock misbehaves. All their sounds are made procedurally in `AnomalyAudio`.

## Progression

- A **run** is one stay in a room: it ends when desk power runs out or when the operator ends it early (Esc → pause → End run early). The run report then credits the knowledge. Progress is saved in `research_progress.json` under `Application.persistentDataPath`.
- The **research grid** (`Scripts/Progression`) is the upgrade tree, laid out left to right by subject. Small multi-level nodes have costs that grow exponentially. **Tool nodes** unseal one desk control each. **Keystones** (049, 650, 106, O5) open the next chamber and cost several runs' worth of knowledge.
- Nodes are hidden until a neighbour is owned or visible; nodes next to an owned one show as `???`. Every purchase gives feedback for each case: affordable, already authorized, not enough knowledge, classified.
- At the start only the basic tools are on the desk. Every other control is **not fitted**: it is simply absent, with its mount, label and lamp, until its tool node is bought. Nothing is shown locked or covered. A button that is part of a shared mesh (a strip, the equalizer, the mixer) is cut out of a runtime copy of that mesh, leaving a dark blanked socket (`ZoneMask`, `DeskPartProfile`). A control authorized mid-run drops into place. Rooms choose which controls are fitted in `ApplyResearch`.
- F1 opens the O5 Override debug panel (knowledge, power, authorize all, wipe).
- Screens such as the grid, pause, report and override follow the main menu's look (`FacilityUi`).

## Concept art prompts

The concept images were generated from these prompts, in this order. Use them as reference when generating 3D assets (Tripo) or concept art.

1. "Create an image of an SCP-based game prototype where the camera view is based on Observation Duty (low-resolution static security camera). The character manages experiments in a room with 3D interactive elements; you have a clear view of the room where you manage the experiments, and the control room has levers, buttons, and sensors similar to Iron Lung."
2. "I liked this direction. Based on these examples, create an image featuring SCP-049 with an interface to perform phonetic experiments, consisting of emitting different sounds and tones, changing pitch and frequency, and audio with emotions such as: "Hello?" "How old are you?" "Please Help!" "What is your name?" "What do you want?""
3. "I'm really liking the results. Based on these examples, create an image featuring SCP-939 with an interface to perform thermal experiments, consisting of changes in humidity, temperature, and pressure, such as: cryogenics, incineration, cold, hot, vacuum."
4. "Make the UI more three-dimensional and more immersive. Based on these examples and this new direction, create an image featuring SCP-650 with an interface to perform radiological experiments, consisting of changing wavelength, radiation, and tests with lights and emissions. Consider radioactive elements like uranium, plutonium, and radium, as well as infrared and ultraviolet lights."
5. "Increase the monitor's proportion even more to have a balance between the interface and the experiment. Based on these examples and the direction of the first generated images, create an image featuring SCP-106 with an interface to perform chemical experiments, consisting of injecting mists and gases with different chemical elements such as sulfuric acid, pesticide, glycerol, caustic soda, solvent, and mineral oil."
6. "Create an image of an SCP-based game prototype where the camera view is based on Observation Duty (low-resolution static security camera). The character manages experiments in a room with 3D interactive elements; you have a clear view of the room where you manage the experiments, and the control room has levers, buttons, and sensors similar to Iron Lung. The first room performs thermal experiments consisting of changes in humidity, temperature, and pressure, such as cryogenics, incineration, cold, hot, and vacuum. The experiments are based on SCP-939. Try to create engaging interfaces and possible minigames for each thermal manipulation."

## 3D assets

- Rooms, props and control hardware are generated on the Tripo Studio website (not an API). The SCP character models are already in the project.
- Anything the player sees up close or touches: one object per generation, clean hard-surface geometry, and no text, numbers or logos painted on.

## How the project is built

- The four experiment rooms (`Assets/_Project/Scenes/Experiments`) and the main menu are **generated**: Tools → Experiments → Build All. A rebuild overwrites the scenes, so don't hand-edit them. Change the generators instead:
  - room layouts: `Assets/_Project/Editor/Tripo*Mockup.cs` (shared placement in `TripoMockupKit.cs`);
  - controls, terminal, wiring: `ExperimentSceneBuilder.cs`;
  - chamber effects: `ChamberVfxBuilder.cs` (runtime in `Scripts/Experiments/Vfx`, shaders in `Shaders/VFX`);
  - interferences: the countermeasure panel is placed by `TripoMockupKit.CountermeasurePanel` and wired in `ExperimentSceneBuilder.AddInterference`; the control-room rig (shadow caster, emergency lamp, wall melt, haze, feed material, dust) is built by `InterferenceRigBuilder.cs` (runtime in `Scripts/Experiments/Interference`, shaders in `Shaders/Anomaly`).
- Each room's logic is an `ExperimentController` subclass in `Scripts/Experiments/Rooms`.
- The chamber is seen only through the 320×240, 12 fps CCTV feed on the CRT, so check visuals at that resolution.
- Work happens on the `Programming` branch; `main` is the default branch.
