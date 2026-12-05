#version 330 core

layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec2 aTexCoord;

out vec2 vTexCoord;
out vec3 vViewPos;

uniform mat4  view;
uniform mat4  projection;
uniform vec3  cameraRight;
uniform vec3  columnOrigin;
uniform float columnHeight;
uniform float scrollY;

void main()
{
    // A uniform, since view's rows aren't the camera axes under Shader.SetMatrix4
    vec3 worldPos = columnOrigin
        + cameraRight * aPosition.x
        + vec3(0.0, aPosition.y * columnHeight, 0.0);

    gl_Position = projection * view * vec4(worldPos, 1.0);

    // rain.png and snow.png are 1:4, so one repeat spans 4 blocks
    const float TEXTURE_ASPECT = 4.0;
    vTexCoord = vec2(aTexCoord.x, aTexCoord.y * (columnHeight / TEXTURE_ASPECT) + scrollY);
    vViewPos = (view * vec4(worldPos, 1.0)).xyz;
}
