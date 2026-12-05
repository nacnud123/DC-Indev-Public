 #version 330 core
 
layout(location=0) in vec3 aPos;
layout(location=1) in vec2 aUV;
layout(location=2) in vec3 aNorm;
 
uniform mat4 mvp;
uniform vec2 uSnapGrid;
out vec2 uvPersp;
noperspective out vec2 uvAffine;
out vec3 norm;
 
void main() {
    gl_Position = mvp * vec4(aPos, 1.0);

    if (uSnapGrid.x > 0.0 && gl_Position.w > 0.0)
    {
        vec2 ndc = gl_Position.xy / gl_Position.w;
        ndc = floor(ndc * uSnapGrid + 0.5) / uSnapGrid;
        gl_Position.xy = ndc * gl_Position.w;
    }

    uvPersp = aUV;
    uvAffine = aUV;
    norm = aNorm;
}