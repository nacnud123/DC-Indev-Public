#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D uScene;
uniform vec2 uScreenSize;
uniform vec2 uSceneSize;

const vec3 PALETTE[4] = vec3[4](
vec3(0.059, 0.220, 0.059),
vec3(0.188, 0.384, 0.188),
vec3(0.545, 0.675, 0.059),
vec3(0.608, 0.737, 0.059));

const float BRIGHTEN = .8;
const float GRID_DARK = .12;

const float BAYER4[16] = float[16](
0.0,  8.0,  2.0, 10.0,
12.0,  4.0, 14.0,  6.0,
3.0, 11.0,  1.0,  9.0,
15.0,  7.0, 13.0,  5.0);

void main()
{
    vec3 scene = texture(uScene, texCoord).rgb;
    float lum = pow(dot(scene, vec3(.299, .587, .114)), BRIGHTEN);
    
    ivec2 p = ivec2(texCoord * uSceneSize);
    float threshold = (BAYER4[(p.y & 3) * 4 + (p.x & 3)] + 0.5) / 16.0;
    int shade = clamp(int(floor(lum * 3.0 + threshold)), 0, 3);
    vec3 col = PALETTE[shade];
    
    float scale = uScreenSize.y / uSceneSize.y;
    if(scale >= 3.0)
    {
        vec2 cell = fract(texCoord * uSceneSize);
        float edge = 1.0 / scale;
        if(cell.x < edge || cell.y < edge)
                col *= 1.0 - GRID_DARK;
    }
    
    FragColor = vec4(col, 1.0);
}