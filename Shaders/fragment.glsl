#version 330 core

in vec2 fragSkyShade;   // x = sky light, y = face shade
in vec3 fragBlockLight;
in vec3 fragNormal;
in vec2 texCoordPersp;
noperspective in vec2 texCoordAffine;
uniform int uAffine;
vec2 texCoord;
in float fragDist;
flat in float fragFluidAnim;
in vec3 fragBiomeTint;
in vec3 fragViewNormal;
in vec3 fragViewPos;

out vec4 FragColor;

uniform vec3 lightDir;
uniform vec3 lightColor;
uniform float ambientStrength;
uniform float sunlightLevel;
uniform vec3 ambientFloor;
uniform sampler2D blockTexture;
uniform int fluidType;

// Set when the bound texture isn't world.png (signs), since the tile checks below only look at UVs
uniform int disableAtlasEffects;

uniform vec3 fogColor;
uniform float fogStart;
uniform float fogEnd;
uniform float alphaOverride;

uniform vec3 dynamicLightViewPos;
uniform vec3 dynamicLightColor;
uniform float dynamicLightRadius; // <= 0 when no one nearby holds a lit item

uniform float uTime;

const float TILE = 1.0 / 16.0;

// Moving faces carry 1 for water (tile 0,9) and 0.5 for lava (1,9); their UVs may leave the tile and wrap back in
vec2 AnimateFluidTile(vec2 uv, bool lava)
{
    vec2 tile = lava ? vec2(1.0, 9.0) : vec2(0.0, 9.0);
    float speed = lava ? 0.42 : 1.25;

    vec2 local = uv / TILE - tile;
    local = fract(vec2(local.x, local.y + uTime * speed));
    return (tile + local) * TILE;
}

float LightCurve(float level)
{
    return 0.05 + 0.95 * pow(clamp(level, 0.0, 1.0), 2.4);
}

void main()
{
    texCoord = uAffine == 1 ? texCoordAffine : texCoordPersp;
    vec2 tile = floor(texCoord / TILE);
    bool atlasEnabled = disableAtlasEffects == 0;
    bool moving = fragFluidAnim > 0.25;
    bool movingLava = fragFluidAnim < 0.75;
    bool isWater = atlasEnabled && (moving ? !movingLava : tile.y == 9.0 && tile.x == 0.0);
    bool isLava  = atlasEnabled && (moving ? movingLava : tile.y == 9.0 && tile.x == 1.0);
    bool isIce   = atlasEnabled && !moving && tile.y == 0.0 && tile.x == 10.0;
    bool isVoltiteWire = atlasEnabled && !moving && tile.y == 8.0 && (tile.x == 0.0 || tile.x == 1.0);

    vec4 texColor = texture(blockTexture, moving ? AnimateFluidTile(texCoord, movingLava) : texCoord);
    if (texColor.a < 0.1)
        discard;

    vec3 skyContrib = vec3(LightCurve(max(fragSkyShade.x - (1.0 - sunlightLevel), 0.0)));

    // Kept grey here; the block light's colour is added as a glow further down
    float blockBrightness = max(fragBlockLight.r, max(fragBlockLight.g, fragBlockLight.b));
    vec3 blockContrib = vec3(0.1 + blockBrightness * 0.9);

    vec3 dynamicContrib = vec3(0.0);
    if (dynamicLightRadius > 0.0)
    {
        float dist = floor(length(fragViewPos - dynamicLightViewPos));
        float atten = clamp(1.0 - dist / dynamicLightRadius, 0.0, 1.0);
        dynamicContrib = vec3(0.1) + dynamicLightColor * atten * 0.9;
    }

    vec3 lighting = max(max(skyContrib, blockContrib), dynamicContrib) * fragSkyShade.y;
    lighting = max(lighting, max(ambientFloor, vec3(0.04)));
    vec3 baseColor = texColor.rgb * lighting * fragBiomeTint;

    // Scaled by headroom above sky light so the glow fades in daylight
    float headroom = clamp(1.0 - max(skyContrib.r, max(skyContrib.g, skyContrib.b)), 0.0, 1.0);
    baseColor += texColor.rgb * fragBlockLight * 0.9 * fragSkyShade.y * fragBiomeTint * headroom;

    float alpha = alphaOverride > 0.0 ? alphaOverride : texColor.a;
    if (isIce)
        alpha = min(texColor.a, 0.75);

    // The water and lava tiles are pale; their colour comes from here
    if (isWater)
    {
        vec3 viewDir = normalize(-fragViewPos);
        vec3 viewNorm = normalize(fragViewNormal);
        float fresnel = pow(1.0 - max(dot(viewNorm, viewDir), 0.0), 3.0);

        baseColor *= vec3(0.25, 0.5, 0.85);
        baseColor += vec3(0.5, 0.7, 0.9) * fresnel * 0.6;
        alpha = clamp(max(alpha, 0.8) + fresnel * 0.15, 0.0, 1.0);
    }
    else if (isLava)
    {
        baseColor = mix(baseColor, texColor.rgb, 0.5) * vec3(1.4, 0.55, 0.15);
        alpha = 1.0;
    }
    else if (isVoltiteWire)
    {
        float f9 = fragSkyShade.y;   // power/15, carried in faceShade
        float r = 0.05 + f9 * 0.05;
        float g = 0.25 + f9 * 0.75;
        float b = 0.15 + f9 * 0.35;
        // Unshaded, since faceShade holds power here and would turn unpowered wire black
        vec3 wireLight = max(max(max(skyContrib, blockContrib), dynamicContrib), max(ambientFloor, vec3(0.04)));
        baseColor = texColor.rgb * vec3(r, g, b) * wireLight;
        alpha = texColor.a;
    }

    float fogFactor = clamp((fogEnd - fragDist) / (fogEnd - fogStart), 0.0, 1.0);
    vec3 finalColor = mix(fogColor, baseColor, fogFactor);

    if(fluidType == 1)
        finalColor *= vec3(0.2, 0.4, 0.9);
    else if(fluidType == 2)
        finalColor *= vec3(0.9, 0.2, 0.1);

    FragColor = vec4(finalColor, alpha);
}
