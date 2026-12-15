using Godot;
using System.Collections.Generic;
using System;
namespace Qiyu.Motion;

// Keep the binding, blink, feathers, contacts, brain and eye direction identical in both styles.
// The alternate render pass is built at runtime and never edits imported resources.
public partial class CockatielRig
{
    private readonly List<(MeshInstance3D surface,int index,Material? original,Material drawn)> styles=new();
    private bool illustrated;
    private const string BandLight="""
        void light(){
            float facing = max(0.,dot(NORMAL,LIGHT));
            float bands=.08+.33*smoothstep(.055,.09,facing)+.42*smoothstep(.49,.535,facing)
                +.16*smoothstep(.89,.94,facing);
            float rim=(1.-smoothstep(.14,.26,abs(dot(NORMAL,VIEW))))*step(.18,facing);
            DIFFUSE_LIGHT+=(ALBEDO*bands+.19*rim*vec3(1.,.82,.50))*ATTENUATION*LIGHT_COLOR/PI;
            float shine=dot(NORMAL,normalize(VIEW+LIGHT));
            SPECULAR_LIGHT+=.28*step(.991,shine)*ATTENUATION*LIGHT_COLOR*pow(1.-ROUGHNESS,2.);
        }
        """;
    private const string Cel="""
        shader_type spatial;
        render_mode cull_disabled;
        uniform sampler2D paint : source_color, filter_linear_mipmap_anisotropic;
        uniform bool mapped;
        uniform bool vertex_tint;
        uniform bool linearize;
        uniform vec4 tint : source_color;
        uniform float matte;
        void fragment(){
            vec3 value=tint.rgb;
            if(mapped)value*=textureLod(paint,UV,2.8).rgb;
            if(vertex_tint)value*=linearize?pow((COLOR.rgb+vec3(.055))/1.055,vec3(2.4)):COLOR.rgb;
            if(!FRONT_FACING)NORMAL=-NORMAL;
            ALBEDO=clamp(mix(vec3(dot(value,vec3(.299,.587,.114))),value,1.34)*1.16,vec3(.007),vec3(1.0));
            ROUGHNESS=matte;
        }
        """;
    private void SetIllustration(bool on)
    {
        if(illustrated==on)return;
        illustrated=on;
        if(styles.Count==0)
        {
            var shader=new Shader{Code=Cel+"\n"+BandLight};
            var materials=new Dictionary<ulong,Material>();
            void Style(Node n)
            {
                if(n is MeshInstance3D m && m.Mesh!=null && m.MaterialOverride==null)
                {
                    for(int i=0;i<m.Mesh.GetSurfaceCount();i++)
                    {
                        if(m.GetActiveMaterial(i) is not BaseMaterial3D src)continue;
                        if(!materials.TryGetValue(src.GetInstanceId(),out var drawing))
                        {
                            var pen=new ShaderMaterial{Shader=shader};
                            pen.SetShaderParameter("mapped",src.AlbedoTexture!=null);
                            pen.SetShaderParameter("vertex_tint",src.VertexColorUseAsAlbedo);
                            pen.SetShaderParameter("linearize",src.VertexColorIsSrgb);
                            if(src.AlbedoTexture!=null) pen.SetShaderParameter("paint",src.AlbedoTexture);
                            pen.SetShaderParameter("tint",src.AlbedoColor);
                            pen.SetShaderParameter("matte",src.Roughness);
                            drawing=pen;materials[src.GetInstanceId()]=pen;
                        }
                        styles.Add((m,i,m.GetSurfaceOverrideMaterial(i),drawing));
                    }
                }
                foreach(var child in n.GetChildren())Style(child);
            }
            Style(this);
        }
        foreach(var e in styles)e.surface.SetSurfaceOverrideMaterial(e.index,on?e.drawn:e.original);
        _skin?.DrawStyle(on,BandLight);
    }
    public void SetLook(bool cartoon,float shade)
    {
        SetIllustration(cartoon);
        _skin?.Tint(shade);
    }
}
