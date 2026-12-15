using System;
using Godot;
using Qiyu.Core;
using V=Godot.Vector3;

namespace Qiyu;

// All geometry stays in the indoor coordinate frame (dm).
public partial class Aviary
{
    private Node3D slider=null!,louver=null!,waterColumn=null!;
    private readonly Node3D[] drapes=new Node3D[2], guides=new Node3D[9];
    private readonly Node3D[,] curtainRings=new Node3D[2,11];
    private StandardMaterial3D coolerPilot=null!,heaterPilot=null!,evapPilot=null!,bulb=null!;
    private OmniLight3D readingLight=null!;
    private float aperture,drawn,angleVane,angleGuide,dayFill,nightFill;
    private RoomClimate? lastClimate;

    private void Opening(Node3D wall)
    {
        // The fixed insect screen is behind the complete sliding frame. Filter the
        // threads analytically to avoid moire on the long lens of the room camera.
        var net=new ShaderMaterial{Shader=new Shader{Code=@"shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never;
void fragment(){
    vec2 p=UV*vec2(24.,47.);
    vec2 footprint=max(fwidth(p),vec2(.0001));
    vec2 wire=1.-smoothstep(vec2(.012),vec2(.012)+footprint,abs(fract(p)-.5));
    wire*=1.-smoothstep(vec2(.22),vec2(.63),footprint);
    ALBEDO=vec3(.078,.122,.105);
    ALPHA=.045+.32*max(wire.x,wire.y);
}"}};
        var glass=new ShaderMaterial{Shader=new Shader{Code=@"shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never;
void fragment(){
    float k=UV.y-.26*UV.x;
    float gloss=.45*exp(-pow(12.*abs(k-.44),2.))+.58*exp(-pow(50.*abs(k-.55),2.));
    ALBEDO=vec3(.62,.79,.88);
    ALPHA=.046+.08*gloss;
}"}};
        var screen=new QuadMesh{Size=new Vector2(5.42f,10.34f)};
        Add(wall,screen,net,new V(23.43f,8.52f,-8.26f),false);
        foreach(int sign in new[]{-1,1})
        {
            var sash=Group(wall,new V(20.7f+2.73f*sign,8.51f,sign>0?-7.72f:-8.02f));
            if(sign>0)slider=sash;
            Add(sash,screen,glass,V.Zero,false);
            foreach(int side in new[]{-1,1})
            {
                Box(sash,V.Right*(2.66f*side),new V(.18f,10.41f,.192f),ivory,.023f);
                Box(sash,V.Up*(5.1f*side),new V(5.36f,.181f,.19f),ivory,.021f);
                Box(sash,V.Right*(2.565f*side),new V(.042f,10.04f,.145f),Paint("778578"),0,false);
            }
        }
        // Recessed brass pull stays behind the cloth, including at full travel.
        Box(slider,new V(2.65f,-1.8f,.115f),new V(.17f,1.26f,.072f),brass,.036f);
        Box(slider,new V(2.65f,-1.8f,.149f),new V(.085f,1.05f,.023f),dark,.014f);
        foreach(int side in new[]{-1,1})
            Box(wall,new V(20.7f,8.51f+side*5.187f,-7.72f),new V(10.96f,.104f,.25f),brass,.028f);
    }
    private void Drape(Node3D wall,int side)
    {
        int part=side>0?1:0;
        float edgeX=20.7f+side*11.52f;
        var st=new SurfaceTool();st.Begin(Mesh.PrimitiveType.Triangles);
        const int folds=120,levels=16;
        V Vertex(float u,float v)
        {
            float f=u*8*Mathf.Tau+.18f*Mathf.Sin(u*23f+part)+.26f*v*v*Mathf.Sin(u*14f+part);
            float hem=.042f*Mathf.Sin(f+.9f)*v*v;
            return new V(-side*u,18.48f-14.87f*v+hem,-6.91f+.141f*Mathf.Sin(f)+.028f*v);
        }
        void Point(int x,int y)
        {
            float u=x/(float)folds,v=y/(float)levels;
            V du=Vertex(u+.0005f,v)-Vertex(u-.0005f,v);
            V dv=Vertex(u,v+.0005f)-Vertex(u,v-.0005f);
            st.SetNormal(du.Cross(dv).Normalized()*side);
            st.SetUV(new Vector2(u,v));st.AddVertex(Vertex(u,v));
        }
        for(int i=0;i<folds;i++)for(int j=0;j<levels;j++)
        {
            int a=side>0?i:i+1,b=side>0?i+1:i;
            Point(a,j);Point(a,j+1);Point(b,j);
            Point(b,j);Point(a,j+1);Point(b,j+1);
        }
        st.Index();
        var textile=new ShaderMaterial{Shader=new Shader{Code=@"shader_type spatial;
render_mode cull_disabled;
void fragment(){
    float h=UV.y;
    float border=smoothstep(.933,.935,h)-smoothstep(.964,.966,h);
    float stitch=smoothstep(.924,.926,h)-smoothstep(.93,.932,h);
    float seam=smoothstep(.976,.98,h)+1.-smoothstep(.017,.021,h);
    float fold=.90+.092*sin(UV.x*50.2655+.23);
    ALBEDO=fold*mix(mix(vec3(.873,.799,.651),vec3(.318,.483,.413),border),
        vec3(.662,.492,.263),stitch)*(1.-.127*seam);
    ROUGHNESS=.96;
}"}};
        drapes[part]=Add(wall,st.Commit(),textile,V.Right*edgeX);
        drapes[part].Scale=new V(2.23f,1,1);
        var ring=new TorusMesh{InnerRadius=.123f,OuterRadius=.162f,RingSegments=9,Rings=14};
        for(int i=0;i<=10;i++)
        {
            var r=Add(wall,ring,brass,new V(edgeX-side*i*.223f,18.59f,-6.94f),false);
            r.Rotation=V.Back*1.571f;
            curtainRings[part,i]=r;
        }
    }
    private static StandardMaterial3D Pilot(string color)=>new()
    {
        AlbedoColor=new Color("778878"),EmissionEnabled=true,Emission=new Color(color),
        EmissionEnergyMultiplier=0,Roughness=.33f
    };
    private void Lamp(Node3D lamp)
    {
        bulb=Pilot("ffda95");bulb.AlbedoColor=new Color("e9ddc4");
        Oval(lamp,new V(1.44f,3.49f,-.14f),new V(.965f,.191f,.965f),bulb).RotateZ(-.19f);
    }
    private void Appliances(Node3D scene)
    {
        Cooler();
        Radiator();
        Evaporator(scene);
        // Keep light independent of the camera's close-up prop culling.
        var pos=RoomClimate.LampPosition;
        readingLight=new OmniLight3D{Position=new V(pos.X,pos.Y,pos.Z),
            LightColor=new Color("ffd29a"),LightEnergy=0,OmniRange=17f,OmniAttenuation=1.36f,ShadowEnabled=false};
        scene.AddChild(readingLight);
    }
    private void Cooler()
    {
        var g=Group(east,new V(33.03f,17,5));g.RotateY(-Mathf.Pi*.5f);
        var shell=Paint("f6f3e7",.29f);
        var gasket=Paint("84938d",.48f);
        var inset=Paint("263a39",.62f);
        Box(g,new V(0,0,-.16f),new V(8.82f,2.91f,1.58f),Paint("e3e2d6",.41f),.29f);
        Box(g,new V(0,.35f,.511f),new V(8.86f,2.22f,.856f),shell,.259f);
        Box(g,new V(0,-.787f,.64f),new V(8.34f,.071f,.365f),gasket,.031f);
        Box(g,new V(0,-1.062f,.506f),new V(7.99f,.57f,.497f),inset,.089f);
        for(int i=0;i<9;i++)
            guides[i]=Box(g,new V((i-4)*.884f,-1.061f,.771f),new V(.046f,.488f,.274f),gasket,.011f,false);
        louver=Group(g,new V(0,-1.318f,.92f));
        Box(louver,V.Up*.253f,new V(8.04f,.553f,.084f),shell,.041f);
        Box(g,new V(0,.133f,.944f),new V(.82f,.084f,.026f),gasket,.012f,false);
        coolerPilot=Pilot("5fe9c9");
        Box(g,new V(3.394f,-.27f,.945f),new V(.467f,.097f,.041f),coolerPilot,.019f,false);
        for(int i=0;i<4;i++)
            Box(g,new V(0,1.451f,-.69f+.215f*i),new V(7.4f,.024f,.077f),gasket,0,false);
        // Short vinyl line-set cover to the wall penetration.
        Box(g,new V(5.12f,.075f,-.794f),new V(1.57f,.49f,.31f),shell,.089f);
        Box(g,new V(5.91f,.081f,-.804f),new V(.31f,.61f,.323f),shell,.058f);
    }
    private void Radiator()
    {
        var g=Group(west,new V(-11.30f,-3.28f,11.61f));g.RotateY(Mathf.Pi*.5f);
        var enamel=Paint("ece8d9",.38f);
        var pipe=Paint("b2926b",.4f,.55f);
        foreach(int s in new[]{-1,1})
        {
            float x=4.57f*s;
            Beam(g,new V(-4.21f,s*2.25f,0),new V(4.21f,s*2.25f,0),.205f,enamel,-1,16);
            Beam(g,new V(x,-3.68f,0),new V(x,-2.25f,0),.107f,pipe,-1,14);
            Beam(g,new V(x,-3.69f,0),new V(x,-3.62f,0),.227f,brass,-1,16);
            Beam(g,new V(4.04f*s,-2.25f,0),new V(x,-2.25f,0),.125f,pipe,-1,14);
            Oval(g,new V(x,-2.25f,0),V.One*.178f,brass);
            Beam(g,new V(x,-2.79f,0),new V(x,-2.66f,0),.167f,brass,-1,6);
        }
        for(int i=0;i<13;i++)
            Box(g,new V((i-6)*.655f,0,0),new V(.536f,4.99f,.87f),enamel,.244f);
        Beam(g,new V(4.1f,2.25f,0),new V(4.7f,2.25f,0),.141f,brass);
        Beam(g,new V(4.42f,2.25f,0),new V(4.99f,2.25f,0),.293f,ivory);
        heaterPilot=Pilot("ff9542");
        Beam(g,new V(4.55f,2.25f,0),new V(4.66f,2.25f,0),.303f,heaterPilot);
    }
    private void Evaporator(Node3D scene)
    {
        var g=Group(scene,new V(-7.11f,.45f,19.21f));g.RotateY(.5f);
        obstructions.Add((g,new V(-7.11f,1.86f,19.21f),1.67f));
        Pot(g,V.Zero,verdigris,(0,0),(.92f,0),(1.041f,.063f),(1.089f,.29f),(1.086f,.56f),(.91f,.71f),(0,.71f));
        Pot(g,V.Zero,ivory,(1.091f,.398f),(1.128f,.481f),(1.12f,.62f),(1.078f,2.282f),
            (1.062f,2.384f),(.96f,2.461f),(0,2.461f));
        Pot(g,V.Zero,brass,(1.074f,2.28f),(1.08f,2.29f),(1.08f,2.332f),(1.072f,2.337f));
        var teal=Paint("488279",.55f);
        Pot(g,V.Zero,teal,(.944f,2.46f),(.96f,2.49f),(.842f,2.58f),(.775f,2.57f),(.74f,2.49f),(0,2.49f));
        // Slatted dry-air outlet. This is an evaporative wick, so there is no fog emitter.
        Box(g,new V(0,1.409f,1.105f),new V(.293f,1.298f,.083f),verdigris,.041f);
        waterColumn=Box(g,new V(0,1.408f,1.152f),new V(.148f,1.15f,.04f),Paint("72c5bb",.24f),.018f,false);
        for(int i=0;i<4;i++)
            Box(g,new V(.105f,.856f+i*.365f,1.163f),new V(.085f,.024f,.025f),ivory,0,false);
        for(int i=-4;i<=4;i++)
        {
            float x=i*.161f;
            Box(g,new V(x,2.532f,0),new V(.052f,.056f,2*Mathf.Sqrt(.588f-x*x)),ivory,.024f,false);
        }
        evapPilot=Pilot("94fbdb");
        Oval(g,new V(0,.233f,1.086f),new V(.083f,.046f,.022f),evapPilot);
    }
    public void ShowClimate(RoomClimate? climate)
    {
        if(Layout<3)return;
        // Recording/replay paths can omit a climate. Restore baseline geometry as well as the lighting.
        bool restore=climate==null;
        if(restore && lastClimate==null)return;
        bool snap=climate!=lastClimate;
        lastClimate=climate;
        float blend=snap?1:1-Mathf.Exp(-14f*(float)GetProcessDeltaTime());
        static float Approach(float x,float dst,float k)=>Mathf.Abs(x-dst)<.0004f?dst:Mathf.Lerp(x,dst,k);
        float w=(float)(climate?.Window??0)*.01f;
        float d=(float)(climate?.Curtain??0)*.01f;
        if(aperture!=w)
        {
            aperture=Approach(aperture,w,blend);
            slider.Position=new V(23.43f-5.31f*aperture,8.51f,-7.72f);
        }
        if(drawn!=d)
        {
            drawn=Approach(drawn,d,blend);
            float width=Mathf.Lerp(2.23f,11.64f,drawn);
            for(int k=0;k<2;k++)
            {
                drapes[k].Scale=new V(width,1,1);
                for(int i=0;i<=10;i++)
                    curtainRings[k,i].Position=new V(20.7f+(2*k-1)*(11.52f-i*width*.1f),18.59f,-6.94f);
            }
        }
        bool ac=climate?.Mode==RoomMode.Cool;
        float fan=ac?(float)climate!.Fan*.01f:0;
        var destination=At(climate?.Direction??Site.Tree)-new V(33,17,5);
        float yaw=ac?Mathf.Atan2(destination.Z,-destination.X):0;
        float pitch=ac?Mathf.Atan2(-destination.Y,new Vector2(destination.X,destination.Z).Length()):0;
        float target=ac?Mathf.Pi*.5f+.71f*pitch+.042f*fan:0;
        if(angleVane!=target)
        {
            angleVane=Approach(angleVane,target,blend);
            louver.Rotation=V.Right*angleVane;
        }
        if(angleGuide!=yaw)
        {
            angleGuide=Approach(angleGuide,yaw,blend);
            foreach(var blade in guides)blade.Rotation=V.Up*angleGuide;
        }
        coolerPilot.EmissionEnergyMultiplier=ac?(climate!.Cooling>0?2.1f:.77f):0;
        heaterPilot.EmissionEnergyMultiplier=climate?.Mode==RoomMode.Heat?(climate.Heating>0?1.25f:.46f):0;
        evapPilot.EmissionEnergyMultiplier=climate?.MistRate>0?1.56f:0;
        float fill=(float)(climate?.Tank??2000)/2000;
        waterColumn.Visible=fill>.005f;
        waterColumn.Scale=new V(1,Mathf.Max(.005f,fill),1);
        waterColumn.Position=new V(0,.833f+fill*.575f,1.152f);
        if(restore){OutdoorLight(1-dusk);readingLight.LightEnergy=0;bulb.EmissionEnergyMultiplier=0;sun.LookAt(new V(-.68f,-1,.54f),V.Up);return;}

        var room=climate!;
        float lamp=Mathf.Clamp((float)(room.Lamp*room.LuxGain+room.LuxOffset)/520f,0,1.75f);
        // Keep coloured sky radiance separate from the warm lamp.
        dayFill=Approach(dayFill,(float)room.Daylight,blend);
        nightFill=Approach(nightFill,Mathf.Sqrt(lamp),blend);
        var sky=new Color("aacfff").Lerp(new Color("ffe3bf"),dayFill);
        float hour=room.Automatic?(float)room.Hour:13;
        float angle=Mathf.Clamp((15-hour)*.29f,-1.1f,1.6f);
        float up=Mathf.Clamp(1.24f-.22f*Mathf.Abs(hour-12.5f),.14f,1.24f);
        sun.LookAt(new V(-angle,-up,1f),V.Up);
        sun.LightEnergy=.22f+1.59f*dayFill;
        sun.LightColor=sky;
        edge.LightColor=new Color("9ebefa").Lerp(new Color("ffefd4"),dayFill).Lerp(new Color("ffd6a3"),.6f*nightFill);
        edge.LightEnergy=.31f+.72f*dayFill+.27f*nightFill;
        env.AmbientLightColor=new Color("789aca").Lerp(new Color("e2f1ff"),dayFill).Lerp(new Color("ffe2b5"),.49f*nightFill);
        env.AmbientLightEnergy=.39f+.1f*dayFill+.088f*nightFill;
        env.BackgroundColor=new Color("314971").Lerp(new Color("ebf4ff"),dayFill).Lerp(new Color("efd6ac"),.24f*nightFill);
        OutdoorLight(Mathf.Clamp((float)Math.Sqrt(room.Outside.Sun/180),0,1));
        readingLight.LightEnergy=9.25f*nightFill;
        bulb.EmissionEnergyMultiplier=2.75f*nightFill;
    }
}
