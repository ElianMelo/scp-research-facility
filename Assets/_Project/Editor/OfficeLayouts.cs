using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static OfficeKit;
using static TripoMockupKit;

/// <summary>
/// The four control rooms, one plan per experiment, all on the same principle: one operator in one
/// lit room, glass on the dark, two doors, halls that cross outside, lamps that fail, and the
/// experiment room far down one of the halls. The desk stands in the same place in each (the
/// mockups put it there); some of what the operator needs is behind the chair, overhead or by a door.
///   Thermal, "The Crossing"   (after the user's sketch) two halls meet in a point in front of the
///                             desk, a wall of glass on each; the furnace room up a passage on the left.
///   Phonetic, "The Ward"      a window the width of the room onto a corridor and, through its far
///                             windows, a dark ward with the test cell standing in it.
///   Radiological, "The Bunker" lead slits instead of windows, and one door straight behind the
///                             chair, at the end of a long corridor whose lamps go out one by one.
///   Chemical, "The Gantry"    a glass cabin hung over a pit of storage tanks, reached by catwalks.
/// Distances are metres, x to the right and z ahead of the operator, whose eye is at (0, 1.4, -0.41).
/// </summary>
internal static class OfficeLayouts
{
    static readonly Vector2 Seat = new Vector2(0f, -0.41f);

    static Vector2 V2(float x, float z) => new Vector2(x, z);
    static Vector2 Mirror(Vector2 p) => new Vector2(-p.x, p.y);
    static Vector3 V3(Vector2 p, float y = 0f) => new Vector3(p.x, y, p.y);

    // ---------------------------------------------------------------- thermal

    internal static OfficeKit Thermal(Transform control, RenderTexture feed)
    {
        var kit = new OfficeKit(control, feed, new Style { id = "Thermal", wallRole = "PaintedWall" })
        {
            title = "THE CROSSING", panelPlace = "on the wall behind you", behind = new Vector3(0.3f, 0f, -1.5f),
        };
        Vector2 front = V2(0.95f, 1.75f), glass = V2(2.3f, 0.02f), door = V2(3.10f, -1.004f), back = V2(2.3f, -2.1f);
        var plan = new[] { Mirror(front), front, glass, door, back, Mirror(back), Mirror(door), Mirror(glass) };

        // The room.
        kit.Solid(Mirror(front), front);
        int right = kit.Window(front, glass, bays: 3);
        kit.Door(glass, door, "EAST DOOR", -1);
        var backRight = kit.Solid(door, back);
        var rear = kit.Solid(back, Mirror(back));
        var backLeft = kit.Solid(Mirror(back), Mirror(door));
        kit.Door(Mirror(door), Mirror(glass), "WEST DOOR", 1);
        int left = kit.Window(Mirror(glass), Mirror(front), bays: 3);
        kit.RoomShell(plan, "CheckerFloor", 1.3f);

        // The halls: two run along the glass and meet ahead; a passage leaves each at its middle.
        Vector2 d = V2(0.615f, 0.788f), n = V2(-0.788f, 0.615f), p = V2(-0.643f, 0.766f), q = V2(0.766f, 0.643f);
        Vector2 Outer(float k) => Mirror(glass) + n * 1.9f + d * k;
        Vector2 Inner(float k) => Mirror(glass) + n * Thick + d * k;
        Vector2 Middle(float k) => Outer(k) - n * 0.95f;
        Vector2 Way(float t) => Seat + p * t;
        Vector2 mouth = Outer(0.79f), far = mouth + p * 4.4f;
        kit.HallRun(Inner(-1.3f), Inner(-6f), Outer(-6f), mouth, far, far - q * 1.3f, far - q * 1.3f + p * 3.4f, far + q * 3.5f + p * 3.4f, far + q * 3.5f, far + q * 2.2f,
            Outer(3.04f), V2(0f, 6.05f), Mirror(Outer(3.04f)), Mirror(Outer(3.04f) + p * 2.53f), Mirror(mouth + p * 3f), Mirror(mouth), Mirror(Outer(-6f)), Mirror(Inner(-6f)), Mirror(Inner(-1.3f)));
        kit.HallShell(plan, Rect.MinMaxRect(-10.5f, -5.5f, 8f, 11f));
        kit.Cell(V3(Way(10f)), V3(p));

        // Lamps: one over each window, the rest worn.
        int overLeft = kit.Lamp(V3(Middle(1.55f), HallHeight), -52f, 9f, 0.12f, true);
        int overRight = kit.Lamp(V3(Mirror(Middle(1.55f)), HallHeight), 52f, 8f, 0.3f, true);
        int leftDoor = kit.Lamp(V3(Middle(-1.9f), HallHeight), -52f, 7f, 0.4f);
        int rightDoor = kit.Lamp(V3(Mirror(Middle(-1.9f)), HallHeight), 52f, 7f, 0.22f);
        int passage = kit.Lamp(V3(Way(6.1f), HallHeight), -40f, 7f, 0.55f);
        int cell = kit.Lamp(V3(Way(8.9f), HallHeight), -40f, 4f, 0.35f, colour: new Color(1f, 0.62f, 0.4f));
        int bay = kit.Lamp(V3(Mirror(Way(5.7f)), HallHeight), 40f, 6f, 0.85f);
        kit.Spill(overLeft, left, 20f);
        kit.Spill(overRight, right, 17f);

        // What stands in the halls.
        var bayEnd = new Line(Mirror(Outer(3.04f) + p * 2.53f), Mirror(mouth + p * 3f));
        kit.Hang("DoorLeaf", bayEnd, 1.1f, 0f, HallLayer);
        kit.Hang("SignExit", bayEnd, 1.1f, 2.25f, HallLayer);
        kit.Glow("Hall_Exit", bayEnd.At(1.1f, 2.2f, 0.35f), new Color(1f, 0.15f, 0.08f), 0.9f, 2.6f, HallLayer);
        var chair = kit.Stand("RestraintChair", V3(Mirror(Way(5.9f) + q * 0.5f)), 215f, HallLayer);
        kit.Shifts(chair, new Vector3(-0.55f, 0f, -0.8f), -28f);
        var leftWall = new Line(Outer(-6f), mouth);
        kit.Hang("EquipmentRack", leftWall, 3.1f, 0f, HallLayer);
        kit.Hang("PipeRun", leftWall, 4.6f, 1.35f, HallLayer);
        kit.Hang("GasCylinder", leftWall, 2.3f, 0f, HallLayer);
        kit.Hang("GasCylinder", leftWall, 1.9f, 0f, HallLayer);
        kit.Hang("Extinguisher", leftWall, 6.25f, 0.55f, HallLayer);
        var passageLeft = new Line(mouth, far);
        kit.Hang("JunctionBox", passageLeft, 1.1f, 1.2f, HallLayer);
        var passageRight = new Line(far + q * 2.2f, Outer(3.04f));
        kit.Hang("SignNoEntry", passageRight, 2.9f, 1.55f, HallLayer);
        var rightWall = new Line(Mirror(mouth), Mirror(Outer(-6f)));
        kit.Hang("Shelving", rightWall, 1.35f, 0f, HallLayer);
        kit.Hang("FreightCrate", rightWall, 5.85f, 0f, HallLayer);
        kit.Hang("HoseReel", rightWall, 4.75f, 1.2f, HallLayer);
        kit.Hang("SecurityCamera", rightWall, 0.55f, 2.15f, HallLayer);
        kit.Hang("SecurityCamera", leftWall, 3.75f, 2.2f, HallLayer);
        kit.Hang("OilDrum", leftWall, 5.2f, 0f, HallLayer);
        kit.Hang("JerryCan", leftWall, 5.68f, 0f, HallLayer, 0.04f);
        kit.Hang("OilDrum", passageRight, 2.2f, 0f, HallLayer);
        kit.Hang("FuseBox", rightWall, 2.6f, 1.3f, HallLayer);
        kit.Shifts(kit.Hang("TrayCart", rightWall, 3.7f, 0f, HallLayer, 0.05f), V3(-d * 0.7f), 20f);
        kit.Hang("LouverVent", new Line(Outer(3.04f), V2(0f, 6.05f)), 1.2f, 1.7f, HallLayer);

        // The room's own things.
        kit.Countermeasures(rear, 1.2f, 1.36f);
        kit.Breaker(rear, 3.5f, 1.42f);
        kit.Hang("BulletinBoard", rear, 2.3f, 1.4f, RoomLayer);
        kit.Hang("WallClock", rear, 2.4f, 2.12f, RoomLayer);
        kit.Hang("FilingCabinet", backLeft, 0.62f, 0f, RoomLayer);
        kit.Hang("Thermometer", backLeft, 1.12f, 1.1f, RoomLayer);
        kit.Hang("WaterCooler", backRight, 0.6f, 0f, RoomLayer);
        kit.Hang("Calendar", backRight, 1.05f, 1.45f, RoomLayer);
        kit.Hang("WallPhone", rear, 3.0f, 1.12f, RoomLayer);
        kit.Hang("Extinguisher", rear, 0.5f, 0.35f, RoomLayer);
        // Not in front of the breaker or the panel: the operator walks up to those.
        kit.Shifts(kit.Stand("Chair", new Vector3(-0.42f, 0f, -1.7f), 12f, RoomLayer), new Vector3(-0.06f, 0f, 0.1f), -75f);
        kit.Shifts(kit.Stand("RedBin", new Vector3(2.08f, 0f, -1.83f), 20f, RoomLayer), new Vector3(-0.06f, 0f, 0.16f), 60f);
        SetLayers(RunAlong("AirDuct", kit.root, new Vector3(-2.7f, 2.36f, -1.45f), new Vector3(2.7f, 2.36f, -1.45f)), RoomLayer);
        kit.Hang("Conduit", rear, 2.3f, 2.4f, RoomLayer);

        // Something can come from the furnace room, or out of the dead end on the right.
        kit.Route("WEST HALL",
            At(Office.Place.Far, Way(8.2f).x, Way(8.2f).y, cell), At(Office.Place.Hall, Way(4.6f).x, Way(4.6f).y, passage),
            At(Office.Place.Glass, -1.95f, 1.27f, overLeft, left), At(Office.Place.Door, -2.74f, -0.45f, leftDoor, door: 1, walk: false, ceiling: 2.06f));
        kit.Route("EAST HALL",
            At(Office.Place.Far, 3.55f, 3.9f, bay), At(Office.Place.Hall, 2.75f, 2.9f, overRight),
            At(Office.Place.Glass, 1.95f, 1.27f, overRight, right), At(Office.Place.Door, 2.74f, -0.45f, rightDoor, door: 0, walk: false, ceiling: 2.06f));
        // Its shadow goes along the far wall of the west hall, thrown by a lamp over the window, high
        // enough to be seen over the sill from the chair.
        kit.ShadowWall(leftWall, 4.3f, 7.0f, 0.95f, 2.45f, V3(Inner(0.1f) + n * 0.18f, 2.25f), 3.2f);
        kit.melt = new[] { V3(Mirror(glass)), V3(Mirror(front)), V3(front), V3(glass) };
        return kit;
    }

    // ---------------------------------------------------------------- phonetic

    internal static OfficeKit Phonetic(Transform control, RenderTexture feed)
    {
        var kit = new OfficeKit(control, feed, new Style
        {
            id = "Phonetic", wallRole = "CorrugatedWall", hallTexture = "Office_Ceiling",
            hallWall = new Color(0.62f, 0.72f, 0.7f), hallDado = new Color(0.2f, 0.4f, 0.4f), hallFloor = new Color(0.5f, 0.54f, 0.54f), hallCeiling = new Color(0.34f, 0.36f, 0.36f),
            roomSill = new Color(0.27f, 0.32f, 0.34f), lamp = new Color(0.74f, 0.92f, 1f), wet = 0.9f,
        })
        {
            title = "THE WARD", panelPlace = "on the wall behind you", behind = new Vector3(-0.25f, 0f, -1.5f),
        };
        const float W = 2.7f, F = 1.75f, B = -2.1f;
        var plan = new[] { V2(-W, F), V2(W, F), V2(W, -0.6f), V2(W, -1.9f), V2(W, B), V2(-W, B), V2(-W, -0.6f), V2(-W, 0.7f) };

        int window = kit.Window(V2(-W, F), V2(W, F), bays: 6);
        var east = kit.Solid(V2(W, F), V2(W, -0.6f));
        kit.Door(V2(W, -0.6f), V2(W, -1.9f), "EAST DOOR", -1);
        kit.Solid(V2(W, -1.9f), V2(W, B));
        var rear = kit.Solid(V2(W, B), V2(-W, B));
        var westRear = kit.Solid(V2(-W, B), V2(-W, -0.6f));
        kit.Door(V2(-W, -0.6f), V2(-W, 0.7f), "WEST DOOR", 1);
        kit.Solid(V2(-W, 0.7f), V2(-W, F));
        kit.RoomShell(plan, "DiamondFloor", 1.3f);

        // A corridor across the front, one down each side, and a ward behind the glass of the far wall.
        float s = W + Thick;
        kit.HallRun(V2(-s, B - Thick), V2(-s, -6f), V2(-4.9f, -6f), V2(-4.9f, 1.9f), V2(-9f, 1.9f), V2(-9f, 4.1f), V2(-6f, 4.1f));
        kit.HallWindow(V2(-6f, 4.1f), V2(6f, 4.1f), 0.92f, 2.32f, 8);
        kit.HallRun(V2(6f, 4.1f), V2(9f, 4.1f), V2(9f, 1.9f), V2(4.9f, 1.9f), V2(4.9f, -6f), V2(s, -6f), V2(s, B - Thick), V2(-s, B - Thick));
        kit.HallRun(V2(-6f, 4.22f), V2(-9.5f, 4.22f), V2(-9.5f, 11f), V2(9.5f, 11f), V2(9.5f, 4.22f), V2(6f, 4.22f));
        kit.HallShell(plan, Rect.MinMaxRect(-10.5f, -7f, 10.5f, 12f));
        Vector2 p = V2(-0.616f, 0.788f);
        Vector2 Way(float t) => Seat + p * t;
        kit.Cell(V3(Way(10.6f)), V3(p));

        int crossing = kit.Lamp(new Vector3(-3.9f, HallHeight, 3f), 0f, 15.3f, 0.16f, true);
        int frontLeft = kit.Lamp(new Vector3(-1.5f, HallHeight, 3f), 0f, 11.9f, 0.4f);
        int frontRight = kit.Lamp(new Vector3(2.1f, HallHeight, 3f), 0f, 13.6f, 0.18f, true);
        int farRight = kit.Lamp(new Vector3(6f, HallHeight, 3f), 0f, 11.9f, 0.6f);
        int west = kit.Lamp(new Vector3(-3.9f, HallHeight, 0.05f), 90f, 11.9f, 0.3f);
        int eastLamp = kit.Lamp(new Vector3(3.9f, HallHeight, -1.25f), 90f, 11.9f, 0.25f);
        kit.Lamp(new Vector3(-3.9f, HallHeight, -4f), 90f, 10.2f, 0.7f);
        kit.Lamp(new Vector3(3.9f, HallHeight, -4.5f), 90f, 10.2f, 0.5f);
        // The ward's lamps hang; most of them are nearly dead.
        int wardA = kit.Lamp(new Vector3(-4.4f, HallHeight, 6.7f), 0f, 11.9f, 0.5f, hangs: true);
        int wardB = kit.Lamp(new Vector3(4.9f, HallHeight, 6.2f), 0f, 12f, 0.6f, hangs: true);
        kit.Lamp(new Vector3(6.9f, HallHeight, 8.6f), 0f, 8.5f, 0.35f, hangs: true, colour: new Color(0.7f, 1f, 0.72f));
        kit.Spill(crossing, window, 46f, 80f);
        kit.Spill(frontRight, window, 46f, 80f);

        // The ward: beds, their lamps and curtains, a chair by the glass.
        var cloth = kit.Cloth("Curtain", new Color(0.4f, 0.46f, 0.44f));
        foreach (var x in new[] { -2.6f, 0.2f, 3.0f, 5.8f })
        {
            kit.Stand(x > 5f ? "AutopsyTable" : x is > 0f and < 1f ? "BareBed" : "WardBed", new Vector3(x, 0f, 8.6f), 90f, HallLayer);
            kit.Curtain(V2(x + 1.35f, 7f), V2(x + 1.35f, 10.6f), 0.35f, 2.2f, cloth);
        }
        kit.Curtain(V2(3.4f, 7f), V2(4.3f, 7f), 0.35f, 2.2f, cloth);
        kit.Stand("ExamLamp", new Vector3(3.8f, 0f, 7.6f), 200f, HallLayer);
        kit.Stand("ExamLamp", new Vector3(-3.1f, 0f, 7.4f), 160f, HallLayer);
        kit.Shifts(kit.Stand("SurgicalChair", new Vector3(6.6f, 0f, 5.4f), 25f, HallLayer), new Vector3(-0.6f, 0f, -0.3f), 35f);
        kit.Shifts(kit.Stand("InstrumentTrolley", new Vector3(-2.2f, 0f, 5.6f), 40f, HallLayer), new Vector3(-0.7f, 0f, 0.2f), 80f);
        kit.Stand("MicStand", new Vector3(-4.0f, 0f, 6.1f), 0f, HallLayer);
        var wardBack = new Line(V2(-9.5f, 11f), V2(9.5f, 11f));
        kit.Hang("MedicalStation", wardBack, 9.0f, 0f, HallLayer);
        kit.Hang("TallCabinet", wardBack, 11.7f, 0f, HallLayer);
        kit.Hang("MorgueSink", wardBack, 14.4f, 0f, HallLayer);
        kit.Stand("OrganScale", new Vector3(4.75f, 0f, 7.5f), 60f, HallLayer);
        // The corridors.
        var westOuter = new Line(V2(-4.9f, -6f), V2(-4.9f, 1.9f));
        kit.Hang("MedicalStation", westOuter, 3.6f, 0f, HallLayer);
        kit.Hang("SignBiohazard", westOuter, 6.9f, 1.55f, HallLayer);
        kit.Hang("HornSpeaker", new Line(V2(-9f, 1.9f), V2(-9f, 4.1f)), 1.1f, 2.0f, HallLayer);
        var eastOuter = new Line(V2(4.9f, 1.9f), V2(4.9f, -6f));
        kit.Hang("TallCabinet", eastOuter, 1.0f, 0f, HallLayer);
        kit.Hang("BulletinBoard", eastOuter, 2.6f, 1.35f, HallLayer);
        var rightEnd = new Line(V2(9f, 4.1f), V2(9f, 1.9f));
        kit.Hang("WardDoor", rightEnd, 1.1f, 0f, HallLayer);
        kit.Hang("SecurityCamera", westOuter, 7.45f, 2.15f, HallLayer);
        kit.Hang("BareBed", eastOuter, 5.0f, 0f, HallLayer);
        kit.Hang("SignExit", rightEnd, 1.1f, 2.25f, HallLayer);
        kit.Glow("Hall_Exit", new Vector3(8.6f, 2.2f, 3f), new Color(1f, 0.15f, 0.08f), 0.9f, 2.8f, HallLayer);

        kit.Countermeasures(rear, 1.75f, 1.36f, proud: 0.03f);
        kit.Breaker(rear, 4.0f, 1.42f);
        kit.Hang("PatchBay", rear, 2.55f, 1.2f, RoomLayer);
        kit.Hang("SpectrumAnalyzer", rear, 2.95f, 1.62f, RoomLayer);
        kit.Hang("WallClock", rear, 2.4f, 2.1f, RoomLayer);
        kit.Hang("RackC", westRear, 0.56f, 0f, RoomLayer);
        kit.Hang("CableTray", rear, 1.2f, 2.3f, RoomLayer);
        // It is on castors, right by the door: whatever comes in there has to be able to push it aside.
        kit.Shifts(kit.Hang("TapeRack", rear, 0.55f, 0f, RoomLayer), new Vector3(-0.07f, 0f, 0.05f), 9f);
        kit.Hang("CableTray", east, 1.3f, 2.3f, RoomLayer);
        kit.Shifts(kit.Stand("Chair", new Vector3(-2.2f, 0f, -0.5f), 100f, RoomLayer), new Vector3(0.1f, 0f, 0.15f), 70f);
        kit.Shifts(kit.Stand("MicStand", new Vector3(2.25f, 0f, 0.2f), -120f, RoomLayer), new Vector3(-0.4f, 0f, -0.15f), 120f);
        kit.Stand("InstrumentTrolley", new Vector3(-0.82f, 0f, -1.7f), 0f, RoomLayer);
        kit.Stand("BrainJar", new Vector3(-0.99f, 0.905f, -1.68f), 30f, RoomLayer);
        kit.Shifts(kit.Stand("SpecimenJar", new Vector3(-0.65f, 0.905f, -1.75f), 0f, RoomLayer), new Vector3(-0.08f, 0f, 0.14f), 50f);
        kit.Hang("Headphones", rear, 3.35f, 1.35f, RoomLayer);
        kit.Stand("MonitorSpeaker", new Vector3(2.42f, 0f, 0.95f), 55f, RoomLayer);

        kit.Route("WEST CORRIDOR",
            At(Office.Place.Far, Way(8.9f).x, Way(8.9f).y, wardA), At(Office.Place.Hall, -3.75f, 3.05f, crossing, walk: false),
            At(Office.Place.Glass, -1.95f, 2.35f, crossing, window), At(Office.Place.Door, -2.78f, -0.01f, west, door: 1, walk: false, ceiling: 2.06f));
        kit.Route("EAST CORRIDOR",
            At(Office.Place.Far, 5.0f, 5.9f, wardB), At(Office.Place.Hall, 3.75f, 3.05f, frontRight, walk: false),
            At(Office.Place.Glass, 1.95f, 2.35f, frontRight, window), At(Office.Place.Door, 2.78f, -1.19f, eastLamp, door: 0, walk: false, ceiling: 2.06f));
        _ = frontLeft; _ = farRight;
        kit.ShadowWall(east, 0.05f, 2.2f, 0.2f, 2.35f, new Vector3(-1.5f, 2.3f, -0.7f), 7f);
        kit.melt = new[] { V3(V2(-W, 0.7f)), V3(V2(-W, F)), V3(V2(W, F)), V3(V2(W, -0.6f)) };
        return kit;
    }

    // ---------------------------------------------------------------- radiological

    internal static OfficeKit Radiological(Transform control, RenderTexture feed)
    {
        var kit = new OfficeKit(control, feed, new Style
        {
            id = "Radiological", wallRole = "SteelWall", hallTexture = "Office_Concrete",
            hallWall = new Color(0.44f, 0.42f, 0.37f), hallDado = new Color(0.36f, 0.27f, 0.1f), hallFloor = new Color(0.32f, 0.31f, 0.29f), hallCeiling = new Color(0.27f, 0.26f, 0.24f),
            roomSill = new Color(0.3f, 0.31f, 0.33f), shutter = new Color(0.36f, 0.37f, 0.4f), lamp = new Color(1f, 0.76f, 0.44f), wet = 0.55f, gloss = 0.28f,
        })
        {
            title = "THE BUNKER", panelPlace = "on the wall to your right", behind = new Vector3(0.2f, 0f, -1.55f),
        };
        const float W = 2.1f, F = 1.75f, B = -2.2f;
        var plan = new[] { V2(-0.95f, F), V2(0.95f, F), V2(W, 0.75f), V2(W, B), V2(0.65f, B), V2(-0.65f, B), V2(-W, B), V2(-W, -1.5f), V2(-W, -0.2f), V2(-W, 0.75f) };

        kit.Solid(V2(-0.95f, F), V2(0.95f, F));
        int right = kit.Window(V2(0.95f, F), V2(W, 0.75f), 1.02f, 1.88f, 3, 0.09f, 1.05f);
        var east = kit.Solid(V2(W, 0.75f), V2(W, B));
        var rearRight = kit.Solid(V2(W, B), V2(0.65f, B));
        kit.Door(V2(0.65f, B), V2(-0.65f, B), "REAR DOOR", -1);
        var rearLeft = kit.Solid(V2(-0.65f, B), V2(-W, B));
        kit.Solid(V2(-W, B), V2(-W, -1.5f));
        kit.Door(V2(-W, -1.5f), V2(-W, -0.2f), "WEST DOOR", 1);
        var west = kit.Solid(V2(-W, -0.2f), V2(-W, 0.75f));
        int left = kit.Window(V2(-W, 0.75f), V2(-0.95f, F), 1.02f, 1.88f, 3, 0.09f, 1.05f);
        kit.RoomShell(plan, "GratingFloor", 1.3f);

        // Behind the chair a corridor runs straight away; a cross passage joins it to the west hall,
        // which goes round the room and on, slantwise, to the source room.
        Vector2 p = V2(-0.677f, 0.736f), q = V2(0.736f, 0.677f);
        Vector2 Way(float t, float side = 0f) => Seat + p * t + q * side;
        const float S = W + Thick, R = B - Thick;
        kit.HallRun(V2(-S, R), V2(-S, -7f), V2(-1.1f, -7f), V2(-1.1f, R), V2(-S, R));
        kit.HallRun(V2(S, R), V2(1.1f, R));
        kit.HallRun(V2(1.1f, R), V2(1.1f, -7f), V2(6f, -7f), V2(6f, -9f), V2(1.1f, -9f), V2(1.1f, -15f), V2(-1.1f, -15f), V2(-1.1f, -9f), V2(-4.1f, -9f), V2(-4.1f, 2.274f), V2(-5.87f, 4.2f),
            V2(-10f, 4.2f), V2(-10f, 6.9f), V2(7f, 6.9f), V2(7f, 4.2f), V2(5.87f, 4.2f), V2(4.1f, 2.274f), V2(4.1f, 0.6f), V2(S, 0.6f));
        kit.HallRun(V2(0.5f, 1.92f), V2(2.61f, 4.2f), V2(-2.61f, 4.2f), V2(-0.5f, 1.92f));
        kit.HallShell(plan, Rect.MinMaxRect(-11f, -16f, 8f, 8f));
        kit.Cell(V3(Way(9f)), V3(p));

        int overLeft = kit.Lamp(V3(Way(3.5f), HallHeight), -42.6f, 12.8f, 0.2f, true);
        int slant = kit.Lamp(V3(Way(6.6f), HallHeight), 47.4f, 11.2f, 0.5f);
        int overRight = kit.Lamp(V3(Mirror(Way(3.6f)), HallHeight), 42.6f, 11.2f, 0.35f, true);
        int lateral = kit.Lamp(new Vector3(3.6f, HallHeight, 5.4f), 0f, 9.6f, 0.75f);
        int westDoor = kit.Lamp(new Vector3(-3.15f, HallHeight, -0.9f), 90f, 11.2f, 0.3f);
        kit.Lamp(new Vector3(-3.15f, HallHeight, -4.6f), 90f, 9.6f, 0.5f);
        // The long corridor: one lamp after another, all the way down.
        int near = kit.Lamp(new Vector3(0f, HallHeight, -3.7f), 90f, 12.8f, 0.12f, true);
        int second = kit.Lamp(new Vector3(0f, HallHeight, -6f), 90f, 11.2f, 0.3f);
        int cross = kit.Lamp(new Vector3(0f, HallHeight, -8.3f), 90f, 11.2f, 0.2f);
        kit.Lamp(new Vector3(0f, HallHeight, -10.6f), 90f, 11.2f, 0.55f);
        int last = kit.Lamp(new Vector3(0f, HallHeight, -13.2f), 90f, 11.2f, 0.4f);
        kit.Spill(overLeft, left, 34f, 60f);
        kit.Spill(overRight, right, 30f, 60f);

        var corridorEnd = new Line(V2(1.1f, -15f), V2(-1.1f, -15f));
        kit.Hang("DoorLeaf", corridorEnd, 1.1f, 0f, HallLayer);
        kit.Hang("SignRadiation", corridorEnd, 1.1f, 2.25f, HallLayer);
        var corridorWest = new Line(V2(-1.1f, -7f), V2(-1.1f, R));
        kit.Hang("FuseBox", corridorWest, 1.6f, 1.25f, HallLayer);
        kit.Hang("SignRadiation", corridorWest, 3.2f, 1.5f, HallLayer);
        var corridorEast = new Line(V2(1.1f, R), V2(1.1f, -7f));
        kit.Hang("Extinguisher", corridorEast, 1.3f, 0.5f, HallLayer);
        kit.Hang("PipeRun", corridorEast, 2.7f, 1.35f, HallLayer);
        kit.Hang("WallPhone", corridorEast, 0.65f, 1.15f, HallLayer);
        kit.Hang("SecurityCamera", corridorEast, 3.85f, 2.15f, HallLayer);
        kit.Hang("SwitchBoxes", corridorWest, 2.45f, 0.75f, HallLayer);
        kit.Hang("OilDrum", corridorWest, 0.45f, 0f, HallLayer);
        kit.Shifts(kit.Stand("WasteDrum", new Vector3(-0.72f, 0f, -9.9f), 10f, HallLayer), new Vector3(0.7f, 0f, 0.9f), 90f);
        kit.Stand("WasteDrum", new Vector3(-0.7f, 0f, -10.9f), 70f, HallLayer);
        kit.Hang("DeconShower", new Line(V2(6f, -7f), V2(6f, -9f)), 1f, 0f, HallLayer);
        var westOuter = new Line(V2(-4.1f, -9f), V2(-4.1f, 2.274f));
        kit.Hang("LeadCabinet", westOuter, 6.9f, 0f, HallLayer);
        kit.Hang("RackA", westOuter, 8.15f, 0f, HallLayer);
        kit.Hang("RackD", westOuter, 10.45f, 0f, HallLayer);
        kit.Stand("FreightCrate", new Vector3(3.1f, 0f, 6.15f), 12f, HallLayer);
        kit.Stand("PowerUnit", new Vector3(3.05f, 1.05f, 6.2f), -10f, HallLayer);
        kit.Stand("SmallCrates", new Vector3(1.6f, 0f, 6.4f), -6f, HallLayer);
        kit.Stand("MeshCrate", new Vector3(5.85f, 0f, 6.2f), 30f, HallLayer);
        kit.Hang("SignRadiation", westOuter, 9.6f, 1.5f, HallLayer);
        kit.Hang("LeadBricks", new Line(V2(4.1f, 2.274f), V2(4.1f, 0.6f)), 1.0f, 0f, HallLayer);
        kit.Hang("HazmatSuit", new Line(V2(5.87f, 4.2f), V2(4.1f, 2.274f)), 1.3f, 0.2f, HallLayer);
        kit.Stand("RadSignPost", V3(Way(7.4f, 1.0f)), 30f, HallLayer);
        kit.Shifts(kit.Stand("LeadShield", new Vector3(3.2f, 0f, 1.6f), 40f, HallLayer), new Vector3(0.3f, 0f, 0.9f), 130f);
        kit.Hang("DoorLeaf", new Line(V2(7f, 6.9f), V2(7f, 4.2f)), 1.35f, 0f, HallLayer);

        kit.Countermeasures(east, 1.95f, 1.34f);
        kit.Breaker(rearLeft, 0.85f, 1.42f);
        kit.Hang("BadgeBoard", rearRight, 0.75f, 1.35f, RoomLayer);
        var files = kit.Hang("FilingCabinet", rearRight, 0.42f, 0f, RoomLayer);
        kit.fileTop = files != null ? Height(files) : 1.3f;
        kit.Hang("Chalkboard", east, 0.59f, 1.2f, RoomLayer);
        kit.Hang("WallClock", west, 0.5f, 1.75f, RoomLayer);
        kit.Hang("VentGrille", east, 1.9f, 2.15f, RoomLayer);
        kit.Hang("PipeRun", east, 1.5f, 2.38f, RoomLayer);
        kit.Shifts(kit.Stand("Chair", new Vector3(1.62f, 0f, -0.45f), -70f, RoomLayer), new Vector3(-0.1f, 0f, 0.12f), -60f);
        kit.Shifts(kit.Stand("DeadPlant", new Vector3(1.78f, 0f, 0.35f), 40f, RoomLayer), new Vector3(-0.12f, 0f, -0.35f), 70f);
        kit.Hang("Extinguisher", west, 0.2f, 0.35f, RoomLayer);

        kit.Route("SOURCE HALL",
            At(Office.Place.Far, Way(7.6f).x, Way(7.6f).y, slant), At(Office.Place.Hall, Way(4.6f).x, Way(4.6f).y, overLeft),
            At(Office.Place.Glass, -1.87f, 1.62f, overLeft, left), At(Office.Place.Door, -2.17f, -0.91f, westDoor, door: 1, walk: false, ceiling: 2.06f));
        kit.Route("REAR CORRIDOR",
            At(Office.Place.Far, 0f, -12.7f, last), At(Office.Place.Hall, 0f, -8f, cross), At(Office.Place.Hall, 0f, -4.6f, near), At(Office.Place.Door, 0.06f, -2.27f, near, door: 0, ceiling: 2.06f));
        kit.Route("EAST BAY",
            At(Office.Place.Far, 4.3f, 5.2f, lateral), At(Office.Place.Hall, 2.95f, 2.8f, overRight), At(Office.Place.Glass, 1.87f, 1.62f, overRight, right));
        _ = second;
        kit.ShadowWall(east, 0.05f, 1.55f, 0.2f, 2.35f, new Vector3(-1.75f, 2.3f, -0.6f), 6f);
        kit.melt = new[] { V3(V2(-W, -0.2f)), V3(V2(-W, 0.75f)), V3(V2(-0.95f, F)), V3(V2(0.95f, F)), V3(V2(W, 0.75f)), V3(V2(W, B)) };
        return kit;
    }

    // ---------------------------------------------------------------- chemical

    internal static OfficeKit Chemical(Transform control, RenderTexture feed)
    {
        var kit = new OfficeKit(control, feed, new Style
        {
            id = "Chemical", wallRole = "TileWall",
            hallWall = new Color(0.46f, 0.54f, 0.44f), hallDado = new Color(0.34f, 0.4f, 0.32f), hallFloor = new Color(0.16f, 0.22f, 0.13f), hallCeiling = new Color(0.16f, 0.18f, 0.15f),
            roomSill = new Color(0.4f, 0.44f, 0.4f), shutter = new Color(0.38f, 0.4f, 0.34f), lamp = new Color(0.94f, 1f, 0.74f), wet = 1f,
        })
        {
            title = "THE GANTRY", panelPlace = "on the wall behind you", behind = new Vector3(0.25f, 0f, -1.45f),
        };
        const float W = 2.2f, F = 1.75f, B = -1.95f, Pit = -4f, Roof = 5f;
        var plan = new[] { V2(-0.95f, F), V2(0.95f, F), V2(W, 0.65f), V2(W, -0.65f), V2(W, B), V2(-W, B), V2(-W, -0.65f), V2(-W, 0.65f) };

        kit.Solid(V2(-0.95f, F), V2(0.95f, F));
        int right = kit.Window(V2(0.95f, F), V2(W, 0.65f), 0.8f, 2.3f, 3);
        int side = kit.Window(V2(W, 0.65f), V2(W, -0.65f), 0.8f, 2.3f, 2);
        kit.Door(V2(W, -0.65f), V2(W, B), "EAST CATWALK", -1);
        var rear = kit.Solid(V2(W, B), V2(-W, B));
        kit.Door(V2(-W, B), V2(-W, -0.65f), "WEST CATWALK", 1);
        var west = kit.Solid(V2(-W, -0.65f), V2(-W, 0.65f));
        int left = kit.Window(V2(-W, 0.65f), V2(-0.95f, F), 0.8f, 2.3f, 3);
        kit.RoomShell(plan, "ConcreteFloor", 4f);

        // The pit: high walls, a wet floor far below, tanks standing up out of the dark.
        var pit = Rect.MinMaxRect(-11.5f, -7f, 10f, 16f);
        Vector2 bl = pit.min, tl = V2(pit.xMin, pit.yMax), tr = pit.max, br = V2(pit.xMax, pit.yMin);
        foreach (var (a, b) in new[] { (bl, tl), (tl, tr), (tr, br), (br, bl) }) kit.HallWall(a, b, Pit, Roof);
        kit.Hall.Slab(kit.hallFloor, new[] { V3(bl, Pit), V3(tl, Pit), V3(tr, Pit), V3(br, Pit) }, true);
        kit.Hall.Slab(kit.hallCeiling, new[] { V3(bl, Roof), V3(tl, Roof), V3(tr, Roof), V3(br, Roof) }, false);
        kit.Tank(-7.6f, 2.2f, 1.5f, Pit, 1.6f, kit.shutter);
        kit.Tank(-1.6f, 8.6f, 1.7f, Pit, 2.4f, kit.shutter);
        kit.Tank(3.0f, 11.2f, 2.0f, Pit, 3.1f, kit.hallWall);
        kit.Tank(6.8f, 6.6f, 1.6f, Pit, 0.6f, kit.shutter);
        kit.Tank(6.9f, 1.2f, 1.3f, Pit, 0.6f, kit.hallWall);
        kit.Tank(-8.2f, -3.2f, 1.6f, Pit, 2.2f, kit.hallWall);
        foreach (var z in new[] { 1.6f, 7.4f, 12.8f })
            kit.Hall.Box(kit.frame, new Vector3(-0.75f, Roof - 0.35f, z), new Vector3(21f, 0.5f, 0.3f), Quaternion.identity);
        for (int i = 0; i < 4; i++) kit.Hall.Bar(kit.pipe, new Vector3(-11f, 3.9f + 0.22f * i, 6.0f + 0.35f * i), new Vector3(9.8f, 3.9f + 0.22f * i, 6.0f + 0.35f * i), 0.08f + 0.03f * (i % 2), 12);

        // Catwalks: one down each side, one across the front, a narrow one along the glass, and a slant to the tank room.
        Vector2 p = V2(-0.68f, 0.733f);
        Vector2 Way(float t) => Seat + p * t;
        kit.Catwalk(V2(-3.1f, -5.5f), V2(-3.1f, 3.4f), 1.5f, true, false);
        kit.Catwalk(V2(3.1f, 8.4f), V2(3.1f, -5.5f), 1.5f, true, false);
        kit.Catwalk(V2(-3.9f, 4.15f), V2(3.9f, 4.15f), 1.5f, false, false);
        kit.Catwalk(Way(5.6f), Way(11f), 1.5f, false, true);
        kit.Catwalk(V2(-2.45f, 1.0f), V2(-0.95f, 2.32f), 0.85f, true, false);
        kit.Catwalk(V2(0.95f, 2.32f), V2(2.45f, 1.0f), 0.85f, true, false);
        kit.Cell(V3(Way(11f)), V3(p), height: 2.75f);
        // The cell stands on a pier.
        kit.Hall.Box(kit.shutter, V3(Way(12.2f), -2f), new Vector3(3.4f, 4f, 2.2f), Quaternion.LookRotation(V3(p)));
        // A lifting beam over the glass on either side.
        foreach (var s in new[] { -1f, 1f }) kit.HallBare.Bar(kit.frame, new Vector3(s * 0.7f, 2.95f, 2.75f), new Vector3(s * 3.1f, 2.95f, 0.65f), 0.09f, 10);

        int Hung(float x, float z, float intensity, float wear, bool shadows = false) =>
            kit.Lamp(new Vector3(x, 3.55f, z), 0f, intensity, wear, shadows, true, null, 118f, 9f, 3.5f, Roof);
        int overLeft = Hung(-3.0f, 2.3f, 23.4f, 0.14f, true), overRight = Hung(3.0f, 2.3f, 21.6f, 0.3f, true);
        int westDoor = Hung(-3.1f, -1.4f, 19.8f, 0.35f), eastDoor = Hung(3.1f, -1.4f, 19.8f, 0.25f);
        int slant = Hung(Way(8.2f).x, Way(8.2f).y, 19.8f, 0.5f), front = Hung(0f, 4.2f, 16.2f, 0.4f), far = Hung(6.4f, 6.0f, 22f, 0.55f);
        Hung(-3.1f, -4.6f, 16.2f, 0.6f);
        Hung(3.1f, -4.6f, 16.2f, 0.5f);
        kit.Spill(overLeft, left, 30f);
        kit.Spill(overRight, right, 28f);
        // What is in the pit gives off its own light.
        kit.Glow("Hall_PitWest", new Vector3(-5f, -2.7f, 5.5f), new Color(0.42f, 1f, 0.24f), 24f, 11f, HallLayer);
        kit.Glow("Hall_PitEast", new Vector3(5f, -2.8f, 8.5f), new Color(0.5f, 1f, 0.2f), 20f, 11f, HallLayer);
        kit.Glow("Hall_PitNorth", new Vector3(0f, -2.6f, 12.5f), new Color(0.36f, 0.9f, 0.3f), 22f, 11f, HallLayer);

        kit.Stand("GasCylinder", new Vector3(-3.65f, 0f, -3.1f), 90f, HallLayer);
        kit.Stand("GasCylinder", new Vector3(-3.65f, 0f, -3.45f), 60f, HallLayer);
        kit.Shifts(kit.Stand("ChemDrum", new Vector3(3.55f, 0f, 1.7f), 20f, HallLayer), new Vector3(-0.35f, 0f, 1.2f), 90f);
        kit.Stand("PressureVessel", new Vector3(3.4f, 0f, 4.55f), 180f, HallLayer);
        kit.Stand("OilDrum", new Vector3(3.5f, 0f, 2.4f), 70f, HallLayer);
        kit.Stand("JerryCan", new Vector3(3.62f, 0f, 1.12f), -65f, HallLayer);
        kit.Stand("OxygenTank", new Vector3(-3.5f, 0f, 1.5f), 0f, HallLayer);
        kit.Stand("OilDrum", new Vector3(-3.55f, 0f, -1.9f), 40f, HallLayer);
        kit.Stand("OozeBarrel", new Vector3(-3.55f, 0f, 0.7f), 100f, HallLayer);
        kit.Stand("ChemDrum", V3(Way(9.6f) + V2(0.42f, 0.38f)), 0f, HallLayer);

        kit.Countermeasures(rear, 1.15f, 1.36f);
        kit.Breaker(rear, 3.4f, 1.42f);
        kit.Hang("HazmatSuit", rear, 2.55f, 0.12f, RoomLayer);
        kit.Shifts(kit.Stand("JerryCan", new Vector3(0.42f, 0f, -1.77f), 8f, RoomLayer), new Vector3(-0.1f, 0f, 0.2f), 50f);
        kit.Stand("JerryCan", new Vector3(0.1f, 0f, -1.77f), -14f, RoomLayer);
        kit.Hang("GasRegulator", rear, 1.85f, 1.2f, RoomLayer);
        kit.Hang("SignBiohazard", rear, 1.85f, 1.62f, RoomLayer);
        kit.Hang("MaskRack", west, 0.65f, 1.0f, RoomLayer);
        kit.Hang("WallClock", rear, 2.2f, 2.12f, RoomLayer);
        kit.Hang("EyeWash", rear, 4.05f, 0.75f, RoomLayer);
        kit.Hang("GasDetector", west, 0.65f, 2.0f, RoomLayer);
        kit.Shifts(kit.Stand("Chair", new Vector3(1.65f, 0f, 0f), -60f, RoomLayer), new Vector3(-0.12f, 0f, -0.1f), -80f);
        kit.Shifts(kit.Stand("Sprayer", new Vector3(1.92f, 0f, -1.62f), -60f, RoomLayer), new Vector3(-0.1f, 0f, 0.3f), 110f);
        SetLayers(RunAlong("PipeBundle", kit.root, new Vector3(-2.1f, 2.4f, -1.6f), new Vector3(2.1f, 2.4f, -1.6f)), RoomLayer);

        kit.Route("WEST CATWALK",
            At(Office.Place.Far, Way(9.2f).x, Way(9.2f).y, slant, ceiling: 0f), At(Office.Place.Hall, Way(6.0f).x, Way(6.0f).y, overLeft, ceiling: 0f),
            At(Office.Place.Glass, -1.98f, 1.66f, overLeft, left, walk: false, ceiling: 2.86f), At(Office.Place.Door, -2.28f, -1.24f, westDoor, door: 1, walk: false, ceiling: 2.06f));
        kit.Route("EAST CATWALK",
            At(Office.Place.Far, 6.6f, 6.4f, far, ceiling: 0f, y: 0.6f), At(Office.Place.Hall, 3.1f, 3.6f, overRight, walk: false, ceiling: 0f),
            At(Office.Place.Glass, 1.98f, 1.66f, overRight, right, walk: false, ceiling: 2.86f), At(Office.Place.Glass, 2.66f, 0.3f, eastDoor, side, walk: false, ceiling: 0f),
            At(Office.Place.Door, 2.28f, -1.24f, eastDoor, door: 0, walk: false, ceiling: 2.06f));
        _ = front;
        kit.ShadowWall(west, 0.02f, 1.28f, 0.2f, 2.35f, new Vector3(1.75f, 2.3f, -0.3f), 6f);
        kit.melt = new[] { V3(V2(-W, -0.65f)), V3(V2(-W, 0.65f)), V3(V2(-0.95f, F)), V3(V2(0.95f, F)), V3(V2(W, 0.65f)), V3(V2(W, -0.65f)) };
        return kit;
    }
}
