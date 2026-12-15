using Godot;
using V=Godot.Vector3;

namespace Qiyu;
public partial class Aviary
{
    // Broad contact shading at furniture scale complements the short-radius SSAO on the bird.
    private void Grounding(Node3D parent)
    {
        var shader=new Shader{Code=@"shader_type spatial;
render_mode blend_mix,depth_draw_never,unshaded,cull_disabled;
uniform float strength;
void fragment() {
    vec2 st=UV*2.0-1.0;
    float k=max(0.0,1.0-dot(st,st));
    ALBEDO=vec3(.044,.025,.013);
    ALPHA=strength*k*k;
}"};
        var soft=new ShaderMaterial{Shader=shader};soft.SetShaderParameter("strength",.28f);
        var tight=new ShaderMaterial{Shader=shader};tight.SetShaderParameter("strength",.43f);
        void Contact(V at,float w,float h,bool compact=false)
        {
            Add(parent,new PlaneMesh{Size=new Vector2(w,h)},compact?tight:soft,at+V.Up*.012f,false);
        }
        Contact(new V(0,-7,0),26,16);
        Contact(new V(29,-7,12.47f),15,30,true);
        Contact(new V(10.11f,-6.90f,16.74f),10,9);
        Contact(new V(-3.6f,-7,17.3f),18,13);
        Contact(new V(-3.67f,-7,24.05f),8,8);
        Contact(new V(19.8f,-6.9f,13.8f),11,11);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
        {
            Contact(new V(i*7.27f,-7,j*4),1.72f,2.14f,true);
            Contact(new V(-3.6f+i*5.93f,-7,17.3f+j*3.2f),1.64f,1.52f,true);
            Contact(new V(29.06f+i*3.39f,-7,12.49f+j*8.62f),1.66f,1.7f,true);
        }
        foreach(int index in new[]{2,3,4,5})
            Contact(new V(sites[index].X,0,sites[index].Z+.47f),2.9f,2.87f);
        Contact(new V(11.28f,-7,-1.89f),3.32f,3.32f,true);
        Contact(new V(30.7f,-7,-3.15f),3.43f,3.43f,true);
    }
}
