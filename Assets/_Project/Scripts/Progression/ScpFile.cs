using System.Collections.Generic;
using System.Text;

/// <summary>A stretch of a file's text that starts out blacked out and is declassified by experiments.</summary>
public sealed class Fragment
{
    /// <summary>What it is saved under: its section and its place in it.</summary>
    public string Key;
    public string Text;
    public FileSection Section;
    /// <summary>How deep in the file it lies: the least deep come out first.</summary>
    public int Depth;
}

/// <summary>A part of a file: prose, or a table with a "LABEL|value" on each line.</summary>
public sealed class FileSection
{
    public string Key;
    /// <summary>The protocol whose sessions declassify it; none for what any experiment on the subject does.</summary>
    public Protocol? Protocol;
    /// <summary>Its text in order: plain runs, and the fragments between them.</summary>
    public readonly List<(string plain, Fragment fragment)> Runs = new List<(string, Fragment)>();
    public readonly List<Fragment> Fragments = new List<Fragment>();
}

/// <summary>
/// One subject's file. What it says comes from the subject's page on the SCP wiki, told in our own
/// words (CC BY-SA 3.0, see CLAUDE.md, "SCP lore"); the test logs, and what the notes make of it all,
/// are the game's own. In the text below, [[double brackets]] hold what is redacted at first.
/// </summary>
public sealed class ScpFile
{
    public const string Cover = "cover", Warning = "warning", Procedures = "procedures", Description = "description", Note = "note";
    public static string Log(Protocol p) => "log." + p.ToString().ToLowerInvariant();

    public readonly SubjectId Subject;
    public readonly List<FileSection> Sections = new List<FileSection>();
    public readonly List<Fragment> Fragments = new List<Fragment>();

    static ScpFile[] files;

    public static ScpFile Of(SubjectId subject)
    {
        files ??= new[] { Scp939(), Scp049(), Scp650(), Scp106() };
        return files[(int)subject];
    }

    public FileSection Section(string key) => Sections.Find(s => s.Key == key);

    ScpFile(SubjectId subject) => Subject = subject;

    /// <summary>
    /// Reads a section's text. General sections come out in the order they are added; a test log's
    /// fragments are spread over the whole depth of the file.
    /// </summary>
    ScpFile With(string key, string text, Protocol? protocol = null)
    {
        var section = new FileSection { Key = key, Protocol = protocol };
        int at = 0;
        while (at < text.Length)
        {
            int open = text.IndexOf("[[", at, System.StringComparison.Ordinal);
            if (open < 0) { section.Runs.Add((text.Substring(at), null)); break; }
            if (open > at) section.Runs.Add((text.Substring(at, open - at), null));
            int close = text.IndexOf("]]", open, System.StringComparison.Ordinal);
            int n = section.Fragments.Count;
            var f = new Fragment { Key = $"{key}.{n}", Text = text.Substring(open + 2, close - open - 2), Section = section };
            f.Depth = protocol.HasValue ? 2 + n * 5 : key == Note ? 100 + n : general++;
            section.Fragments.Add(f);
            section.Runs.Add((null, f));
            Fragments.Add(f);
            at = close + 2;
        }
        Sections.Add(section);
        return this;
    }

    int general;

    // ---------------------------------------------------------------- SCP-939

    static ScpFile Scp939() => new ScpFile(SubjectId.Scp939)
        .With(Cover,
            "KNOWN AS|[[WITH MANY VOICES]]\n" +
            "HELD IN|[[TWO SEALED CELLS, AS A PACK]]\n" +
            "SIZE|[[2.2 M UPRIGHT, 250 KG]]\n" +
            "FIRST SIGN|[[SOMEBODY YOU KNOW CALLS FOR HELP]]")
        .With(Warning,
            "DO NOT ANSWER VOICES FROM THE CELL. [[THE PEOPLE THEY BELONGED TO ARE DEAD.]] MASKS ARE WORN AT ALL TIMES. [[YOU WILL NOT REMEMBER TAKING YOURS OFF.]]")
        .With(Description,
            "SCP-939 is [[a pack predator]] with [[no eyes, and skin that lets the light through]]. Its head is [[almost all jaw]]. In place of sight it has " +
            "[[pits that sense heat]] and [[a row of spines down the back that feel air move and pressure change]]. It hunts by [[imitating human speech, in the voices of people it has taken]]. " +
            "It is not known [[whether it understands a word of it]]. Its breath carries [[AMN-C227, an amnestic]]; those exposed lose [[the last hour, and sometimes the reason they came]]. " +
            "It has [[no digestion to speak of. It does not kill because it is hungry]].")
        .With(Procedures,
            "The cells are held at [[16 °C and 100 % humidity]], under [[negative pressure, so that air only ever leaks inwards]]. They are watched on [[infrared cameras]] alone, and " +
            "[[no white light is lit while an instance is awake]]. Staff in the wing wear [[sealed respirators]] and leave it [[in pairs, each checking what the other remembers]]. " +
            "Cries for help from inside are [[logged and ignored, whoever they sound like]].")
        .With(Log(Protocol.Thermal),
            "Heat is [[the one thing it cannot get away from]]. Above 30 °C it [[calls out, each time in an older voice]]. Cold steadies it, until [[about -70 °C, when it stops talking and starts to hunt]]. " +
            "In damp air at low pressure it [[lies down. Dr. C. wrote \"contentment\" and was told to cross it out]]. In thin, dry air it [[goes quiet and puts its back to a wall]].", Protocol.Thermal)
        .With(Log(Protocol.Phonetic),
            "It answers [[frightened voices first]], and [[keeps every voice it hears]]. A shrill carrier [[hurts it]]. Left in silence it [[is furious within half a minute]]. " +
            "A technician's question was answered [[in the voice of the technician's brother]]. The technician had [[never mentioned one]].", Protocol.Phonetic)
        .With(Log(Protocol.Radiological),
            "Light on its back [[drives it off: the spots along the spine cannot be covered]]. Into infrared it [[leans, as if it were breath]]. Under ionizing sources [[the rest of the pack wakes, two walls away]]. " +
            "A burst [[silenced every voice for eleven seconds]]. The tape of that test is [[blank from the minute somebody on it laughs]].", Protocol.Radiological)
        .With(Log(Protocol.Chemical),
            "Its breath [[mixes with whatever is in the air, and goes where the ducts go]]. Acid [[clouds the skin, which is clear again by morning]]. Pesticide [[enrages it]]; " +
            "it [[used the supervisor's voice to order the injection stopped]]. In a mist of glycerol it [[hums]].", Protocol.Chemical)
        .With(Note, "[[Counted the voices tonight. Forty-one.]] [[One of them is mine. I have never been in the cell.]]");

    // ---------------------------------------------------------------- SCP-049

    static ScpFile Scp049() => new ScpFile(SubjectId.Scp049)
        .With(Cover,
            "KNOWN AS|[[THE PLAGUE DOCTOR]]\n" +
            "HELD IN|[[A LOCKED CELL WITH A WRITING DESK]]\n" +
            "SIZE|[[1.9 M, 95 KG]]\n" +
            "FIRST SIGN|[[IT ASKS WHETHER YOU FEEL WELL]]")
        .With(Warning,
            "NO SKIN CONTACT. [[ITS TOUCH STOPS THE HEART AT ONCE.]] SHOW NO SYMPTOMS OF ANY KIND IN ITS SIGHT. [[THIS INCLUDES BEING TIRED.]]")
        .With(Description,
            "SCP-049 looks like [[a man in a plague doctor's robe and mask]]. Neither comes off: [[the cloth and the beak have grown from its body]]. It speaks [[English and an old French]], and is [[courteous to everyone]]. " +
            "It believes [[the world is dying of a disease it calls the Pestilence]], and that [[it alone can see who has it]]. Whoever it touches [[dies]]. " +
            "It then [[operates, with tools from a bag far deeper than it looks]], until the body [[gets up. These are listed as SCP-049-2]]. They are [[not alive, not calm and, in its opinion, cured]].")
        .With(Procedures,
            "The subject is kept in [[a secure humanoid cell]] and is moved only [[sedated and in restraints, with two armed guards]]. [[Lavender]] is brought if it grows restless. It may have [[paper, ink and dead animals to work on]]; " +
            "it may not have [[a living patient]]. Interviews are held [[through glass]]. Nobody is to ask it [[what the Pestilence looks like. It will want to show them]].")
        .With(Log(Protocol.Thermal),
            "Heat and damp it takes for [[a fever, and is glad to have a patient]]. When the chamber ran too hot it [[asked the operator to loosen their collar]]. Cold makes it [[speak of the ones it was too late for]]. " +
            "In the cold, too, [[the cured turn over in their drawers]]. In damp air with the lights out it [[prays. It is the only time it has sounded afraid]].", Protocol.Thermal)
        .With(Log(Protocol.Phonetic),
            "It listens to [[the words, not the voice]]. Asked its name, it gave [[the name of the person asking]]. A hostile tone it hears as [[a symptom]], and silence as [[a bereavement]]. " +
            "One transmission it answered with [[a bow, and a prescription for the operator]]. The dose was [[right for their weight]].", Protocol.Phonetic)
        .With(Log(Protocol.Radiological),
            "A lamp [[flatters it: at last, a proper examination]]. It held [[its own hand up to the X-ray and named every bone]]. Infrared brings out [[the smell of whatever is in the bag]]. " +
            "After a burst it [[would not speak to the wing for a day]]. The dose in the chamber it calls [[the Pestilence, and it may have a point]].", Protocol.Radiological)
        .With(Log(Protocol.Chemical),
            "Foul air is [[what its mask was made against]]. Acid it calls [[an insult to medicine]]. Glycerol it [[collects in a vial, with thanks]]. Pesticide it [[knew by the smell, and named three towns where it had met it]]. " +
            "When the toxicity rose it [[asked for the operator to be taken out first]].", Protocol.Chemical)
        .With(Note, "[[It asked after my cough today.]] [[I had no cough. I have had one since Tuesday.]]");

    // ---------------------------------------------------------------- SCP-650

    static ScpFile Scp650() => new ScpFile(SubjectId.Scp650)
        .With(Cover,
            "KNOWN AS|[[THE STARTLING STATUE]]\n" +
            "HELD IN|[[A BARE ROOM WITH NO SHADOWS]]\n" +
            "SIZE|[[1.67 M]]\n" +
            "FIRST SIGN|[[NONE. THAT IS THE DIFFICULTY]]")
        .With(Warning,
            "THREE OBSERVERS AT ALL TIMES. [[ONE IS NOT ENOUGH. ONE IS WHO IT STANDS BEHIND.]] DO NOT BLINK TOGETHER. [[NOBODY HAS EVER BEEN HURT. THEY ASK FOR TRANSFERS ANYWAY.]]")
        .With(Description,
            "SCP-650 is [[a statue of a human figure]], black, with [[no face]]. It has never been [[seen to move]]. When nobody is looking it is [[somewhere else, in another pose]]. " +
            "The place it likes best is [[directly behind whoever was watching it]]. The pose is always one meant [[to startle]]. It makes [[no sound]] and has done [[no harm]]. " +
            "No sample of it exists: [[the chisel was found in another room]]. What it is for is [[not known. Nobody has asked it]].")
        .With(Procedures,
            "At least [[three people]] keep it in view, [[relieved one at a time]]. Cameras are for [[emergencies only: it does not count being filmed as being seen]]. The lights have [[two separate supplies]]. " +
            "If sight of it is lost, staff [[stand still, and each look behind somebody else]]. Nobody works [[alone in the wing, not even the cleaner]].")
        .With(Log(Protocol.Thermal),
            "It soaks up heat [[and stays warm to the touch for days]]. Cooled, its surface [[rings, a little lower every hour]]. In the dark it [[moves. The thermal camera shows only the place it left]]. " +
            "At low pressure it [[covers its head]]. After the cryogenic trial the chamber door was [[open. It opens from the outside]].", Protocol.Thermal)
        .With(Log(Protocol.Phonetic),
            "It has never [[answered]]. A microphone on its surface picks up [[the carrier, ringing as it would in a bell]]. The words [[do not matter]], only [[the pitch]]. " +
            "At the exact frequency [[every recorder in the wing started by itself]]. Left in silence it looks, in the photographs, [[relieved]].", Protocol.Phonetic)
        .With(Log(Protocol.Radiological),
            "It absorbs [[at every wavelength tried]], and gives it back [[later, to whoever is nearest]]. When the beam was cut it [[was a metre closer to the lamp]]. " +
            "Gamma it takes in [[does not come out as gamma]]. After a burst the operator's badge showed [[the dose, an hour before the test]].", Protocol.Radiological)
        .With(Log(Protocol.Chemical),
            "Acid [[etches it. By morning it is smooth]]. In fog it [[cannot be seen, and so it moves]]; when the fog cleared it [[was facing the wall]]. Oil [[beads on it, except for two handprints]]. " +
            "They were [[compared with the whole staff. One pair fits]].", Protocol.Chemical)
        .With(Note, "[[Three of us on shift, as the rules say.]] [[The log has four signatures.]]");

    // ---------------------------------------------------------------- SCP-106

    static ScpFile Scp106() => new ScpFile(SubjectId.Scp106)
        .With(Cover,
            "KNOWN AS|[[THE OLD MAN]]\n" +
            "HELD IN|[[A LEAD CELL HUNG ON ELECTROMAGNETS]]\n" +
            "SIZE|[[AN OLD MAN'S. IT VARIES]]\n" +
            "FIRST SIGN|[[A STAIN WHERE THERE WAS NONE]]")
        .With(Warning,
            "NO PHYSICAL CONTACT, EVER. [[WHAT IT TOUCHES GOES ON ROTTING.]] WALLS ARE NOT A BARRIER. [[THEY ARE HOW IT ARRIVES.]]")
        .With(Description,
            "SCP-106 looks like [[an old man, long dead]], wet with [[a black mucus]]. What it touches [[corrodes a few seconds later, and goes on corroding]]. It goes through [[walls, and climbs and hangs from them as it likes]]. " +
            "It takes people alive, to [[a place of its own]]. Recordings from there [[decay as they are played]]. It prefers [[the young, and those who run]]. It can wait [[for months without moving]]. " +
            "Those who have watched it longest agree that [[it is enjoying itself]].")
        .With(Procedures,
            "The cell is [[lined with lead]] and held off the ground by [[electromagnetic supports]], so that [[it touches nothing it could pass into]]. [[Floodlights]] cover every side. " +
            "A stain is [[reported within the minute, however small]]. Staff found near one are [[counted, then counted again]]. Corroded panels are [[replaced from outside; nobody goes in to look]].")
        .With(Log(Protocol.Thermal),
            "Warmth and the dark [[speed up the rot, and please it]]. Deep cold [[slows it more than any door has]]. With the lights off it [[is in the walls within a minute]]. " +
            "Chilled suddenly, it [[looked up into the camera, and stayed so for an hour]]. The frost on the wall behind it [[had the shape of a door]].", Protocol.Thermal)
        .With(Log(Protocol.Phonetic),
            "It comes to [[fear. A plea brings it to the grille]]. It has [[never spoken]]. A cheerful voice [[angers it]]. In silence it [[coughs, so that somebody knows it is there]]. " +
            "One of our tapes came back [[out of a wall, forty years old]]. The voice on it was [[that day's]].", Protocol.Phonetic)
        .With(Log(Protocol.Radiological),
            "Sudden bright light [[drives it down into its own place]]. What it leaves on the floor [[is deeper than the floor]]. Its decay [[feeds on ionizing sources]]. " +
            "Under a steady lamp it [[sits with its back to us]]. Lead [[slows it. Nobody has found what stops it]].", Protocol.Radiological)
        .With(Log(Protocol.Chemical),
            "Acid [[puts it in a good mood]]. Pesticide [[enrages it]], unless the air is moving, when it [[goes to ground]]. Fluids [[confuse it: it loses its way in its own cell]]. " +
            "The residue was analysed as [[human, several, none of them recent]].", Protocol.Chemical)
        .With(Note, "[[Mopped up the stain by my desk again.]] [[It has steps in it now.]]");
}
