#version 330 core

in vec2 texCoord;
out vec4 FragColor;

uniform sampler2D uScene;
uniform vec2 uScreenSize;
uniform float uTime;

const float CURVE = 0.08;          // barrel bulge; 0 = flat glass
const float SCANLINE_PX = 3.0;     // screen pixels per scanline
const float SCANLINE_DARK = 0.35;  // how dark the gap between lines gets
const float MASK_DARK = 0.18;      // aperture grille: the two "other" colours are dimmed by this
const float ABERRATION_PX = 1.5;   // red/blue split at the edges, in screen pixels
const float GLOW = 0.6;            // bloom on bright areas
const float VIGNETTE = 0.30;
const float FLICKER = 0.008;

// Pushes UVs outward more the further they are from the centre, like the glass of a tube
vec2 Curve(vec2 uv)
{
    vec2 c = uv * 2.0 - 1.0;
    c *= 1.0 + CURVE * (c.yx * c.yx);
    return c * 0.5 + 0.5;
}

void main()
{
    vec2 uv = Curve(texCoord);
    if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0)
    {
        FragColor = vec4(0.0, 0.0, 0.0, 1.0);   // the bezel
        return;
    }

    vec2 px = 1.0 / uScreenSize;

    // Colour fringing grows towards the edges, as the beams converge worse there
    vec2 split = (uv - 0.5) * 2.0 * ABERRATION_PX * px;
    vec3 col;
    col.r = texture(uScene, uv + split).r;
    col.g = texture(uScene, uv).g;
    col.b = texture(uScene, uv - split).b;

    // Cheap glow: average four taps a few pixels out and add back only what's bright
    vec3 blur = texture(uScene, uv + vec2( 3.0, 0.0) * px).rgb
    + texture(uScene, uv + vec2(-3.0, 0.0) * px).rgb
    + texture(uScene, uv + vec2(0.0,  3.0) * px).rgb
    + texture(uScene, uv + vec2(0.0, -3.0) * px).rgb;
    col += max(blur * 0.25 - 0.55, 0.0) * GLOW;

    // Scanlines follow the curved UV, so they bend with the glass
    float line = 0.5 + 0.5 * cos(uv.y * uScreenSize.y / SCANLINE_PX * 6.2831853);
    col *= mix(1.0 - SCANLINE_DARK, 1.0, line);

    // Aperture grille: each screen column favours one of R, G, B
    int stripe = int(mod(gl_FragCoord.x, 3.0));
    vec3 mask = vec3(1.0 - MASK_DARK);
    mask[stripe] = 1.0;
    col *= mask;

    // Win back the brightness the lines and mask took
    col *= 1.0 + SCANLINE_DARK * 0.5 + MASK_DARK * 0.5;

    // Dark corners
    vec2 v = uv * (1.0 - uv.yx);
    col *= pow(clamp(v.x * v.y * 16.0, 0.0, 1.0), VIGNETTE);

    col *= 1.0 + FLICKER * sin(uTime * 110.0);

    FragColor = vec4(col, 1.0);
}