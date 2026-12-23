// Where in the control room something has got to that takes it over a piece at a time (Otherworld, ColdWalls,
// HotWalls, GlassWalls, Darkness): the four places it comes in at, the walls, and what of the desk is left alone.
// All of it is set for every shader by RoomMelt when the room loads.
#ifndef SCP_ANOMALY_ARRIVAL_INCLUDED
#define SCP_ANOMALY_ARRIVAL_INCLUDED

float4 _RoomSeeds[4];    // where it comes in; w: metres it is held back there
float4 _RoomWalls[10];   // the room's walls as planes facing out (xyz normal, w distance)
float _RoomWallCount;
float _RoomTop;                  // the ceiling (m)
float4 _DeskCentre, _DeskHalf;   // the desk and monitor, reached late (w metres)
float4 _WorkCentre, _WorkHalf;   // the desktop with its controls, never bared

/// 1 inside a box, falling to 0 over soft metres outside it.
half Box(float3 p, float3 centre, float3 extent, half soft)
{
    float3 d = max(abs(p - centre) - extent, 0);
    return 1.0 - smoothstep(0.0, soft, length(d));
}

/// Metres outside the room's walls (below 0: in the room).
float Outside(float3 p)
{
    float d = -10;
    for (int i = 0; i < (int)_RoomWallCount; i++) d = max(d, dot(p, _RoomWalls[i].xyz) - _RoomWalls[i].w);
    return d;
}

/// How far a point is from where it came in (m). share: which of the four places are its own, 1 or 0 each: when
/// two of them have the room between them, a point belongs to whichever has the nearer place, and to the other
/// never. ragged: metres the border between the two is bent there.
float Arrive(float3 p, float4 share, float ragged)
{
    float own = 100, other = 100;
    for (int k = 0; k < 4; k++)
    {
        float3 d = (p - _RoomSeeds[k].xyz) * float3(1, 0.75, 1); // quicker down than along
        float metres = length(d) + _RoomSeeds[k].w;
        if (share[k] > 0.5) own = min(own, metres);
        else other = min(other, metres);
    }
    return own + smoothstep(-0.2, 0.3, own - other + ragged) * 9.0;
}

#endif
