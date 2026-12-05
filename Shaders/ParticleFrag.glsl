#version 330 core

in vec2 texCoord;
in vec3 tint;
in float vFog;

uniform vec3 fogColor;
uniform sampler2D blockTexture;

out vec4 FragColor;

void main() {
    vec4 texColor = texture(blockTexture, texCoord);
    if (texColor.a < 0.1) discard;
    FragColor = vec4(mix(texColor.rgb * tint, fogColor, vFog), texColor.a);
}
