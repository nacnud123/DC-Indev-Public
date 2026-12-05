#version 330 core

layout(location = 0) in vec3 aPos;
layout(location = 1) in vec2 aUV;

layout(location = 2) in mat4 instanceModel;
layout(location = 6) in float instanceAlpha;
layout(location = 7) in vec3 instanceColor;
layout(location = 8) in vec4 instanceUV;

uniform mat4 view;
uniform mat4 projection;
uniform float fogStart;
uniform float fogEnd;

out float vFog;
out float vAlpha;
out vec3 vColor;
out vec2 vUV;

void main() {
    vec3 cameraRight = vec3(view[0][0], view[1][0], view[2][0]);
    vec3 cameraUp = vec3(view[0][1], view[1][1], view[2][1]);

    vec3 worldPos = vec3(instanceModel[3]);
    float scale = length(vec3(instanceModel[0]));

    vec3 vertexPos = worldPos
        + cameraRight * aPos.x * scale
        + cameraUp * aPos.y * scale;
    
    vUV = instanceUV.xy + aUV * instanceUV.zw;

    gl_Position = projection * view * vec4(vertexPos, 1.0);
    vAlpha = instanceAlpha;
    vColor = instanceColor;

    // fragment.glsl's fog: distance from the camera, 0 before fogStart, 1 at fogEnd
    float dist = length((view * vec4(vertexPos, 1.0)).xyz);
    vFog = clamp((dist - fogStart) / max(fogEnd - fogStart, 0.0001), 0.0, 1.0);
}
