#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D uScene;
uniform sampler2D uDepth;
uniform vec2 uSceneSize;
uniform float uNear;
uniform float uFar;

const float EDGE = 0.04;
const float LEVELS = 6.0;
const vec3 INK = vec3(0.05, 0.04, 0.08);
const float FADE_START = 0.5;

float ViewDepth(vec2 uv)
{
    float ndc = texture(uDepth, uv).r * 2.0 - 1.0;
    return uNear / (1.0 - ndc * (uFar - uNear) / uFar);
}

float Bend(vec2 uv, vec2 step, float inv)
{
    return abs(1.0 / ViewDepth(uv + step) + 1.0 / ViewDepth(uv - step) - 2.0 * inv);
}

void main()
{
    vec2 px = 1.0 / uSceneSize;
    float d = ViewDepth(texCoord);
    float inv = 1.0 / d;

    float bend = max(Bend(texCoord, vec2(px.x, 0.0), inv), Bend(texCoord, vec2(0.0, px.y), inv));
    float edge = step(EDGE * inv, bend);
    edge *= 1.0 - smoothstep(FADE_START * uFar, uFar, d);

    vec3 col = texture(uScene, texCoord).rgb;
    col = floor(col * LEVELS + 0.5) / LEVELS;
    FragColor = vec4(mix(col, INK, edge), 1.0);
}
