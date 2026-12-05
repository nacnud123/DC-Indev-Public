#version 330 core

in vec2 vTexCoord;
in vec3 vViewPos;
out vec4 FragColor;

uniform sampler2D weatherTexture;
uniform float opacity;
uniform float fogStart;
uniform float fogEnd;
uniform vec3 fogColor;

void main()
{
    vec4 texSample = texture(weatherTexture, vTexCoord);

    if (texSample.a < 0.05)
        discard;

    // fragment.glsl's fog, per pixel: a column spans near and far, so per vertex would smear it
    float fog = clamp((length(vViewPos) - fogStart) / max(fogEnd - fogStart, 0.0001), 0.0, 1.0);
    FragColor = vec4(mix(texSample.rgb, fogColor, fog), texSample.a * opacity);
}
