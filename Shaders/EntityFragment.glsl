#version 330 core

in vec2 uvPersp;
noperspective in vec2 uvAffine;
uniform int uAffine;
vec2 uv;
in vec3 norm;


uniform sampler2D tex;
uniform vec3 lightDir;
uniform float ambientStrength;
uniform float sunlightLevel;
uniform float skyLight;
uniform float blockLight;
uniform float uHitFlash;
uniform float uHurt;
uniform vec3 uTint;
// 0 draws every texel, 1 only fully opaque ones, 2 only translucent ones (see DrawModelTranslucent)
uniform float uAlphaPass;
uniform float uFog;
uniform vec3 uFogColor;

out vec4 frag;
void main() {
    uv = uAffine == 1 ? uvAffine : uvPersp;
    vec4 texColor = texture(tex, uv);
    
    if (texColor.a < 0.1) 
        discard;
    if (uAlphaPass == 1.0 && texColor.a < 0.99)
        discard;
    if (uAlphaPass == 2.0 && texColor.a >= 0.99)
        discard;

    vec3 n = normalize(norm);
    float diff = max(dot(n, -lightDir), 0.0) * 0.6;
    vec3 sun = vec3(ambientStrength + diff);

    float skyLevel = max(skyLight - (1.0 - sunlightLevel), 0.0);
    float skyBright = 0.05 + 0.95 * pow(clamp(skyLevel, 0.0, 1.0), 2.4); // same curve as fragment.glsl
    vec3 skyContrib = sun * skyBright;

    float blockBright = 0.1 + blockLight * 0.9;
    vec3 blockContrib = vec3(blockBright);

    vec3 lighting = max(skyContrib, blockContrib);
    frag = vec4(texColor.rgb * uTint * lighting, texColor.a);

    frag.rgb = mix(frag.rgb, vec3(1.0, 0.0, 0.0), uHurt > 0.0 ? 0.4 : 0.0);
    frag = mix(frag, vec4(1.0), uHitFlash);
    
    frag.rgb = mix(frag.rgb, uFogColor, uFog);
}
