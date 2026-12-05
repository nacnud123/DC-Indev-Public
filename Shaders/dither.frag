#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D uScene;
uniform vec2 uSceneSize;

const vec3 INK = vec3(0.10, 0.09, 0.14);
const vec3 PAPER = vec3(0.93, 0.89, 0.78);
const float CONTRAST = 1.25;

float Bayer8(ivec2 p)
{
    int x = p.x & 7;
    int xy = x ^ (p.y & 7);
    int v = ((xy & 1) << 5) | ((x & 1) << 4) | ((xy & 2) << 2) | ((x & 2) << 1) | ((xy & 4) >> 1) | ((x & 4) >> 2);
    return (float(v) + 0.5) / 64.0;
}

void main()
{
    float lum = dot(texture(uScene, texCoord).rgb, vec3(0.299, 0.587, 0.114));
    lum = clamp((lum - 0.5) * CONTRAST + 0.5, 0.0, 1.0);

    ivec2 p = ivec2(texCoord * uSceneSize);
    FragColor = vec4(lum > Bayer8(p) ? PAPER : INK, 1.0);
}