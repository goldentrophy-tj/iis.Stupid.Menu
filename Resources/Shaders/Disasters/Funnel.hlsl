// The shape of the tornado. Tornado.cs has the same numbers
#ifndef FUNNEL_INCLUDED
#define FUNNEL_INCLUDED

float4 _Base;            // where it stands, and how high it is
float4 _Bend1, _Bend2, _Bend3; // how far the middle is from the base at h, h*h and h*h*h
float4 _Wide;            // radius at the ground, more of it on the way up, more of it in the cloud, and how far it has turned
float4 _Dust;            // color of the dirt, and how much of it there is

float3 Middle(float h) { return _Base.xyz + float3(0.0, _Base.w * h, 0.0) + (_Bend1.xyz + (_Bend2.xyz + _Bend3.xyz * h) * h) * h; }
float Radius(float h) { float cloud = h * h * h; cloud *= cloud; return _Wide.x + _Wide.y * h * sqrt(h) + _Wide.z * cloud * h; }

#endif
