#ifdef GLSL

// <Semantic Name='POSITION' Attribute='a_position' />
// <Semantic Name='TEXCOORD' Attribute='a_texcoord' />

// Pass 1 (Silhouette): chiếu hình khối model lên RenderTarget2D ẩn
attribute vec3 a_position;
attribute vec2 a_texcoord;

uniform mat4 u_worldViewProjectionMatrix;

varying vec2 v_texcoord;

void main()
{
    gl_Position = u_worldViewProjectionMatrix * vec4(a_position, 1.0);
    v_texcoord = a_texcoord;
    OPENGL_POSITION_FIX;
}

#endif
