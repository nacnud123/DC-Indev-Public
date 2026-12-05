#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D uScene;
uniform vec2 uSceneSize;

const float LEVELS = 31.0;

const float BAYER4[16] = float[16](
        0.0,  8.0,  2.0, 10.0,
        12.0,  4.0, 14.0,  6.0,
        3.0, 11.0,  1.0,  9.0,
        15.0,  7.0, 13.0,  5.0);

void main(){
    vec3 col = texture(uScene, texCoord).rgb;
    
    ivec2 p = ivec2(texCoord * uSceneSize);
    float threshold = (BAYER4[(p.y & 3) * 4 + (p.x & 3)] + .5) / 16.0;
    
    col = floor(col * LEVELS + threshold) / LEVELS;
    FragColor = vec4(col, 1.0);
}