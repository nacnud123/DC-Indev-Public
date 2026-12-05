#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D uScene;
uniform vec2 uScreenSize;
uniform float uTime;

const float WOBBLE = 0.0012;
const float BAND_SPEED = 0.07;
const float BAND_HEIGHT = 0.05;
const float BAND_SHIFT = 0.012;
const float CHROMA_BLUR_PX = 4.0;
const float NOISE = 0.06;
const float SATURATION = 0.8;

float Hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float Luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

void main()
{
    vec2 uv = texCoord;
    
    float row = floor(uv.y * uScreenSize.y);
    uv.x += (Hash(vec2(row, floor(uTime * 30.0))) - 0.5) * WOBBLE;
    
    float band = fract(uTime * BAND_SPEED);
    float inBand = 1.0 - smoothstep(0.0, BAND_HEIGHT, abs(uv.y - band));
    uv.x += inBand * BAND_SHIFT * sin(uv.y * 400.0 + uTime * 20.0);
    
    vec2 px = vec2(CHROMA_BLUR_PX / uScreenSize.x, 0.0);
    vec3 sharp = texture(uScene, uv).rgb;
    vec3 soft = (texture(uScene, uv - px * 2.0).rgb + texture(uScene, uv - px).rgb + sharp
    + texture(uScene, uv + px).rgb + texture(uScene, uv + px * 2.0).rgb) * 0.2;
    vec3 col = Luma(sharp) + (soft - Luma(soft));
    col = mix(vec3(Luma(col)), col, SATURATION);
    
    float n = Hash(uv * uScreenSize + uTime * 60.0) - 0.5;
    col += n * (NOISE + inBand * 0.25);

    FragColor = vec4(clamp(col, 0.0, 1.0), 1.0);
}