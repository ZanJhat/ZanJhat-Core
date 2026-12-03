#ifdef GLSL

// <Semantic Name='POSITION' Attribute='a_position' />
// <Semantic Name='COLOR' Attribute='a_color' />
// <Semantic Name='TEXCOORD' Attribute='a_texcoord' />

// Vertex shader vẽ quad toàn màn hình cho hậu kỳ Outline
attribute vec3 a_position;
attribute vec4 a_color;
attribute vec2 a_texcoord;

varying vec2 v_texcoord;

void main()
{
    gl_Position = vec4(a_position.xy, 0.0, 1.0);
    v_texcoord = a_texcoord;
    OPENGL_POSITION_FIX;
}

#endif
