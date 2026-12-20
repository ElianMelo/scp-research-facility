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
  - chamber effects: `ChamberVfxBuilder.cs` (runtime in `Scripts/Experiments/Vfx`, shaders in `Shaders/VFX`).
- Each room's logic is an `ExperimentController` subclass in `Scripts/Experiments/Rooms`.
- The chamber is seen only through the 320×240, 12 fps CCTV feed on the CRT, so check visuals at that resolution.
- Work happens on the `Programming` branch; `main` is the default branch.
