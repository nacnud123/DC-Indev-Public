#version 330 core

in float vAlpha;

uniform float uFog;
uniform vec3 uFogColor;

out vec4 frag;

void main()
{
    if (vAlpha < 0.01)
        discard;

    // Black fogged the fixed-function way: the colour moves to the fog colour, the transparency stays
    frag = vec4(uFogColor * uFog, vAlpha);
}
