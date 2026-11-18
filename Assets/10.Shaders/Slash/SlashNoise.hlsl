#ifndef MELKIDU_SLASH_NOISE_INCLUDED
#define MELKIDU_SLASH_NOISE_INCLUDED

float SlashHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float2 SlashGradientHash(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return -1.0 + 2.0 * frac(sin(p) * 43758.5453);
}

float SlashGradientNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 s = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    float a = dot(SlashGradientHash(i), f);
    float b = dot(SlashGradientHash(i + float2(1.0, 0.0)), f - float2(1.0, 0.0));
    float c = dot(SlashGradientHash(i + float2(0.0, 1.0)), f - float2(0.0, 1.0));
    float d = dot(SlashGradientHash(i + float2(1.0, 1.0)), f - float2(1.0, 1.0));

    return lerp(lerp(a, b, s.x), lerp(c, d, s.x), s.y);
}

float SlashFbm(float2 p)
{
    float sum = 0.0;
    float amplitude = 0.5;

    [unroll]
    for (int octave = 0; octave < 5; octave++)
    {
        sum += amplitude * SlashGradientNoise(p);
        p = p * 2.03 + 17.1;
        amplitude *= 0.5;
    }

    return sum;
}

#endif
