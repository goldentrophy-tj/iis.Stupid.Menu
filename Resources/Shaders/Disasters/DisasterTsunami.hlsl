// The shape of the water. Tsunami.cs has the same math without the small bumps, so the player floats on what is drawn. Keep them alike
#ifndef DISASTER_TSUNAMI_INCLUDED
#define DISASTER_TSUNAMI_INCLUDED

float4 _Spot;    // where it is, and how far the water reaches from there
float4 _Way;     // the way the wave goes in xz, then two random numbers
float4 _Front;   // how far the front is, how high it is, the size, and how many seconds the disaster is old
float4 _Level;   // the water behind the front and before it, how well it can be seen, and how fast it flows

float3 Forward() { return float3(_Way.x, 0.0, _Way.y); }
float3 Side() { return float3(_Way.y, 0.0, -_Way.x); }
// Meters to the side, up, and along the way of the wave
float3 ToWave(float3 place) { place -= _Spot.xyz; return float3(dot(place, Side()), place.y, dot(place, Forward())); }
float3 FromWave(float3 at) { return _Spot.xyz + Side() * at.x + Forward() * at.z + float3(0.0, at.y, 0.0); }

float FrontLine(float side) { return _Front.x + _Front.z * (3.0 * sin(side * 0.045 + _Way.z) + 1.2 * sin(side * 0.13 + _Way.w)); }

// Behind is how many meters behind the front. Gives the height, how far up the face it is, and how much of the wave is left behind it
float3 Water(float side, float behind)
{
    float size = _Front.z;
    float top = _Front.y * (1.0 + 0.14 * sin(side * 0.07 + _Way.z) + 0.07 * sin(side * 0.19 + _Way.w + _Front.w * 0.6));
    float low = _Level.y < 0.0 ? lerp(_Level.y, min(_Level.x, 0.0), smoothstep(-1.5 * size, 0.0, behind)) : _Level.y;
    float rise = 0.3 * smoothstep(0.0, 1.6 * size, behind) + 0.7 * smoothstep(1.2 * size, 5.5 * size, behind);
    float tail = behind < 5.5 * size ? 1.0 : exp((5.5 * size - behind) / (13.0 * size));
    return float3(lerp(low, _Level.x + max(top - _Level.x, 0.0) * tail, rise), rise, tail * saturate(_Front.y / (3.0 * size)));
}

#endif
