using Godot;
namespace Qiyu;

// A thin dark contour follows the rendered silhouette, including the moving wing and crest.
// The overlay lives below the application controls. Background alpha is preserved.
internal partial class Ink:CanvasLayer
{
    public override void _Ready()
    {
        Layer=-1;
        var line=new ColorRect{MouseFilter=Control.MouseFilterEnum.Ignore,
            Material=new ShaderMaterial{Shader=new Shader{Code="""
                shader_type canvas_item;
                render_mode unshaded, blend_disabled;
                uniform sampler2D frame: hint_screen_texture,repeat_disable,filter_linear;
                float luma(vec4 c) {return dot(c.rgb,vec3(.299,.587,.114));}
                void fragment(){
                    vec2 p=SCREEN_UV;
                    vec2 k=SCREEN_PIXEL_SIZE*1.33;
                    vec4 sample_c=texture(frame,p);
                    vec4 a=texture(frame,p+vec2(k.x,0.));
                    vec4 b=texture(frame,p-vec2(k.x,0.));
                    vec4 c=texture(frame,p+vec2(0.,k.y));
                    vec4 d=texture(frame,p-vec2(0.,k.y));
                    float contrast=length(vec2(luma(a)-luma(b),luma(c)-luma(d)));
                    float outline=smoothstep(.145,.34,contrast);
                    float edge=smoothstep(.28,.8,max(abs(a.a-b.a),abs(c.a-d.a)));
                    vec3 base=sample_c.rgb;
                    vec3 rich=mix(vec3(luma(sample_c)),base,1.13);
                    vec3 pigment=mix(rich,vec3(.074,.094,.138),.69*max(outline,edge));
                    COLOR=vec4(pigment,sample_c.a);
                }
                """}}};
        AddChild(line);
        line.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }
}
