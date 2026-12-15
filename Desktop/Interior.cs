using Godot;
using System;
using System.Collections.Generic;
using Qiyu.Core;
using V=Godot.Vector3;
namespace Qiyu;

public partial class Aviary
{
    private Node3D west=null!,east=null!,north=null!,south=null!;
    private readonly List<(Node3D Node,V Center,float Radius)> obstructions=new();
    private readonly Shader pane=new(){Code=@"shader_type spatial;
render_mode cull_disabled;
uniform vec3 pigment : source_color;
uniform bool sky;
uniform bool foliage;
uniform float lightness = 1.;
varying vec3 point;
void vertex() {
    point=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
}
void fragment() {
    vec3 c=CAMERA_POSITION_WORLD;
    float t=(c.z+8.)/max(.001,c.z-point.z);
    vec3 at=mix(c,point,t);
    if(at.x<9.68 || at.x>31.72 || at.y<3.13 || at.y>17.91 || t<0.0 || t>1.0) discard;
    if (sky){
        ALBEDO=vec3(0.);
        EMISSION=mix(vec3(.025,.046,.09),mix(vec3(1.,.91,.71),vec3(.53,.81,1.),smoothstep(5.,26.,point.y)),lightness);
    } else {
        float shade=1.;
        if(foliage) {
            shade=.85+.1*sin(point.z*3.1+point.x*2.25)+.085*cos(point.y*5.1-point.x*.87);
            shade*=.86+.09*sin(12.*point.x+17.*point.z)+.08*cos(13.*point.y+11.*point.z);
        }
        ALBEDO=pigment*shade*mix(vec3(.023,.039,.135),vec3(1.),lightness);
    }
    ROUGHNESS=.93;
}"};
    private ShaderMaterial daylight=null!;
    private readonly List<ShaderMaterial> exterior=new();
    private float outdoorAmount=-1;
    private void OutdoorLight(float amount)
    {
        if(Mathf.Abs(amount-outdoorAmount)<.001f)return;
        foreach(var material in exterior)material.SetShaderParameter("lightness",amount);
        outdoorAmount=amount;
    }
    private ShaderMaterial WindowTint(string rgb,bool foliage)
    {
        var m=new ShaderMaterial{Shader=pane};
        m.SetShaderParameter("pigment",new Color(rgb));
        m.SetShaderParameter("foliage",foliage);
        exterior.Add(m);
        return m;
    }
    private Material linen=null!,birch=null!,walnut=null!,ivory=null!,clay=null!;
    private void RoomView(V camera,V root,bool wide)
    {
        west.Visible=camera.X>-11.92f;
        east.Visible=camera.X<33.96f;
        south.Visible=camera.Z<27.92f;
        north.Visible=camera.Z>-7.88f;
        float range=wide?(Layout==4?152:75):42;
        if(sun.DirectionalShadowMaxDistance!=range)sun.DirectionalShadowMaxDistance=range;
        var ray=camera-root;
        foreach(var (node,center,radius) in obstructions)
        {
            float t=(center-root).Dot(ray)/Math.Max(.001f,ray.LengthSquared());
            node.Visible=wide||t<=0||t>=1||(root+ray*t-center).Length()>radius;
        }
        if(lastClimate==null)OutdoorLight(1-dusk);
    }
    private void Interior(Node3D scene)
    {
        linen=Paint("eee5d3",.83f);birch=Wood("d6b185",false);walnut=Wood("925e3c",false);
        ivory=Paint("f2ecdc");clay=Paint("bd6847",.47f);
        sun.LookAt(new V(-.68f,-1,.54f),V.Up);
        sun.DirectionalShadowMaxDistance=76;
        edge.LookAt(new V(.48f,-.54f,-1),V.Up);
        var baseWall=Paint("d8d2bd",.82f);
        var greenWall=Paint("9aaf9e",.91f);
        west=Group(scene,V.Zero);east=Group(scene,V.Zero);
        north=Group(scene,V.Zero);south=Group(scene,V.Zero);
        // Remove the two walls closest to an orbiting camera and leave their skirting in view.
        Box(west,new V(-12.13f,7,10),new V(.26f,28,36.5f),greenWall,0,false);
        Box(east,new V(34.13f,7,10),new V(.26f,28,36.5f),baseWall,0,false);
        Box(south,new V(11,7,28.13f),new V(46,28,.26f),baseWall,0,false);
        Box(north,new V(-1.15f,7,-8.13f),new V(21.7f,28,.26f),baseWall,0,false);
        Box(north,new V(32.85f,7,-8.13f),new V(2.3f,28,.26f),baseWall,0,false);
        Box(north,new V(20.7f,-1.93f,-8.13f),new V(22,10.14f,.26f),baseWall,0,false);
        Box(north,new V(20.7f,19.45f,-8.13f),new V(22,3.1f,.26f),baseWall,0,false);
        foreach(var side in new[]{-1,1})
        {
            Box(scene,new V(11,-6.56f,10+17.94f*side),new V(46,.88f,.13f),ivory,.037f);
            Box(scene,new V(11+22.94f*side,-6.56f,10),new V(.13f,.88f,36),ivory,.037f);
            Box(scene,new V(11,-6.064f,10+17.94f*side),new V(46,.11f,.16f),birch,.03f);
            Box(scene,new V(11+22.94f*side,-6.064f,10),new V(.16f,.11f,36),birch,.03f);
        }
        Box(scene,new V(11,-7.44f,10),new V(46.3f,.76f,36.28f),walnut,.094f);
        var boards=new[]{Wood("cd9f72",false),Wood("d1aa7f",false),Wood("d7b287",false),Wood("cfa278",false)};
        for(int i=0;i<28;i++)
        {
            float end=34;
            while(end> -11.999f)
            {
                float start=end>33?end-R(4,17):end-R(10,18);
                if(start< -10)start=-12;
                Box(scene,new V((start+end)*.5f,-7.049f,-8+(i+.5f)*36/28),new V(end-start-.013f,.098f,36/28f-.014f),boards[rng.Next(4)],0,false);
                end=start;
            }
        }
        Window(north);
        Living(scene);
        Study(scene);
        Playground(scene);
        Art(west,north,east);
        Appliances(scene);
        Grounding(scene);
        Foliage(scene);
    }
    private void Window(Node3D wall)
    {
        // Tall glazed wall with a sheltered ledge, folding curtains and trees beyond.
        daylight=WindowTint("eaf5ff",false);daylight.SetShaderParameter("sky",true);
        Box(wall,new V(19,9,-31),new V(108,80,.4f),daylight,0,false);
        var border=Paint("e5dcc6");
        foreach(float x in new[]{9.78f,15.24f,26.16f,31.62f})
        {
            Box(wall,new V(x,10.48f,-8),new V(.32f,15.02f,.62f),ivory,.046f);
            Box(wall,new V(x,10.48f,-7.66f),new V(.122f,14.95f,.082f),border,.028f);
        }
        foreach(float y in new[]{3.21f,13.8f,17.86f})
            Box(wall,new V(20.7f,y,-8),new V(22.32f,.31f,.67f),ivory,.036f);
        Box(wall,new V(20.7f,15.83f,-8),new V(.32f,4.06f,.62f),ivory,.046f);
        Opening(wall);
        var sill=Group(greenery!,V.Zero);
        Box(sill,new V(20.7f,3.28f,-5.84f),new V(22.6f,.36f,4.32f),birch,.072f);
        Box(sill,new V(20.7f,3.06f,-7.77f),new V(22.5f,.35f,.54f),walnut,.045f);
        Box(sill,new V(20.7f,-6.51f,-5.94f),new V(21.56f,.98f,3.68f),walnut,.062f);
        Box(sill,new V(20.7f,-1.42f,-5.94f),new V(22.02f,9.16f,3.93f),birch,.043f);
        for(int i=0;i<6;i++)
        {
            V pos=new V(11.59f+3.644f*i,-1.44f,-3.91f);
            Box(sill,pos,new V(3.59f,8.98f,.165f),i is 2 or 3?ash:Paint("bdd0c2"),.064f);
            var grip=pos+new V(i%2==0?1.32f:-1.32f,2.83f,.17f);
            Beam(sill,grip-V.Up*.411f,grip+V.Up*.411f,.065f,brass);
        }
        Beam(wall,new V(8.85f,18.65f,-6.94f),new V(32.56f,18.65f,-6.94f),.092f,brass);
        foreach(var side in new[]{1,-1})
        {
            float x=20.7f+side*11.5f;
            Oval(wall,new V(x,18.65f,-6.94f),V.One*.196f,brass);
            Drape(wall,side);
        }
        // Diffuse canopy below the horizon. Smaller leaves and fine branch tips break up the silhouette.
        var wood=WindowTint("786849",false);
        var low=WindowTint("759879",true);
        var high=WindowTint("a2b699",true);
        for(int lay=0;lay<2;lay++)
        for(int i=0;i<58;i++)
        {
            float x=R(-16,57);
            var t=new V(x,R(-4,4)+2.2f*MathF.Cos(x*.26f),-24-lay*3);
            var blob=Oval(wall,t,new V(R(2.8f,6.1f),R(5.3f,10.4f),R(2,4)),
                lay==0?low:high);
            blob.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        }
        for(int i=0;i<13;i++)
        {
            var stem=new V(R(-3,47),-6,-R(14,23));
            var crown=stem+new V(R(-3,3),R(12,21),R(-1,1));
            Beam(wall,stem,crown,.41f,wood,.125f,12);
            for(int j=0;j<8;j++)
            {
                var from=stem.Lerp(crown,R(.33f,.9f));
                var to=from+new V(R(-7,7),R(2,8),R(-2,3));
                Beam(wall,from,to,.166f,wood,.055f,9);
                for(int k=0;k<118;k++)
                {
                    var leaf=to+new V(R(-3.2f,3.2f),R(-1.9f,2.1f),R(-2,2));
                    Leaf(leaf,new V(R(.27f,.7f),R(.15f,.38f),R(.31f,.72f)),new V(R(-.2f,.3f),R(0,6),R(-.4f,.4f)),
                        new[]{"7d9c5a","52845a","436b4b","b0c677","7d9d65","9fb261"}[rng.Next(6)]);
                }
            }
        }
        var rest=roots[(int)Site.Sill];
        TPerch(rest,1.94f,3.31f);
        Foliage(wall,true);leaves.Clear();
        var book=Group(sill,new V(14.95f,3.46f,-5.64f));
        Books(book,6);
        Pot(sill,new V(28.21f,3.46f,-5.69f),jade,(0,0),(.6f,0),(.88f,.86f),(.71f,1.32f),(.37f,1.58f),(.34f,2),(.27f,2),(.26f,1.74f));
        Bush(new V(11.28f,-7,-1.89f),7.65f,clay);
        Bush(new V(30.7f,-7,-3.15f),8.71f,ivory);
    }
    private void TPerch(Node3D p,float height,float half)
    {
        var mid=V.Down*.12f;
        Beam(p,mid-V.Right*half,mid+V.Right*half,.12f,bark,.12f,48);
        foreach(int i in new[]{-1,1})
        {
            var baseAt=new V(i*half*.68f,-height,0);
            Box(p,baseAt+V.Up*.092f,new V(.77f,.184f,1.58f),birch,.073f);
            Beam(p,baseAt+V.Up*.122f,mid+V.Right*baseAt.X,.115f,walnut);
            Beam(p,mid+V.Right*(baseAt.X-.152f),mid+V.Right*(baseAt.X+.152f),.165f,brass);
            Beam(p,mid+V.Right*(i*half),mid+V.Right*(i*half+.01f*i),.11f,ash);
        }
    }
    private void Books(Node3D p,int number)
    {
        float x=0;
        var palette=new[]{clay,verdigris,Paint("c19c50"),linen,Paint("758f91")};
        for(int i=0;i<number;i++)
        {
            float w=R(.2f,.48f),h=R(1.55f,2.55f);
            var at=new V(x+w*.5f,h/2,0);
            Box(p,at,new V(w,h,1.51f),palette[(i+1)%5],.04f);
            Box(p,at+V.Up*h*.496f,new V(w*.78f,.026f,1.37f),ivory,.008f);
            Box(p,at+V.Back*.762f+V.Up*(h*.338f),new V(w*.85f,.041f,.021f),brass);
            x+=w+.014f;
        }
    }
    private void Living(Node3D g)
    {
        var carpet=Paint("b8b799",.95f);var piping=Paint("718176",.96f);
        var rug=Group(g,new V(14.48f,-6.96f,15.6f));
        Box(rug,V.Zero,new V(19.1f,.08f,16.82f),carpet,.037f);
        for(int j=0;j<3;j++)foreach(int d in new[]{-1,1})
        {
            float margin=.32f+j*.154f;
            Box(rug,new V(0,.044f,d*(8.41f-margin)),new V(19.1f-2*margin,.012f,.073f),j==1?linen:piping);
            Box(rug,new V(d*(9.55f-margin),.044f,0),new V(.073f,.012f,16.82f-2*margin),j==1?linen:piping);
        }
        for(int row=-2;row<=2;row++)for(int col=-3;col<=3;col++)
        {
            var x=new V(2.39f*col,.047f,2.9f*row);
            for(int i=0;i<4;i++)
            {
                var v=V.Right.Rotated(V.Up,i*1.5708f+.7854f);
                Box(rug,x+v*.52f,new V(.061f,.015f,1.09f),Paint("d1caac",.95f)).RotateY(i*1.5708f+.7854f);
            }
        }
        var sofa=Group(g,new V(29.06f,-7,12.49f));
        Material couch=Paint("b39368",.96f),weave=Paint("ddc3a0",.96f);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
            Beam(sofa,new V(3.39f*j,0,8.62f*i),new V(3.2f*j,1.5f,8.49f*i),.17f,walnut,.26f);
        Box(sofa,new V(0,1.46f,0),new V(8.49f,.45f,18.9f),walnut,.17f);
        Box(sofa,new V(0,2.24f,0),new V(8.57f,1.28f,19.03f),couch,.39f);
        Box(sofa,new V(3.53f,4.43f,0),new V(1.45f,5.41f,18.98f),couch,.5f);
        for(int i=-1;i<=1;i++)
        {
            Box(sofa,new V(-.73f,3.51f,i*5.19f),new V(7.09f,1.69f,5.18f),weave,.55f);
            Box(sofa,new V(1.87f,5.91f,i*5.19f),new V(1.89f,4.24f,5.22f),weave,.73f).Rotation=V.Back*-.18f;
            Box(sofa,new V(-4.26f,3.38f,i*5.19f),new V(.058f,.066f,4.39f),couch,.027f);
        }
        foreach(int i in new[]{-1,1})
        {
            Box(sofa,new V(-.28f,4.16f,i*8.63f),new V(7.99f,3.45f,1.77f),weave,.57f);
            var cushion=Group(sofa,new V(-.42f,5.83f,i*6.03f));
            cushion.Rotation=new V(.18f*i,.42f*i,-.33f);
            Box(cushion,V.Zero,new V(1.49f,3.7f,3.89f),i==1?Paint("789982"):clay,.711f);
            Oval(cushion,new V(-.762f,0,0),new V(.05f,.134f,.134f),weave);
        }
        var table=Group(g,new V(10.11f,-6.91f,16.74f));
        for(int i=0;i<3;i++)
        {
            var d=V.Back.Rotated(V.Up,i*2.094f);
            Beam(table,d*2.69f,d*1.97f+V.Up*3.91f,.142f,walnut,.21f);
        }
        Pot(table,V.Up*3.85f,walnut,(0,0),(3.18f,0),(3.34f,.16f),(3.34f,.34f),(3.22f,.41f),(0,.41f));
        Pot(table,V.Up*4.26f,birch,(0,0),(3.28f,0),(3.19f,.06f),(0,.06f));
        Box(table,new V(-.71f,4.43f,.5f),new V(2.3f,.22f,2.94f),verdigris,.044f).RotateY(.26f);
        Box(table,new V(-.82f,4.65f,.51f),new V(2.14f,.23f,2.76f),linen,.031f).RotateY(.13f);
        Pot(table,new V(1.21f,4.32f,-.66f),clay,(0,0),(.56f,0),(1.14f,.42f),(1.1f,.52f),(.93f,.44f),(.48f,.09f),(0,.09f));
        for(int i=0;i<4;i++)
            Oval(table,new V(1.21f,4.73f,-.66f)+V.Back.Rotated(V.Up,1.57f*i)*.48f,V.One*.316f,i%2==0?Paint("dda441"):Paint("c34935"));
    }
    private void Study(Node3D g)
    {
        var desk=Group(g,new V(-3.6f,-7,17.3f));
        foreach(float x in new[]{-5.93f,5.93f})
        foreach(float z in new[]{-3.2f,3.2f})
            Beam(desk,new V(x,0,z),new V(.96f*x,7.19f,.95f*z),.21f,walnut,.32f);
        Box(desk,new V(0,7.22f,0),new V(13.65f,.46f,7.8f),birch,.13f);
        Box(desk,new V(0,6.47f,-.46f),new V(11.03f,1.14f,5.7f),walnut,.083f);
        for(int i=0;i<2;i++)
        {
            var pt=new V((2*i-1)*2.73f,6.45f,2.48f);
            Box(desk,pt,new V(5.41f,.91f,.21f),oak,.058f);
            Box(desk,pt+V.Back*.13f,new V(1.24f,.16f,.153f),brass,.062f);
        }
        TPerch(roots[(int)Site.Desk],1.9f,2.61f);
        var lamp=Group(desk,new V(-5.13f,7.45f,-1.72f));
        obstructions.Add((lamp,new V(-7.7f,2.96f,15.58f),1.86f));
        Pot(lamp,V.Zero,verdigris,(0,0),(.89f,0),(.83f,.19f),(.56f,.27f),(0,.27f));
        Beam(lamp,V.Up*.23f,new V(.03f,3.66f,-.2f),.076f,brass);
        Beam(lamp,new V(.03f,3.66f,-.2f),new V(1.36f,4.76f,-.14f),.084f,brass);
        Oval(lamp,new V(.03f,3.66f,-.2f),V.One*.14f,verdigris);
        Pot(lamp,new V(1.44f,3.46f,-.14f),verdigris,(1.16f,0),(1.14f,.15f),(.73f,.92f),(.4f,1.24f),(0,1.32f)).RotateZ(-.19f);
        Lamp(lamp);
        var pages=Group(desk,new V(3.66f,7.45f,1.68f));pages.RotateY(-.27f);
        Box(pages,V.Up*.076f,new V(3.26f,.134f,2.35f),jade,.059f);
        foreach(int i in new[]{-1,1})
        {
            Box(pages,new V(i*.773f,.173f,0),new V(1.51f,.11f,2.11f),ivory,.053f);
            for(int j=-3;j<=3;j++)Box(pages,new V(i*.773f,.231f,j*.22f),new V(1.14f,.009f,.014f),Paint("99adac"));
        }
        Beam(pages,new V(.48f,.284f,-.78f),new V(.85f,.284f,.96f),.047f,brass);
        Books(Group(desk,new V(3.87f,7.45f,-2.39f)),7);
        var chair=Group(g,new V(-3.67f,-7,24.06f));chair.RotateY(-.21f);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
            Beam(chair,new V(i*2.13f,0,j*2),new V(i*1.78f,4.38f,j*1.76f),.157f,oak,.188f);
        Box(chair,new V(0,4.34f,0),new V(4.6f,.76f,4.59f),Paint("618576",.96f),.37f);
        foreach(int i in new[]{-1,1})Beam(chair,new V(i*1.9f,4,1.8f),new V(i*1.9f,8.21f,2.3f),.151f,oak);
        Box(chair,new V(0,7.56f,2.24f),new V(4.6f,1.84f,.38f),oak,.18f).RotateX(.149f);
    }
    private void Playground(Node3D scene)
    {
        var landing=roots[(int)Site.Tree];
        var tray=Group(scene,new V(19.8f,-6.92f,13.8f));
        Box(tray,V.Up*.17f,new V(6.62f,.34f,6.38f),walnut,.15f);
        Box(tray,V.Up*.327f,new V(6.34f,.045f,6.18f),linen,.02f);
        foreach(int i in new[]{-1,1})
        {
            Box(tray,new V(i*3.22f,.47f,0),new V(.12f,.38f,6.34f),oak,.052f);
            Box(tray,new V(0,.47f,i*3.12f),new V(6.54f,.38f,.12f),oak,.052f);
        }
        V[] trunk={new(0,-14.79f,.7f),new(-.76f,-11.89f,.19f),new(-.06f,-8.97f,.53f),
            new(-.27f,-6.59f,.18f),new(-1.11f,-4.16f,.36f),new(-1.51f,-2.66f,.07f),new(-1.33f,-.12f,0)};
        for(int i=1;i<trunk.Length;i++)
        {
            float rr=.354f-i*.032f;
            Beam(landing,trunk[i-1],trunk[i],rr+.032f,bark,rr);
            Oval(landing,trunk[i],V.One*rr,bark);
        }
        void Fork(int i,V joint,V tip,float r)
        {
            Beam(landing,trunk[i],joint,r,bark,r*.74f);
            Beam(landing,joint,tip,r*.74f,bark,r*.51f);
            Oval(landing,joint,V.One*(r*.744f),bark);
            Beam(landing,tip,tip+(tip-joint).Normalized()*.012f,r*.49f,ash);
        }
        Fork(1,new V(1.84f,-10.78f,-.63f),new V(3.39f,-9.67f,-1.34f),.224f);
        Fork(2,new V(-1.69f,-7.3f,1.33f),new V(-3.49f,-6.83f,1.62f),.206f);
        Fork(3,new V(2.04f,-4.96f,.08f),new V(3.94f,-4.73f,.74f),.212f);
        Fork(4,new V(-2.42f,-2.95f,-1.38f),new V(-3.53f,-2.67f,-1.82f),.146f);
        var bar=V.Down*.12f;
        Beam(landing,bar-V.Right*3.38f,bar+V.Right*3.29f,.12f,bark,.12f,56);
        Beam(landing,bar-V.Right*3.38f,bar-V.Right*4.38f+new V(0,.14f,.23f),.126f,bark,.082f);
        Beam(landing,bar+V.Right*3.29f,bar+V.Right*4.19f+new V(0,-.26f,.28f),.12f,bark,.073f);
        for(int k=0;k<11;k++)
        {
            var v=trunk[6]-V.Up*(.184f+k*.051f);
            Beam(landing,v,v+V.Down*.049f,.202f,Paint("dfc39d"));
        }
        Hanging(landing,bar+V.Right*2.97f,0);
        for(int i=0;i<7;i++)
        {
            var d=new V(1.55f,-10.96f,-.52f).Lerp(new V(2.02f,-4.9f,.08f),i/6f);
            Beam(landing,d-V.Right*.76f,d+V.Right*.76f,.066f,ash);
        }
        foreach(int j in new[]{-1,1})
            Beam(landing,new V(1.55f+j*.72f,-10.96f,-.52f),new V(2.02f+j*.72f,-4.9f,.08f),.067f,oak);
    }
    private void Print(Node3D wall,V position,float w,float h,float angle,int theme)
    {
        var art=Group(wall,position);art.RotateY(angle);
        Box(art,V.Zero,new V(w,h,.23f),walnut,.04f);
        Box(art,V.Back*.121f,new V(w-.35f,h-.35f,.03f),ivory);
        var sheet=Group(art,V.Back*.146f);
        Material bg=theme==0?Paint("e5c196"):Paint("adbfac");
        Box(sheet,V.Zero,new V(.77f*w,.79f*h,.03f),bg);
        Oval(sheet,new V((theme==0?.143f:-.104f)*w,.17f*h,.024f),
            new V(w*.125f,w*.125f,.023f),theme==0?clay:Paint("f3e7b3"));
        for(int i=0;i<3;i++)
        {
            V center=new V(w*(i%2==0?-.104f:.104f),h*(-.074f-.108f*i),.039f+i*.032f);
            Oval(sheet,center,new V(w*.26f,h*.094f,.021f),i==0?Paint("969e7b"):i==1?Paint("628a7c"):verdigris).RotateZ(i==1?-.19f:.17f);
        }
        Box(sheet,V.Down*h*.329f+V.Back*.137f,new V(.77f*w,.13f*h,.027f),verdigris);
    }
    private void Art(Node3D left,Node3D behind,Node3D right)
    {
        Print(left,new V(-11.81f,8.93f,6.3f),6.39f,8.41f,1.57f,0);
        Print(left,new V(-11.81f,7.11f,13.76f),5.43f,6.94f,1.57f,1);
        Print(right,new V(33.84f,8.15f,13.64f),8.5f,10.19f,-1.57f,1);
        var clock=Group(behind,new V(-2.3f,14.38f,-7.78f));
        Beam(clock,V.Zero,V.Back*.25f,2.14f,oak,-1,64);
        Beam(clock,V.Back*.23f,V.Back*.266f,1.98f,ivory,-1,64);
        for(int i=0;i<12;i++)
        {
            var d=V.Up.Rotated(V.Back,i*.523599f);
            Beam(clock,d*1.64f+V.Back*.28f,d*1.82f+V.Back*.28f,.031f,steel);
        }
        hourHand=Group(clock,V.Back*.31f);minuteHand=Group(clock,V.Back*.33f);
        Beam(hourHand,V.Down*.13f,V.Up*1.08f,.057f,steel);
        Beam(minuteHand,V.Down*.25f,V.Up*1.52f,.038f,steel);
        Oval(clock,V.Back*.36f,V.One*.096f,brass);
        for(int i=0;i<2;i++)
        {
            var shelf=Group(left,new V(-10.96f,3.42f+i*4.13f,21.56f));shelf.RotateY(1.57f);
            Box(shelf,V.Down*.118f,new V(9.15f,.236f,2.07f),birch,.061f);
            Books(Group(shelf,V.Right*(i==0?-4.13f:-2.83f)),i==0?12:8);
            Pot(shelf,new V(i==0?2.97f:1.71f,0,0),i==0?ivory:clay,(0,0),(.52f,0),(.74f,1.03f),(.39f,1.54f),(.25f,2.21f),(.2f,2.21f),(.21f,2));
        }
    }
    private Node3D hourHand=null!,minuteHand=null!;
}
