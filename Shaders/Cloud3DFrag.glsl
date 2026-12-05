#version 330 core

in float vShade;
in float vFragDist;
out vec4 FragColor;

uniform vec3 cloudColor;
uniform vec3 fogColor;
uniform float fogStart;
uniform float fogEnd;

void main()
{
    vec3 color = cloudColor * vShade;
    float fogFactor = clamp((fogEnd - vFragDist) / (fogEnd - fogStart), 0.0, 1.0);
    FragColor = vec4(mix(fogColor, color, fogFactor), 1.0);
}
