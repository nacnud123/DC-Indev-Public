#version 330 core

in float vAlpha;
in vec3 vColor;
in vec2 vUV;
in float vFog;

uniform vec3 fogColor;
uniform sampler2D particleTexture;

out vec4 FragColor;

void main() {
    vec4 tex = texture(particleTexture, vUV);
    if (tex.a < 0.1) discard;
    FragColor = vec4(mix(tex.rgb * vColor, fogColor, vFog), tex.a * vAlpha);
}
