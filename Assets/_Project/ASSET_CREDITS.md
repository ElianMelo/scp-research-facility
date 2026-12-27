# Asset credits

Where the control rooms' controls, props and recorded sounds come from, and what each licence allows. Animation has its own list in `Models/ANIMATION_CREDITS.md`. Add a row here whenever something from a new source goes in.

| Source | Used for | Licence | In the repo? |
|---|---|---|---|
| Free Asset Store packs (below) | Levers, buttons, sliders, the hall breaker, props, SCP-049-2's body, screams | Standard Unity Asset Store EULA | No: `Assets/_Licensed/`, which git ignores |
| "Pro Sound Collection" and "Magic and Spell Sounds", Gamemaster Audio | Control, door, machine, ambience, body, paper and typewriter recordings | Unity Asset Store EULA (paid, two of the owner's packs) | No: `Assets/_Licensed/` |
| CC0 packs from OpenGameArt (below) | The same sounds, for a copy of the project without the pack above | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Yes: `Resources/Sounds/` |
| LibriVox readings and other free recordings (below) | Everything that is spoken, the whispers, a music box, a buzzer, a Geiger counter | Public domain, CC0, CC BY 3.0 | Yes: `Resources/Sounds/` |
| [WORLD vocoder](https://github.com/mmorise/World), M. Morise | How the phonetic room's phrases are said in the tone of the faders: parts of it written anew in C#, with a growl added | Modified BSD: its notice has to go with the source **and with every build** | Yes: `Scripts/Experiments/Voice/WorldVocoder.cs`; the notice for builds is `Assets/StreamingAssets/Licences/WORLD.txt` |
| SCP Unity asset pack, `Models/FPS Arms` | The operator's bare hands and their skin, adapted | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) | Yes: `Models/Hands/LabCoat/`, under the same licence |
| "Special Elite", Astigmatic (Brian J. Bonislawsky) | The SCP file's typewriter | [Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0) | Yes: `Fonts/ScpFile/`, with the licence |
| "Oswald", The Oswald Project Authors; "Indie Flower", Kimberly Geswein | The SCP file's headings; Dr. C.'s handwriting | [SIL OFL 1.1](https://openfontlicense.org) | Yes: `Fonts/ScpFile/`, with the licence |
| The SCP Foundation's emblem and setting, [SCP Wiki](https://scp-wiki.wikidot.com) | The mark on the SCP file (drawn anew by the project), the game's icon (drawn after [SCP Foundation (emblem).svg](https://commons.wikimedia.org/wiki/File:SCP_Foundation_(emblem).svg) by Aelanna), what the four files are about (in the project's own words) | [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) | Yes: `Textures/ScpFile/Emblem.png`, `Textures/Icon`, `Scripts/Progression/ScpFile.cs`, under the same licence |

The pack's credits don't name who made the arms: find out before a release. The lab coat, the shirt cuffs and the operator's body are the project's own (`Tools/Blender/bake_operator_arms.py`, `bake_operator_body.py`).

The desks, side cabinets, gauges, keys, knobs, cartridges and name plates are modelled by the project itself (`Editor/ControlKit.cs`), and so are the main menu's television, mainframe, case board and cork (`Editor/MenuRoomBuilder.cs`, `OfficeTextureBuilder.cs`); its papers are those of the SCP file, and what lies about comes from the packs below.

**Whatever a licence asks to be named in the game is in the main menu's credits** (`Scripts/Menu/CreditsScreen.cs`): add it there as well as here.

## The SCP file

Its pictures (`Textures/ScpFile/`, in the repo) are cut, toned and put together from these by `Tools/ScpFile/make_file.py`. All may be used commercially without payment. **CC BY asks for the author to be named wherever the game is given out, so those four belong in the game's own credits too.**

| Source | Author | Licence | Used for, and what was changed |
|---|---|---|---|
| [Vintage paper texture](https://commons.wikimedia.org/wiki/File:Vintage_paper_texture_-_Flickr_-_pinkorchid_too_(Sandra).jpg) | pinkorchid_too (Sandra) | [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/) | Two of the sheets: cropped, recoloured |
| [Vintage Paper Texture](https://commons.wikimedia.org/wiki/File:Vintage_Paper_Texture_(9789792113).jpg) | James Puckett | [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/) | The tabs; its creases on every sheet, on the folder and in the stamps' frames |
| [Manila folder](https://commons.wikimedia.org/wiki/File:Manila_folder.jpg) | allispossible.org.uk | [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/) | The folder (straightened, mirrored) and the paperclip (cut out) |
| ["Restricted Data" stamp](https://commons.wikimedia.org/wiki/File:%22Restricted_Data%22_stamp_(6322624283).jpg) | RestrictedData | [CC BY 2.0](https://creativecommons.org/licenses/by/2.0/) | The letters of all four stamps, set in other words |
| [Old paper sheet texture](https://opengameart.org/content/old-paper-sheet-texture) | Yael Atletl Bueno Rojas (810) | CC0 | One of the sheets: cropped, recoloured |
| [Marble016](https://ambientcg.com/view?id=Marble016), [Tape005](https://ambientcg.com/view?id=Tape005), [Tape001](https://ambientcg.com/view?id=Tape001), [SurfaceImperfections006](https://ambientcg.com/view?id=SurfaceImperfections006) | ambientCG | CC0 | The desk, the paper tape, the warning tape, the coffee rings |

The six masks of the emotions are modelled by the project (`Tools/Blender/bake_emotion_masks.py`). The barcode and the soft shadows are drawn by the same script as the rest. The subjects' photographs are taken of their models (`Editor/ScpFileBuilder.cs`).

## Asset Store packs

They may ship inside the game, but the files may not be shared, and neither may anything made from them (`Assets/_Licensed/AssetStore/Built/`). This repository is public, so each copy of the project fetches them itself:

1. Add the packs to your account, then download them (don't import) in Unity: Window > Package Manager > My Assets.
2. Run `python -I Tools/AssetStore/unpack_packs.py`.
3. Run Tools > Experiments > Build All.

Without the packs, step 3 on its own builds the rooms from the project's own models. SCP-049-2 is then heard at the door but not seen.

The recordings are cut into the game's clips by `Tools/Blender/cut_sounds.py` with the key `pro` (its first lines say how).

| Pack | Publisher | Used for |
|---|---|---|
| [Stylized Control Panel](https://assetstore.unity.com/packages/package/309054) | Anni | Levers, push buttons, sliders, knobs |
| [Electrical shield](https://assetstore.unity.com/packages/package/118266) | Factory props | The hall lights' breaker |
| [Industry Props](https://assetstore.unity.com/packages/package/217923) | Pretorius Lab | Drums, jerry cans, wall phones, hose reel, steel cabinets |
| [Control Panels Pack](https://assetstore.unity.com/packages/package/122253) | Abandoned World | Equipment racks |
| [Sci-Fi Old Rusty Props PBR](https://assetstore.unity.com/packages/package/200267) | KMProd | Crates, tanks, switch boxes, power unit |
| [Morgue Room PBR](https://assetstore.unity.com/packages/package/65817) | Rokay3D | Autopsy table, sinks, trolleys, organ scale, jars, notebooks, bin |
| [PBR - Hospital Horror Pack. Free](https://assetstore.unity.com/packages/package/80117) | DNKDEV | Ward beds and door |
| [Cold Nine FREE](https://assetstore.unity.com/packages/package/422962) | RetroStyle Games | Surgical chair |
| [Surveillance Camera](https://assetstore.unity.com/packages/package/264577) | AK STUDIO ART | Cameras in the halls |
| [FREE Zombie Male AAB](https://assetstore.unity.com/packages/package/336744) | Studio New Punch | SCP-049-2, the cured |
| [Zombie Monster Animations FREE](https://assetstore.unity.com/packages/package/259680) | Kevin Iglesias | His blow and his flinch (see `Models/ANIMATION_CREDITS.md`) |
| [Idle MoCap](https://assetstore.unity.com/packages/package/28345) | Morro Motion | Some of SCP-049's manners (see `Models/ANIMATION_CREDITS.md`) |
| [Mangled Screams](https://assetstore.unity.com/packages/package/64088) | SoundBits | The screams of the hijack, cries, moans |
| [SoundBits Free Sound FX Collection](https://assetstore.unity.com/packages/package/31837) | SoundBits | The same, blows on the glass, wet sounds, a typewriter |
| UI - Mechanical Free Sample Pack | InspectorJ | The menus' and the grid's sounds |

Fetched as well, but not used yet: [Megapoly.Art Vintage Control Room](https://assetstore.unity.com/packages/package/190538) (Megapoly Art), [Retro Electro Free](https://assetstore.unity.com/packages/package/138631) (Ex Lumina Corp), [Keypad FREE](https://assetstore.unity.com/packages/package/262151) (Navarone), [Pipes FREE Collection](https://assetstore.unity.com/packages/package/215079) (DEXSOFT), [Old Office Props Free](https://assetstore.unity.com/packages/package/53735) (Jake Sullivan).

## Voices

What is spoken in the game was read by volunteers of [LibriVox](https://librivox.org), whose recordings are in the public domain and kept by the [Internet Archive](https://archive.org). Nothing has to be credited; they are named anyway. A few words were cut out of each reading, some lines are put together from two or three, and all of them are changed to sound like the subject, the intercom or a camera's microphone (`Tools/Blender/cut_sounds.py`). `Tools/Blender/readings.tsv` says which recording and which seconds of it every one comes from, and `fetch_readings.py` gets them again.

| Who speaks | Clips | Reader |
|---|---|---|
| SCP-049 | `LineEvening` … `LineCured`, `Line049…`, `VoiceDoctor` | [Richard Kilmer](https://librivox.org/reader/4078) |
| The voice SCP-939 took, in its ending | `LineHello`, `LinePlease`, `LineThere` | [Lynne T](https://librivox.org/reader/7756) |
| … after the thermal protocol | `LineHelloCold`, `LinePleaseCold`, `LineThereCold`; `LineHelloHot`, `LinePleaseHot`, `LineThereHot` | [Elizabeth Klett](https://librivox.org/reader/1259), [Lynne T](https://librivox.org/reader/7756); [Tom Weiss](https://librivox.org/reader/3488), [Patti Cunningham](https://librivox.org/reader/4145), [Kenneth Sergeant Gaghan](https://librivox.org/reader/5183) |
| … after the phonetic one | `LineHelloPhonetic`, `LinePleasePhonetic`, `LineTherePhonetic` | [Daryl Wor](https://librivox.org/reader/6415), as on the cartridges |
| … after the radiological one | `LineHelloRays`, `LinePleaseRays`, `LineThereRays` | [Lynne T](https://librivox.org/reader/7756), [Tom Weiss](https://librivox.org/reader/3488) |
| … after the chemical one | `LineHelloGas`, `LinePleaseGas`, `LineThereGas` | [Celine Major](https://librivox.org/reader/11697), [UnaVersal](https://librivox.org/reader/7507) |
| The operator | `LineOperator`, and `LineOperatorCold`, `…Hot`, `…Phonetic`, `…Rays`, `…Gas` | [David Wales](https://librivox.org/reader/6454) |
| SCP-939 over the intercom | `VoiceMimic` | [Tom Weiss](https://librivox.org/reader/3488), [Sonia](https://librivox.org/reader/10179), [Patti Cunningham](https://librivox.org/reader/4145), [SionedV](https://librivox.org/reader/9779), [Corinna Schultz](https://librivox.org/reader/5570), [Crln Yldz Ksr](https://librivox.org/reader/5244), [Mark F. Smith](https://librivox.org/reader/204), [Roger Melin](https://librivox.org/reader/2156), [Deon Gines](https://librivox.org/reader/7879) |
| … about the experiment that is on | `VoiceMimicCold`, `…Hot`, `…Phonetic`, `…Rays`, `…Gas` | [KirksVoice](https://librivox.org/reader/6687), [Tom Weiss](https://librivox.org/reader/3488), [Elizabeth Klett](https://librivox.org/reader/1259), [Anthony Wilson](https://librivox.org/reader/2769), [Sharon Kilmer](https://librivox.org/reader/4837), [Phil Chenevert](https://librivox.org/reader/5717), [Celine Major](https://librivox.org/reader/11697), [Roger Melin](https://librivox.org/reader/2156), [David Wales](https://librivox.org/reader/6454), [Adrian Praetzellis](https://librivox.org/reader/1331), [Gregg Margarite](https://librivox.org/reader/3490) |
| The phonetic room's cartridges | `Phrase` | [Daryl Wor](https://librivox.org/reader/6415) |

## Other free recordings

| Recording | Author | Licence | Used for |
|---|---|---|---|
| [LICH_REAPER's Horror Voicepack](https://opengameart.org/content/lichs-horror-voicepack) | LICH_REAPER | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), adapted. Credit asked for: "LICH_REAPER's Horror Voicepack - https://www.youtube.com/watch?v=7gf5eoXsLYg" | The whispers (`VoiceWhisper`) |
| [Plush music box #2](https://bigsoundbank.com/plush-music-box-2-s0416.html) and a low continuous buzzer (no. 0593) | Joseph Sardin, BigSoundBank | CC0 | The music box down the hall, the buzzer of a refused control |
| [Geiger counter](https://freesound.org/s/555933/) | cookies+policy, Freesound | CC0 | The Geiger counter's ticks |

## CC0 sounds

CC0 asks for no credit; the authors are named anyway. All are on opengameart.org. The clips were cut, layered and filtered by `Tools/Blender/cut_sounds.py`, whose recipes say which recording each one came from; the first column is the folder name it expects the pack in.

| Folder | Pack | Author |
|---|---|---|
| `boiler` | [Steam boiler sound loop](https://opengameart.org/content/steam-boiler-sound-loop) | bart |
| `breaker` | [SFX - Circuit breaker](https://opengameart.org/content/sfx-circuit-breaker) | CleytonKauffman |
| `breaking` | [75 CC0 breaking / falling / hit sfx](https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx) | rubberduck |
| `breathing` | [horror breathing](https://opengameart.org/content/horror-breathing) | primbal |
| `buzz` | [Electric Buzz](https://opengameart.org/content/electric-buzz) | themightyglider |
| `clicks10` | [10 Clicks and Switches](https://opengameart.org/content/10-clicks-and-switches) | StarNinjas |
| `clicks87` | [87 Clickety Clips](https://opengameart.org/content/87-clickety-clips) | OwlishMedia |
| `creak` | [Tree Creaking](https://opengameart.org/content/tree-creaking) | AntumDeluge |
| `creature1` | [80 CC0 creature SFX](https://opengameart.org/content/80-cc0-creature-sfx) | rubberduck |
| `creature2` | [80 CC0 creture SFX #2](https://opengameart.org/content/80-cc0-creture-sfx-2) | rubberduck |
| `darkamb` | [Dark Ambiences](https://opengameart.org/content/dark-ambiences) | Ogrebane |
| `elevator` | [old elevator door](https://opengameart.org/content/old-elevator-door) | sinny |
| `gasleak` | [Compressed Gas Leak SFX](https://opengameart.org/content/compressed-gas-leak-sfx) | 0new4y |
| `generator` | [Generator (loop)](https://opengameart.org/content/generator-loop) | YCbCr |
| `ghostly` | [4 Atmospheric ghostly loops](https://opengameart.org/content/4-atmospheric-ghostly-loops) | qubodup |
| `heart2` | [Heartbeat (single sound)](https://opengameart.org/content/heartbeat-single-sound) | qubodup |
| `horrorhit` | [Horror Hit Soundpack 1](https://opengameart.org/content/horror-hit-soundpack-1) | psychhead_ |
| `mech` | [Mechanical Sounds](https://opengameart.org/content/mechanical-sounds) | BMacZero |
| `metalint` | [Metal Interactions](https://opengameart.org/content/metal-interactions) | qubodup |
| `metalsteps` | [Metal footsteps on concrete](https://opengameart.org/content/metal-footsteps-on-concrete) | Thimras |
| `metalwood` | [100 CC0 metal and wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) | rubberduck |
| `rd100a` | [100 CC0 SFX](https://opengameart.org/content/100-cc0-sfx) | rubberduck |
| `rd100b` | [100 CC0 SFX #2](https://opengameart.org/content/100-cc0-sfx-2) | rubberduck |
| `scrapes` | [Scrapes](https://opengameart.org/content/scrapes) | AntumDeluge |
| `slime` | [40 CC0 water / splash / slime SFX](https://opengameart.org/content/40-cc0-water-splash-slime-sfx) | rubberduck |
| `snarl1`, `snarl2`, `snarl3` | [Monster snarls](https://opengameart.org/content/monster-snarls) | Darsycho |
| `spark1`, `spark2` | [Electricity Sound Effects](https://opengameart.org/content/electricity-sound-effects-0) | BMacZero |
| `tapeclose`, `tapeopen` | [Tape Recorder Opening and Closing](https://opengameart.org/content/tape-recorder-opening-and-closing-sound-effects) | Spring Spring |
| `whoosh` | [wind whoosh loop](https://opengameart.org/content/wind-whoosh-loop) | SketchMan3 |
| `winch` | [Chain winch sounds](https://opengameart.org/content/chain-winch-sounds) | bart |
| `workshop` | [68 Workshop Sounds](https://opengameart.org/content/68-workshop-sounds) | bart |
| `yd` | [Platformer Sounds](https://opengameart.org/content/platformer-sounds-terminal-interaction-door-shots-bang-and-footsteps) | yd |
