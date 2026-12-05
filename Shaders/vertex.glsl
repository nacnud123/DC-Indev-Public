#version 330 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aSkyShade;    // x = sky light, y = face shade, z = 1 moving water, 0.5 moving lava
layout (location = 6) in vec3 aBlockLight;
layout (location = 2) in vec3 aNormal;
layout (location = 3) in vec2 aTexCoord;    // atlas UV in 1/32768 steps, see ChunkVertex.UV_SCALE
layout (location = 5) in vec3 aBiomeTint;

out vec2 fragSkyShade;
out vec3 fragBlockLight;
out vec3 fragNormal;
out vec2 texCoordPersp;
noperspective out vec2 texCoordAffine;
out float fragDist;
// Flat, so an edge between still and flowing fluid isn't half animated
flat out float fragFluidAnim;
out vec3 fragBiomeTint;
out vec3 fragViewNormal;
out vec3 fragViewPos;

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;
// Fluid pull along the view ray against z-fighting; polygon offset grew with distance
uniform float depthNudge;
uniform vec2 uSnapGrid;

invariant gl_Position;

void main()
{
    vec4 viewPos = view * model * vec4(aPosition, 1.0);
    float viewDist = length(viewPos.xyz);
    if (viewDist > depthNudge)
        viewPos.xyz -= viewPos.xyz / viewDist * depthNudge;
    gl_Position = projection * viewPos;

    if (uSnapGrid.x > 0.0 && gl_Position.w > 0.0)
    {
        vec2 ndc = gl_Position.xy / gl_Position.w;
        ndc = floor(ndc * uSnapGrid + 0.5) / uSnapGrid;
        gl_Position.xy = ndc * gl_Position.w;
    }
    
    fragSkyShade = aSkyShade.xy;
    texCoordPersp = aTexCoord * (1.0 / 32768.0);
    texCoordAffine = texCoordPersp;
    fragBlockLight = aBlockLight;
    fragNormal = aNormal;
    fragDist = length(viewPos.xyz);
    fragBiomeTint = aBiomeTint;
    fragFluidAnim = aSkyShade.z;
    fragViewNormal = mat3(view * model) * aNormal;
    fragViewPos = viewPos.xyz;
}
