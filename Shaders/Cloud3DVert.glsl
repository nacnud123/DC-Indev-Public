#version 330 core

layout(location = 0) in vec3 aPosition;
layout(location = 1) in float aShade;

out float vShade;
out float vFragDist;

uniform mat4 view;
uniform mat4 projection;
uniform vec3 origin;
uniform vec3 playerPos;

void main()
{
    vec3 worldPos = aPosition + origin;
    gl_Position = projection * view * vec4(worldPos, 1.0);
    vShade = aShade;
    vFragDist = length(worldPos.xz - playerPos.xz);
}
