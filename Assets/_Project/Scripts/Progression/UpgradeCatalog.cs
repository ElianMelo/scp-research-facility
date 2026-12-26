using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>How a node looks and what it is for: small stat upgrades bought in levels, tool
/// authorizations that fit a desk control, and clearances that open a whole wing.</summary>
public enum NodeKind
{
    /// <summary>A protocol upgrade: a stat, bought in several levels.</summary>
    Minor,
    /// <summary>A tool authorization: fits a control or option to an experiment's desk. One level.</summary>
    Tool,
    /// <summary>A clearance: a new SCP and the protocol cleared with it, or the charter and the council at either end.</summary>
    Keystone,
}

/// <summary>
/// Which part of the facility a node belongs to; sets its accent and the line in its file. A wing's
/// tools fit its protocol's desk, and work on whichever subject is put through it.
/// </summary>
public enum NodeBranch { Facility, Thermal, Phonetic, Radiological, Chemical }

/// <summary>The numbers protocol upgrades add to. Percentages are fractions (0.15 = 15 %).</summary>
public enum UpgradeStat
{
    None,
    PowerSeconds,
    KnowledgeBonus,
    DataRate,
    /// <summary>How much slower agitation rises once it is red.</summary>
    BrinkReduction,
    AgitationReduction,
    RunStipend,
    /// <summary>How much sooner a subject comes down in an emotion that calms it.</summary>
    CalmingBonus,
    ThermalData,
    ThermalBand,
    ThermalDrift,
    PhoneticData,
    PhoneticCalm,
    RadioData,
    RadioDose,
    RadioRecharge,
    ChemData,
    ChemToxicity,
    InterferenceTolerance,
    /// <summary>Knowledge a second that comes in by itself while a session runs, on top of the 1 there always is.</summary>
    PassiveGain,
}

/// <summary>Its Title, Description and EffectFormat are in English, and the keys of the "Research Grid" table: Name, About and Effect are what is shown.</summary>
public class UpgradeNode
{
    public string Id;
    public string Code;
    public string Title;
    public string Description;
    public string Name => Loc.T(Title);
    public string About => Loc.T(Description);
    public NodeKind Kind;
    public NodeBranch Branch;
    public Vector2 Position;
    public string[] Requires = new string[0];
    public int MaxLevel = 1;
    public float BaseCost;
    public float CostGrowth = 1.6f;
    public UpgradeStat Stat;
    public float PerLevel;
    /// <summary>How the effect reads, with {0} the value at a level ("+{0} s POWER"). Percent stats are shown ×100.</summary>
    public string EffectFormat = "";

    public bool Percent => Stat != UpgradeStat.None && Stat != UpgradeStat.PowerSeconds
                           && Stat != UpgradeStat.RunStipend && Stat != UpgradeStat.PassiveGain;

    public int Cost(int level) => Mathf.RoundToInt(BaseCost * Mathf.Pow(CostGrowth, level));

    /// <summary>What the node gives at a level, as its file shows it; empty for tools.</summary>
    public string Effect(int level)
    {
        if (string.IsNullOrEmpty(EffectFormat)) return "";
        float value = PerLevel * level * (Percent ? 100f : 1f);
        return Loc.F(EffectFormat, value.ToString("0.#"));
    }
}

/// <summary>
/// The whole research grid. It reads left to right: the charter, then the thermal tools, the
/// phonetic wing, the radiation wing, the chemical wing and the O5 council. Each wing's keystone
/// clears a subject and a protocol together (049 and phonetic, 650 and radiological, 106 and
/// chemical); the scheduler pairs any cleared subject with any cleared protocol.
/// Each wing's tools run along its middle row, its protocol upgrades above and below; the facility's
/// power and economy upgrades run along the top and bottom rows. A node shows once its
/// prerequisites are all authorized, and as a classified silhouette once any prerequisite shows.
/// Costs grow exponentially per level (cost = base × growth^level), and are set so that a run buys one to three
/// nodes at every stage of the grid; clearances take two or three runs.
/// </summary>
public static class UpgradeCatalog
{
    public const string Root = "charter";

    static Dictionary<string, UpgradeNode> byId;
    static List<UpgradeNode> nodes;

    public static IReadOnlyList<UpgradeNode> Nodes { get { Build(); return nodes; } }

    public static UpgradeNode Get(string id)
    {
        Build();
        return id != null && byId.TryGetValue(id, out var n) ? n : null;
    }

    public static string Title(string id) => Get(id)?.Name ?? id;

    /// <summary>The nodes that list this one as a prerequisite.</summary>
    public static IEnumerable<UpgradeNode> Children(string id) => Nodes.Where(n => n.Requires.Contains(id));

    static void Build()
    {
        if (nodes != null) return;
        nodes = new List<UpgradeNode>();

        // ---------------------------------------------------------------- charter
        Add(Root, "S19", "RESEARCH CHARTER", NodeKind.Keystone, NodeBranch.Facility, 0, 0, 0,
            "Site-19 clears one subject, SCP-939, and one protocol, thermal conditioning: one temperature lever, two profiles, one power cell. Nothing else is fitted to the desk until the grid authorizes it.");

        // ---------------------------------------------------------------- facility: power and safety (top row)
        Stat("f_cells", "CEL", "AUXILIARY CELLS", NodeBranch.Facility, 1, 2, 140, 1.5f, 5, UpgradeStat.PowerSeconds, 15f, "+{0} s POWER PER RUN",
            "Extra cells on the desk bus. Power only drains while a session runs; when it is flat, the run is over.", Root);
        Stat("f_seals", "SEL", "REINFORCED SEALS", NodeBranch.Facility, 2, 2, 150, 1.8f, 3, UpgradeStat.BrinkReduction, 0.15f, "-{0}% AGITATION GAIN ABOVE 80%",
            "Thicker door seals hold it back at the brink: above 80% its agitation climbs more slowly, and there is more time to calm it.", "f_cells");
        Stat("f_sedate", "SED", "SEDATIVE AEROSOL", NodeBranch.Facility, 3, 2, 230, 1.9f, 3, UpgradeStat.AgitationReduction, 0.12f, "-{0}% AGITATION GAIN",
            "A trickle of sedative in the chamber's air supply. Every subject agitates more slowly.", "f_seals");
        Add("f_reactor", "RCT", "REACTOR TAP", NodeKind.Tool, NodeBranch.Facility, 4, 2, 490,
            "A line from the site reactor straight into the desk. A much longer run on every experiment.", "f_sedate")
            .WithStat(UpgradeStat.PowerSeconds, 60f, "+{0} s POWER PER RUN");
        Stat("f_backup", "GEN", "BACKUP GENERATOR", NodeBranch.Facility, 7, 2, 4200, 1.9f, 3, UpgradeStat.PowerSeconds, 25f, "+{0} s POWER PER RUN",
            "Diesel backup for the phonetic wing, wired to every desk.", "f_reactor", "k_049");
        Stat("f_lockdown", "RSP", "RAPID RESPONSE", NodeBranch.Facility, 9, 2, 6300, 2f, 2, UpgradeStat.CalmingBonus, 0.25f, "+{0}% CALMING",
            "A drilled team in the next room backs up whatever calms the subject. Its agitation comes down faster.", "f_backup");
        Add("f_fusion", "FUS", "COLD FUSION CORE", NodeKind.Tool, NodeBranch.Facility, 12, 2, 66500,
            "An anomalous power source on loan from Site-81. The longest runs the desk can take.", "f_lockdown", "k_650")
            .WithStat(UpgradeStat.PowerSeconds, 90f, "+{0} s POWER PER RUN");

        // ---------------------------------------------------------------- facility: economy (bottom row)
        Stat("f_compress", "CMP", "DATA COMPRESSION", NodeBranch.Facility, 1, -2, 140, 1.5f, 5, UpgradeStat.KnowledgeBonus, 0.15f, "+{0}% KNOWLEDGE",
            "What the sensors send is packed tighter. All that a run gathers counts for more.", Root);
        Stat("f_log", "LOG", "CONTINUOUS LOGGING", NodeBranch.Facility, 1, 1, 130, 1.5f, 5, UpgradeStat.PassiveGain, 0.3f, "+{0} PASSIVE KNOWLEDGE / s",
            "The recorders never stop. More knowledge comes in by itself, every second that a session runs.", Root);
        Stat("f_overclock", "OVC", "SENSOR OVERCLOCK", NodeBranch.Facility, 2, -2, 170, 1.65f, 5, UpgradeStat.DataRate, 0.1f, "+{0}% KNOWLEDGE RATE",
            "Every chamber sensor samples faster. Knowledge comes in quicker on all experiments.", "f_compress");
        Stat("f_stipend", "STP", "RESEARCH STIPEND", NodeBranch.Facility, 3, -2, 200, 1.9f, 3, UpgradeStat.RunStipend, 60f, "+{0} KNOWLEDGE PER RUN",
            "The Directorate pays a flat sum for every run that ends with the room still contained.", "f_overclock");
        Add("f_grant", "GRT", "O5 RESEARCH GRANT", NodeKind.Tool, NodeBranch.Facility, 4, -2, 560,
            "A standing grant from the council. A large bonus on all knowledge gathered.", "f_stipend")
            .WithStat(UpgradeStat.KnowledgeBonus, 0.5f, "+{0}% KNOWLEDGE");
        Stat("f_mics", "MIC", "CONTACT MICROPHONES", NodeBranch.Facility, 5, -2, 770, 1.9f, 3, UpgradeStat.PassiveGain, 0.45f, "+{0} PASSIVE KNOWLEDGE / s",
            "Bolted to the outside of every chamber, they hear what the cameras miss. More knowledge comes in by itself.", "f_grant");
        Stat("f_archive", "ARC", "DEEP ARCHIVE", NodeBranch.Facility, 7, -2, 4200, 1.9f, 3, UpgradeStat.KnowledgeBonus, 0.2f, "+{0}% KNOWLEDGE",
            "Cross-referencing sessions with the Foundation's archive.", "f_mics", "k_049");
        Stat("f_peer", "REV", "PEER REVIEW", NodeBranch.Facility, 9, -2, 6300, 1.9f, 3, UpgradeStat.DataRate, 0.15f, "+{0}% KNOWLEDGE RATE",
            "Other sites check the method. Readings from every chamber are cleaner.", "f_archive");
        Stat("f_night", "NGT", "NIGHT SHIFT", NodeBranch.Facility, 10, -2, 9100, 1.9f, 3, UpgradeStat.PassiveGain, 0.75f, "+{0} PASSIVE KNOWLEDGE / s",
            "A second team reads the instruments while the operator works. More knowledge comes in by itself.", "f_peer");
        Add("f_ai", "AIC", "AUTOMATED ANALYSIS", NodeKind.Tool, NodeBranch.Facility, 12, -2, 66500,
            "An approved analysis engine reads every log. A large bonus on all knowledge gathered.", "f_night", "k_650")
            .WithStat(UpgradeStat.KnowledgeBonus, 0.75f, "+{0}% KNOWLEDGE");
        Stat("f_auto", "AUT", "STANDING OBSERVATION", NodeBranch.Facility, 14, -2, 77000, 1.9f, 3, UpgradeStat.PassiveGain, 1.5f, "+{0} PASSIVE KNOWLEDGE / s",
            "The analysis engine watches every feed and never looks away. More knowledge comes in by itself.", "f_ai");
        Add("f_ethics", "ETH", "ETHICS WAIVER", NodeKind.Tool, NodeBranch.Facility, 17, -2, 230000,
            "The Ethics Committee signs off on extended protocols. Knowledge comes in far quicker on all experiments.", "f_auto", "k_106")
            .WithStat(UpgradeStat.DataRate, 0.5f, "+{0}% KNOWLEDGE RATE");

        // ---------------------------------------------------------------- SCP-939 thermal
        Add("t_hot", "HOT", "HEAT PROFILE", NodeKind.Tool, NodeBranch.Thermal, 1, 0, 140,
            "Fits HOT on the profile strip: targets from 34 to 126 °C, worth more the hotter it gets, and another emotion to bring out.", Root);
        Add("t_power", "PWR", "THERMAL POWER KNOB", NodeKind.Tool, NodeBranch.Thermal, 2, 0, 200,
            "Fits the THERMAL POWER knob. Turned up, the chamber follows the TEMPERATURE lever twice as fast.", "t_hot");
        Add("t_humid", "HUM", "HUMIDITY CONTROL", NodeKind.Tool, NodeBranch.Thermal, 3, 0, 360,
            "Fits the HUMIDITY slider. Air as humid as the profile asks for is worth a quarter more knowledge.", "t_power");
        Add("t_press", "PRS", "PRESSURE CONTROL", NodeKind.Tool, NodeBranch.Thermal, 4, 0, 700,
            "Fits the PRESSURE slider. Air at the profile's own pressure is worth a quarter more knowledge.", "t_humid");
        Add("t_vacuum", "VAC", "VACUUM PROFILE", NodeKind.Tool, NodeBranch.Thermal, 5, 0, 1350,
            "Fits VACUUM, worth more the nearer the chamber is to 5 kPa (the pressure slider drains it), and another emotion to bring out.", "t_press");
        Add("t_cryo", "CRY", "CRYOGENIC PROFILE", NodeKind.Tool, NodeBranch.Thermal, 3, 1, 390,
            "Fits CRYOGENICS: targets from -175 to -65 °C, worth more the colder it gets, and another emotion to bring out.", "t_power");
        Add("t_vent", "VNT", "EMERGENCY VENT", NodeKind.Tool, NodeBranch.Thermal, 4, 1, 560,
            "Fits the EMERGENCY VENT toggle: abort the session, dump the chamber and calm the subject.", "t_cryo");
        Add("t_incin", "INC", "INCINERATION PROFILE", NodeKind.Tool, NodeBranch.Thermal, 5, 1, 1600,
            "Fits INCINERATION: targets from 90 to 370 °C. The most valuable profile, and nothing it brings out is calm.", "t_vent");
        // ---------------------------------------------------------------- facility: interference (beside the thermal wing, where it first happens)
        Stat("f_drills", "DRL", "COUNTERMEASURE DRILLS", NodeBranch.Facility, 1, -1, 130, 1.6f, 3, UpgradeStat.InterferenceTolerance, 0.15f, "-{0}% INTERFERENCE ESCALATION",
            "Operators drilled on the countermeasure stations. Subjects reach into the control room less often, it worsens more slowly, the setting that clears it is wider, and the handle bears more before it slips.", Root);
        Add("f_analysis", "IFA", "INTERFERENCE ANALYSIS", NodeKind.Tool, NodeBranch.Facility, 2, 1, 150,
            "The terminal names each interference and what it woke on, which is where to begin looking on the countermeasure station. Never the answer.", "t_hot");

        Stat("t_band", "CAL", "CALIBRATED THERMOCOUPLES", NodeBranch.Thermal, 2, -1, 150, 1.65f, 3, UpgradeStat.ThermalBand, 0.2f, "+{0}% TARGET BAND",
            "Finer sensors: there is more room round every target temperature.", "t_hot");
        Stat("t_insul", "INS", "CHAMBER INSULATION", NodeBranch.Thermal, 3, -1, 200, 1.7f, 3, UpgradeStat.ThermalDrift, 0.2f, "-{0}% TEMPERATURE DRIFT",
            "The chamber holds its temperature: less random drift to correct.", "t_band");
        Stat("t_yield", "SPC", "VOCAL SPECTROGRAPHY", NodeBranch.Thermal, 4, -1, 450, 1.75f, 5, UpgradeStat.ThermalData, 0.2f, "+{0}% THERMAL KNOWLEDGE",
            "Records the subject's vocalizations under thermal stress alongside the readings.", "t_humid");
        Add("t_lights", "LUX", "LIGHTING CONTROL", NodeKind.Tool, NodeBranch.Thermal, 5, -1, 840,
            "Fits the CHAMBER LIGHTS toggle. Some subjects settle in the dark (939); others move when nobody can see them (650).", "t_yield");

        Add("k_049", "049", "SCP-049 // PHONETIC WING", NodeKind.Keystone, NodeBranch.Phonetic, 6, 0, 4550,
            "Clears SCP-049 for testing and opens CAM 04 for phonetic response trials, on it or any cleared subject. Starts with two phrase cartridges, every tone of voice and a fixed carrier.", "t_vacuum");

        // ---------------------------------------------------------------- SCP-049 phonetic
        Add("p_cart", "PH2", "PHRASE CARTRIDGES II", NodeKind.Tool, NodeBranch.Phonetic, 7, 0, 4550,
            "Fits the \"How old are you?\" and \"Please help!\" cartridges.", "k_049");
        Add("p_dial", "HZ", "CARRIER DIAL", NodeKind.Tool, NodeBranch.Phonetic, 8, 0, 7700,
            "Fits the CARRIER FREQUENCY dial, fixed at 432 Hz until then.", "p_cart");
        Add("p_eq", "EQ", "INFLECTION EQUALIZER", NodeKind.Tool, NodeBranch.Phonetic, 9, 0, 14000,
            "After each transmission the light in the faders runs the way the subject wants them. A good MATCH is worth more.", "p_dial");
        Add("p_eq2", "EQ2", "HOSTILE INFLECTIONS", NodeKind.Tool, NodeBranch.Phonetic, 10, 0, 22500,
            "What is said in anger or despair brings in up to half as much again, for as long as it is heard. It provokes as before.", "p_eq");
        Add("p_cart2", "PH3", "PHRASE CARTRIDGES III", NodeKind.Tool, NodeBranch.Phonetic, 8, 1, 9100,
            "Fits the last phrase cartridge: What do you want?", "p_cart");
        Add("p_analyzer", "ANL", "SPECTRAL ANALYZER", NodeKind.Tool, NodeBranch.Phonetic, 9, 1, 14000,
            "The log reports which part of each transmission the subject responded to: phrase, inflection, carrier.", "p_cart2");
        Stat("p_damp", "DMP", "ACOUSTIC DAMPENING", NodeBranch.Phonetic, 8, -1, 6300, 1.8f, 3, UpgradeStat.PhoneticCalm, 0.2f, "-{0}% PROVOCATION",
            "Foam baffles soften hostile and shrill transmissions.", "p_cart");
        Stat("p_yield", "VSA", "VOICE STRESS ANALYSIS", NodeBranch.Phonetic, 9, -1, 9100, 1.75f, 5, UpgradeStat.PhoneticData, 0.2f, "+{0}% PHONETIC KNOWLEDGE",
            "Scores the subject's replies for stress and intent.", "p_damp");

        Add("k_650", "650", "SCP-650 // RADIATION WING", NodeKind.Keystone, NodeBranch.Radiological, 11, 0, 63000,
            "Clears SCP-650 for testing and opens CAM 06 for radiological exposure, of it or any cleared subject. Starts with visible and infrared emitters at low intensity.", "p_eq2");

        // ---------------------------------------------------------------- SCP-650 radiological
        Add("r_uv", "UV", "UV / MICROWAVE EMITTERS", NodeKind.Tool, NodeBranch.Radiological, 12, 0, 42000,
            "Fits ULTRAVIOLET and MICROWAVE on the emission strip.", "k_650");
        Add("r_stick", "INT", "INTENSITY JOYSTICK", NodeKind.Tool, NodeBranch.Radiological, 13, 0, 52500,
            "Fits the INTENSITY joystick: up to three times the output, and the dose.", "r_uv");
        Add("r_ion", "ION", "IONIZING SOURCES", NodeKind.Tool, NodeBranch.Radiological, 14, 0, 63000,
            "Fits X-RAY and GAMMA: radium and uranium sources, worth the most when the subject takes them.", "r_stick");
        Add("r_burst", "BST", "CAPACITOR BURST", NodeKind.Tool, NodeBranch.Radiological, 15, 0, 77000,
            "Fits the guarded BURST switch: one huge discharge into the subject, and a blinding flash.", "r_ion");
        Add("r_scope", "SCP", "ABSORPTION SCOPE", NodeKind.Tool, NodeBranch.Radiological, 13, 1, 45500,
            "Draws an emission's peak on the dial's scale as soon as the tuning comes near it.", "r_uv");
        Add("r_cap", "CAP", "CAPACITOR BANK", NodeKind.Minor, NodeBranch.Radiological, 15, 1, 56000,
            "More capacitors: the burst recharges faster.", "r_burst")
            .WithLevels(3, 1.6f).WithStat(UpgradeStat.RadioRecharge, 0.2f, "-{0}% BURST RECHARGE");
        Stat("r_shield", "PB", "LEAD SHIELDING", NodeBranch.Radiological, 13, -1, 35000, 1.8f, 3, UpgradeStat.RadioDose, 0.25f, "-{0}% DOSE",
            "Lead-lined walls: the chamber's dose builds more slowly.", "r_uv");
        Stat("r_yield", "SPA", "SPECTROMETRY ARRAY", NodeBranch.Radiological, 14, -1, 42000, 1.7f, 5, UpgradeStat.RadioData, 0.2f, "+{0}% RADIOLOGICAL KNOWLEDGE",
            "Measures what the subject absorbs across the whole spectrum.", "r_shield");

        Add("k_106", "106", "SCP-106 // CHEMICAL WING", NodeKind.Keystone, NodeBranch.Chemical, 16, 0, 180000,
            "Clears SCP-106 for testing and opens CAM 07 for chemical immersion, of it or any cleared subject. Starts with glycerol and mineral oil as gas.", "r_burst");

        // ---------------------------------------------------------------- SCP-106 chemical
        Add("c_vent", "VEN", "VENTILATION", NodeKind.Tool, NodeBranch.Chemical, 17, 0, 120000,
            "Fits the VENTILATION button: clear the air before toxicity climbs.", "k_106");
        Add("c_acid", "ACD", "CORROSIVE AGENTS", NodeKind.Tool, NodeBranch.Chemical, 18, 0, 145000,
            "Fits SULFURIC ACID and CAUSTIC SODA on the agent selector.", "c_vent");
        Add("c_mode", "NEB", "INJECTION MODE DIAL", NodeKind.Tool, NodeBranch.Chemical, 19, 0, 180000,
            "Fits the INJECTION MODE dial: nebulizer and fog as well as gas.", "c_acid");
        Add("c_organic", "ORG", "ORGANIC AGENTS", NodeKind.Tool, NodeBranch.Chemical, 20, 0, 225000,
            "Fits PESTICIDE and SOLVENT, the most valuable agents.", "c_mode");
        Add("c_sliders", "VLV", "DISPERSION & FLOW VALVES", NodeKind.Tool, NodeBranch.Chemical, 18, 1, 140000,
            "Fits the DISPERSION and FLOW sliders, fixed at medium until then.", "c_vent");
        Add("c_purge", "PRG", "EMERGENCY PURGE", NodeKind.Tool, NodeBranch.Chemical, 19, 1, 160000,
            "Fits the PURGE box: clear the whole chamber at once.", "c_sliders");
        Stat("c_filters", "FLT", "CARBON FILTERS", NodeBranch.Chemical, 18, -1, 105000, 1.7f, 3, UpgradeStat.ChemToxicity, 0.2f, "-{0}% TOXICITY BUILD-UP",
            "Scrubbers on the chamber's exhaust.", "c_vent");
        Stat("c_yield", "MSS", "MASS SPECTROMETER", NodeBranch.Chemical, 19, -1, 135000, 1.6f, 5, UpgradeStat.ChemData, 0.2f, "+{0}% CHEMICAL KNOWLEDGE",
            "Reads what the subject sheds into the mist.", "c_filters");

        Add("o5", "O5", "O5 COUNCIL CLEARANCE", NodeKind.Keystone, NodeBranch.Facility, 21, 0, 770000,
            "The council reads your file. Every piece of knowledge credited is doubled.", "c_organic")
            .WithStat(UpgradeStat.KnowledgeBonus, 1f, "+{0}% KNOWLEDGE");

        byId = nodes.ToDictionary(n => n.Id);
    }

    static UpgradeNode Add(string id, string code, string title, NodeKind kind, NodeBranch branch, float x, float y, float cost, string description, params string[] requires)
    {
        var node = new UpgradeNode
        {
            Id = id, Code = code, Title = title, Kind = kind, Branch = branch, Position = new Vector2(x, y),
            BaseCost = cost, Description = description, Requires = requires,
        };
        nodes.Add(node);
        return node;
    }

    static UpgradeNode Stat(string id, string code, string title, NodeBranch branch, float x, float y, float cost, float growth, int levels,
        UpgradeStat stat, float perLevel, string effect, string description, params string[] requires) =>
        Add(id, code, title, NodeKind.Minor, branch, x, y, cost, description, requires).WithLevels(levels, growth).WithStat(stat, perLevel, effect);

    static UpgradeNode WithLevels(this UpgradeNode node, int levels, float growth)
    {
        node.MaxLevel = levels;
        node.CostGrowth = growth;
        return node;
    }

    static UpgradeNode WithStat(this UpgradeNode node, UpgradeStat stat, float perLevel, string effect)
    {
        node.Stat = stat;
        node.PerLevel = perLevel;
        node.EffectFormat = effect;
        return node;
    }
}
