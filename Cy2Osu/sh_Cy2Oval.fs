#include "sh_Flashlight.h"

lowp vec4 getColourAt(highp vec2 diff, highp vec2 size, lowp vec4 originalColour)
{
    highp float radius = length(diff / max(size, vec2(0.001)));
    return vec4(originalColour.rgb, originalColour.a * smoothstep(1.0, flashlightSmoothness, radius));
}
