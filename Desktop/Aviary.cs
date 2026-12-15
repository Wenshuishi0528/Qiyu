using Godot;
using System;
using System.Collections.Generic;
using Qiyu.Core;
using Env=Godot.Environment;
using V=Godot.Vector3;

namespace Qiyu;

// One world unit is 10 cm. Site coordinates are the reference point between the two feet.
public partial class Aviary : Node3D
{
    private readonly Random rng = new(3981);
    private Node3D[] roots = new Node3D[Space.Count];
    private Node3D doubleBase=null!,slideA=null!,slideB=null!,hatch=null!,smallPrize=null!,singleBase=null!;
    private Node3D gateBolt=null!,door=null!,lid=null!, food=null!, prize=null!;
    private Material oak=null!, ash=null!, bark=null!, brass=null!, jade=null!, china=null!, dark=null!;
    private DirectionalLight3D sun=null!, edge=null!;
    private Env env=null!;
    private readonly Dictionary<string,StandardMaterial3D> paints=new();
    private readonly Dictionary<string,List<Transform3D>> leaves=new();
    private Node3D[] caps=new Node3D[4],fitted=new Node3D[4];
    private Node3D? greenery,ladder,sideLeft,sideRight,back;
    private Node3D twig=null!;
    private bool compact,clearLow,upperBusy;
    private readonly List<Node3D> doorFrame=new();
    private readonly SphereMesh globe=new(){Radius=1, Height=2, RadialSegments=20,Rings=10};
    private readonly V[] sites=new V[Space.Count];
    private Node3D bridges=null!;
    private float dusk;
    private readonly List<MeshInstance3D> front=new();
    private float R(float a,float b)=>(float)(a+(b-a)*rng.NextDouble());
    public V At(Site p)=>roots[(int)p].Position;
    public static bool Branch(Site p)=>p==Site.PerchA||p==Site.PerchB||p>=Site.Outside;
    public bool Peach{get;private set;}
    public int Layout{get;private set;}
    public float Axis(Site p)=>Peach&&p is Site.PerchA or Site.PerchB?Qiyu.Core.Space.Turn:0;
    public V Knob=>Peach?new V(0,.17f,.58f):new V(0,.26f,.84f);
    public float Radius(Site p)=>!Branch(p)?0:Peach&&p==Site.PerchA?.085f:.12f;
    public V Contact(State s)=>At(s.Place)+(s.Action==Act.Push||s.Action==Act.Inspect?
        new V((float)(s.BillX+s.KnobX),Peach?.17f:.26f,Peach?.58f:.84f):new V(s.Action==Act.Peck?(float)s.ForageX:0,Peach?.10f:.13f,(Peach?.55f:.8f)+(s.Action==Act.Peck?(float)s.ForageZ:0)));

    private StandardMaterial3D Paint(string hex,float rough=.64f,float metal=0)
    {
        if(paints.TryGetValue(hex,out var m)) return m;
        m=new StandardMaterial3D{AlbedoColor=new Color(hex),Roughness=rough,Metallic=metal};
        paints.Add(hex,m);
        return m;
    }
    private Material Wood(string hex,bool natural)
    {
        var m=new ShaderMaterial{Shader=GD.Load<Shader>("res://Assets/Timber.gdshader")};
        m.SetShaderParameter("tone",new Color(hex));
        m.SetShaderParameter("branch",natural);
        return m;
    }
    private static Node3D Group(Node3D p,V at)
    {
        var n=new Node3D{Position=at};p.AddChild(n);return n;
    }
    private static MeshInstance3D Add(Node3D p,Mesh mesh,Material m,V pos,bool shadow=true)
    {
        var n=new MeshInstance3D{Mesh=mesh,MaterialOverride=m,Position=pos,
            CastShadow=shadow?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off};
        p.AddChild(n);
        return n;
    }
    private MeshInstance3D Oval(Node3D p,V pos,V scale,Material mat)
    {
        var o=Add(p,globe,mat,pos);
        o.Scale=scale;return o;
    }
    private static MeshInstance3D Beam(Node3D p,V a,V b,float r,Material m,float end=-1,int seg=28)
    {
        var v=b-a;
        var cyl=new CylinderMesh{TopRadius=end<0?r:end,BottomRadius=r,Height=v.Length(),RadialSegments=seg,Rings=1};
        var n=Add(p,cyl,m,(a+b)*.5f);
        n.Quaternion=new Quaternion(V.Up,v.Normalized());
        return n;
    }
    private static MeshInstance3D Box(Node3D p,V pos,V size,Material m,float bevel=0,bool shadow=true)
    {
        if(bevel==0) return Add(p,new BoxMesh{Size=size},m,pos,shadow);
        // Rounded edges use actual tangent normals, including on the thin slide and tray rims.
        var surf=new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);
        V h=size*.5f;
        float d=Mathf.Min(bevel,Mathf.Min(h.X,Mathf.Min(h.Y,h.Z))*.98f);
        V core=h-V.One*d;
        for(int axis=0;axis<3;axis++)foreach(int side in new[]{-1,1})
        {
            int u=(axis+1)%3,v=(axis+2)%3;
            void Vertex(int i,int j)
            {
                static float T(int k,float a,float r)=>k switch{0=>-a,1=>-a+.5f*r,2=>-a+r,3=>a-r,4=>a-.5f*r,_=>a};
                V at=new();
                at[axis]=h[axis]*side;
                at[u]=T(i,h[u],d);
                at[v]=side*T(j,h[v],d);
                V closest=at.Clamp(-core,core);
                V normal=(at-closest).Normalized();
                surf.SetNormal(normal);surf.SetUV(new Vector2(at[u],at[v]));
                surf.AddVertex(closest+normal*d);
            }
            for(int x=0;x<5;x++)for(int y=0;y<5;y++)
            {
                Vertex(x,y);Vertex(x,y+1);Vertex(x+1,y);
                Vertex(x+1,y);Vertex(x,y+1);Vertex(x+1,y+1);
            }
        }
        surf.Index();return Add(p,surf.Commit(),m,pos,shadow);
    }
    private static MeshInstance3D Pot(Node3D p,V pos,Material m,params (float radius,float y)[] rings)
    {
        var st=new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int count=64;
        void Vertex(int i,int j)
        {
            var (ra,ya)=rings[Math.Max(0,j-1)];var (rb,yb)=rings[Math.Min(j+1,rings.Length-1)];
            float a=i*Mathf.Tau/count;
            var rad=new V(Mathf.Cos(a),0,Mathf.Sin(a));
            st.SetNormal((rad*(yb-ya)+V.Up*(ra-rb)).Normalized());
            st.SetUV(new Vector2(i/(float)count,j/(float)(rings.Length-1)));
            st.AddVertex(rad*rings[j].radius+V.Up*rings[j].y);
        }
        for(int i=0;i<count;i++)for(int j=0;j<rings.Length-1;j++)
        {
            Vertex(i,j);Vertex(i+1,j);Vertex(i,j+1);
            Vertex(i+1,j);Vertex(i+1,j+1);Vertex(i,j+1);
        }
        st.Index();return Add(p,st.Commit(),m,pos);
    }
    public void Build(bool peach=false,int layout=0)
    {
        Peach=peach;Layout=layout;
        var space=new Qiyu.Core.Space(layout,peach?Species.PeachFaced:Species.Cockatiel,false);
        for(int i=0;i<sites.Length;i++){var pt=space.At((Site)i);sites[i]=new V(pt.X,pt.Y,pt.Z);}
        oak=Wood(layout==0?"bd895a":layout==1?"875440":"dbb384",false);ash=Wood(layout==0?"d9ad7b":layout==1?"c69466":"efdabb",false);bark=Wood(layout==0?"9b6641":layout==1?"734128":"b48553",true);
        brass=Paint("c39048",.29f,.59f); jade=Paint(layout==0?"467e72":layout==1?"537696":"a95639",.27f); china=Paint("ede3cd",.23f);
        dark=Paint("563e2a");
        env=new Env{ BackgroundMode=Env.BGMode.Color,BackgroundColor=new Color("d2eaff"),
            AmbientLightSource=Env.AmbientSource.Color, AmbientLightColor=new Color("e2f1ff"),AmbientLightEnergy=.65f,
            TonemapMode=Env.ToneMapper.Aces, TonemapExposure=.89f, TonemapWhite=5.2f,
            SsaoEnabled=true,SsaoRadius=.27f,SsaoIntensity=2.5f,SsaoPower=1.7f,SsaoLightAffect=.73f,SsaoDetail=.65f};
        AddChild(new WorldEnvironment{Environment=env});
        sun=new DirectionalLight3D{LightColor=new Color("ffe3bf"),LightEnergy=2.12f,
            ShadowEnabled=true,ShadowBias=.020f, ShadowNormalBias=.58f, LightAngularDistance=3.3f,
            DirectionalShadowMaxDistance=23,DirectionalShadowSplit1=.27f,DirectionalShadowSplit2=.5f,
            DirectionalShadowSplit3=.74f,DirectionalShadowBlendSplits=true};
        AddChild(sun); sun.LookAt(new V(.64f,-1,-.88f),V.Up);
        edge=new DirectionalLight3D{LightColor=new Color("ffefd4"),LightEnergy=1.1f,LightSpecular=.75f};
        AddChild(edge);edge.LookAt(new V(.34f,-.42f,1),V.Up);
        for(int i=0;i<roots.Length;i++)roots[i]=Group(this,sites[i]);
        if(layout>=3)
        {
            greenery=Group(this,V.Zero);
            oak=Wood("ba8153",false);ash=Wood("dbaf7b",false);bark=Wood("ab7145",true);
            jade=Paint("21685f",.38f,.06f);
            sun.DirectionalShadowMaxDistance=116;
            sun.DirectionalShadowSplit1=.12f;sun.DirectionalShadowSplit2=.34f;
            Cage(greenery);
            Interior(greenery);
        }
        else
        {
            LivingRoom();
            Perch(roots[0],-1);Perch(roots[1],1);
        }
        if(peach)
        {
            V center=(sites[0]+sites[1])*.5f;
            var rail=ladder=Group(this,center);
            float turn=Axis(Site.PerchA);
            for(int i=0;i<2;i++)
            {
                
                roots[i].Position=sites[i];roots[i].RotateY(turn);
            }
            rail.RotateY(turn);
            var bottom=new V(0,-.8f,-.7f);var rise=new V(0,.16f,.14f);
            for(int j=1;j<10;j++){
                var r=bottom+j*rise-V.Up*.06f;
                Beam(rail,r-V.Right*1.56f,r+V.Right*1.56f,.06f,bark);
                foreach(float k in new[]{-1.49f,1.49f})
                    Beam(rail,r+V.Right*(k-.04f),r+V.Right*(k+.04f),.069f,ash);
            }
            foreach(float k in new[]{-1.49f,1.49f})
                Beam(rail,bottom+V.Right*k-V.Up*.135f,-bottom+V.Right*k-V.Up*.135f,.052f,oak);
        }
        for(int i=2;i<(layout>=3?6:7);i++)Deck(roots[i]);
        bridges=Group(this,V.Zero);
        foreach(var (a,b) in new[]{(3,6),(4,5)})
        {
            if(layout>=3 && b==6)continue;
            var d=sites[b]-sites[a];
            for(int i=1;i<=10;i++)
            {
                var plank=Box(bridges,sites[a].Lerp(sites[b],i/11f)-V.Up*.059f,
                    new V(d.Length()/11f-.012f,.104f,.53f),i%2==1?ash:oak,.015f);
                plank.Rotation=new V(0,Mathf.Atan2(-d.Z,d.X),0);
            }
        }
        food=Group(this,sites[3]);
        Dish(food,true);Dish(roots[5],false);
        Puzzle(singleBase=Group(roots[2],V.Zero));
        DoublePuzzle(roots[2]);
        if(layout<3)
        {
            int previous=roots[6].GetChildCount();Gate(roots[6]);
            for(int i=previous+1;i<roots[6].GetChildCount();i++)doorFrame.Add(roots[6].GetChild<Node3D>(i));
            Perch(roots[7],-1);
        }
        else {gateBolt=Group(this,V.Zero);door=Group(this,V.Zero);}
        twig=Group(this,V.Zero);twig.Visible=false;
        Beam(twig,new V(-1.28f,-.12f,0),new V(1.19f,-.12f,0),.12f,bark,.12f,48);
        for(int i=0;i<7;i++)Beam(twig,new V(-1.13f+.028f*i,-.12f,0),new V(-1.105f+.028f*i,-.12f,0),.131f,ash);
    }
    public void UseCorner(bool small,State s,int seat)
    {
        UpdateFloor(s,small);
        if(Layout>=3)greenery!.Visible=!small;
        if(compact!=small)
        {
            compact=small;
            foreach(var piece in doorFrame)piece.Visible=!small;
            env.SsaoEnabled=!small;
        }
        var site=s.Action==Act.Fly&&s.Progress>.53?s.Destination:s.Place;
        bridges.Visible=s.Bridge&&(!small||s.GroundTravel);
        bool support=s.GroundTravel||s.Action!=Act.Fly||s.Progress<.11||s.Progress>.88||s.Climbing;
        for(int i=0;i<roots.Length;i++)
            roots[i].Visible=!small||(s.GroundTravel&&((int)s.Place==i||(int)s.Destination==i))||(!Branch(site)&&site==(Site)i&&support);
        food.Visible=!small||site==s.Food&&support;
        twig.Visible=small&&support&&Branch(site)&&!s.Climbing;
        if(ladder!=null)
        {
            ladder.Visible=s.Climbing||!small&&!clearLow;
            if(clearLow&&!upperBusy)roots[(int)Site.PerchA].Visible=false;
        }
        if(twig.Visible)
        {
            twig.Position=At(site)+V.Right.Rotated(V.Up,Axis(site))*(site>=Site.Outside||s.Meeting!=Encounter.None?0:.73f*seat);
            twig.Rotation=new V(0,Axis(site),0);
            twig.Scale=new V(s.Meeting!=Encounter.None?1.43f:Peach?.74f:1,Radius(site)/.12f,Radius(site)/.12f);
        }
    }
    private void Perch(Node3D p,int direction)
    {
        var end=new V(1.96f*direction,0,0);
        var other=new V(-1.53f*direction,0,0);
        float radius=Peach&&p==roots[0]?.085f:.12f;
        var c=new V(0,-radius,0);
        Beam(p,end+c,other+c,radius,bark,radius,56);
        Beam(p,other+c,other+c+new V(-.95f*direction,.13f,.18f),radius,bark,.077f);
        V twig=other+c+new V(-.22f*direction,.04f,.046f);
        Beam(p,twig,twig+new V(-.5f*direction,-.15f,.25f),.069f,bark,.041f);
        Oval(p,twig,new V(.113f,.119f,.109f),bark);
        var foot=end+c+V.Up*.015f;
        Beam(p,foot,foot+new V(.19f*direction,-p.Position.Y-.9f,-.12f),.135f,bark,.177f);
        Beam(p,foot+V.Down*.97f,foot+new V(-.91f*direction,-.021f,0),.096f,bark,.068f);
        var rope=Paint("eac38d",.9f);
        for(int i=0;i<10;i++)
        {
            var a=end+c+new V(-direction*(.09f+i*.029f),0,0);
            Beam(p,a,a+new V(-.026f*direction,0,0),radius+R(.009f,.016f),rope);
        }
        for(int i=0;i<12;i++)
        {
            var knot=end+c+V.Down*(.188f+i*.032f);
            Beam(p,knot,knot+V.Down*.027f,R(.153f,.166f),rope);
        }
    }
    private void Deck(Node3D g)
    {
        Box(g,new V(0,-.077f,.47f),new V(1.88f,.15f,1.57f),oak,.049f);
        Box(g,new V(0,-.18f,.47f),new V(1.76f,.095f,1.45f),ash,.035f);
        float depth=Layout>=3?g.Position.Y-.18f:.87f;
        Box(g,new V(0,-.18f-depth*.5f,.47f),new V(.28f,depth,.82f),oak,.044f);
        if(Layout>=3)Box(g,new V(0,-g.Position.Y+.056f,.47f),new V(.72f,.112f,1.12f),ash,.047f);
        for(int i=-1;i<=1;i+=2)
            Beam(g,new V(.77f*i,-.078f,1.246f),new V(.77f*i,-.078f,1.26f),.026f,brass);
    }
    private readonly List<(Node3D grain,int patch,double threshold)> grains=new();
    private Node3D Seed(Node3D parent,V at,float r)
    {
        var hue=R(0,1);
        var m=hue<.17f?Paint("995525"):hue<.53f?Paint("e2a844"):hue<.86f?Paint("f4d490"):Paint("fff0b4");
        var n=Oval(parent,at,new V(r*.70f,r*.6f,r*1.17f),m);
        n.Rotation=new V(R(-.36f,.36f), R(-3,3), R(-.21f,.21f));
        return n;
    }
    private void Dish(Node3D p,bool full)
    {
        if(Peach){p=Group(p,V.Zero);p.Scale=new V(.78f,.76f,.6875f);}
        var center=new V(0,0,.80f);
        Pot(p,center,full?jade:china,
           (0,0),(.23f,0),(.243f,.014f),(.29f,.025f),(.337f,.108f),(.35f,.166f),
           (.343f,.178f),(.313f,.178f),(.307f,.165f),(.274f,.08f),(.245f,.052f),(0,.047f));
        Pot(p,center,full?china:jade,(.347f,.135f),(.35f,.149f));
        Beam(p,center+V.Up*.127f,center+V.Up*.131f,.301f,full?Paint("ba7938"):Paint("81c6c9",.11f,.19f),.306f,64);
        if(full) for(int i=0;i<128;i++)
        {
            float theta=R(-Mathf.Pi,Mathf.Pi);
            var rad=.293f*Mathf.Sqrt(R(0,1));
            var grain=Seed(p,new V(rad*Mathf.Cos(theta),.132f+.021f*(.29f-rad),.8f+rad*Mathf.Sin(theta)),R(.022f,.034f));
            grains.Add((grain,(grain.Position.X>=0?1:0)+(grain.Position.Z>=.8?2:0),(i%16)/16d-.19));
        }
    }
    private void Puzzle(Node3D g)
    {
        var p=Group(g,new V(0,0,Peach?.552f:.8f));
        if(Peach)p.Scale=new V(1,.664f,.69f);
        Box(p,new V(0,.043f,0),new V(1.24f,.086f,.77f),jade,.042f);
        Box(p,new V(0,.09f,0),new V(1.21f,.051f,.72f),ash,.019f);
        Box(p,new V(0,.115f,0),new V(.218f,.012f,.33f),dark,.005f);
        prize=Group(p,V.Zero);
        for(int i=0;i<12;i++)Seed(prize,new V(R(-.075f,.075f),.136f,R(-.135f,.135f)),R(.021f,.029f));
        for(int j=-1;j<=1;j+=2)
        {
            Box(p,new V(0,.147f,.288f*j),new V(1.19f,.068f,.14f),oak,.025f);
            Box(p,new V(0,.154f,.205f*j),new V(1.135f,.047f,.025f),brass,.008f);
            Box(p,new V(.56f*j,.152f,0),new V(.061f,.083f,.45f),jade,.018f);
            Oval(p,new V(.56f*j,.194f,0),new V(.019f,.006f,.019f),brass);
        }
        lid=Group(p,V.Zero);
        Box(lid,new V(0,.179f,0),new V(.287f,.045f,.39f),jade,.022f);
        Box(lid,new V(0,.218f,.04f),new V(.132f,.07f,.18f),brass,.028f);
        for(int i=0;i<caps.Length;i++)caps[i]=Group(lid,new V(0,.249f,.04f));
        Box(caps[0],V.Zero,new V(.159f,.046f,.188f),Paint("f1be56",.33f),.022f);
        Box(caps[3],V.Zero,new V(.19f,.054f,.19f),dark,.026f);
        // A braided button with visible knots. The same slider may carry different grasping surfaces.
        for(int i=-2;i<=2;i++)
        {
            float z=i*.036f;
            Beam(caps[1],new V(-.10f,0,z),new V(.10f,0,z),.021f,i%2==0?bark:oak);
        }
        for(int i=-2;i<=2;i++)
            Beam(caps[1],new V(i*.041f,.009f,-.09f),new V(i*.041f,.009f,.09f),.014f,ash);
        for(int i=-1;i<=1;i++)
        {
            var mat=Paint(i==-1?"a54224":i==0?"399b8d":"ffcd72",.21f);
            Oval(caps[2],new V(i*.076f,-.011f,0),new V(.043f,.044f,.069f),mat);
        }
        foreach(int sign in new[]{-1,1})
        {
            Box(caps[1],new V(sign*.104f,-.028f,0),new V(.028f,.073f,.326f),dark,.011f);
            Box(caps[2],new V(sign*.115f,-.043f,0),new V(.029f,.051f,.327f),Paint("9b4738"),.011f);
        }
    }

    private void DoublePuzzle(Node3D parent)
    {
        var p=doubleBase=Group(parent,new V(0,0,Peach?.552f:.8f));
        if(Peach)p.Scale=new V(1,.664f,.69f);
        Box(p,new V(0,.047f,0),new V(1.42f,.094f,.78f),oak,.04f);
        Box(p,new V(0,.10f,0),new V(1.39f,.052f,.74f),jade,.021f);
        for(int j=-1;j<=1;j+=2)
        {
            Box(p,new V(.382f*j,.14f,.04f),new V(.544f,.028f,.215f),dark,.011f);
            Box(p,new V(.382f*j,.158f,.04f),new V(.515f,.022f,.044f),brass,.009f);
            Box(p,new V(0,.15f,.313f*j),new V(1.34f,.05f,.083f),ash,.022f);
            for(int k=-1;k<=1;k+=2)Oval(p,new V(k*.585f,.178f,.313f*j),new V(.018f,.007f,.018f),brass);
        }
        Box(p,new V(0,.131f,0),new V(.19f,.012f,.25f),dark,.005f);
        smallPrize=Group(p,V.Zero);
        for(int j=0;j<9;j++)Seed(smallPrize,new V(R(-.064f,.064f),.144f,R(-.087f,.087f)),.025f);
        hatch=Group(p,V.Zero);
        Box(hatch,new V(0,.174f,0),new V(.19f,.034f,.29f),ash,.016f);
        Box(hatch,new V(0,.198f,0),new V(.069f,.02f,.147f),brass,.008f);
        slideA=Group(p,V.Zero);slideB=Group(p,V.Zero);
        Box(slideA,new V(0,.202f,.04f),new V(.146f,.079f,.18f),brass,.022f);
        for(int i=0;i<4;i++)
        {
            fitted[i]=(Node3D)caps[i].Duplicate();
            slideA.AddChild(fitted[i]);fitted[i].Scale=new V(.8f,1,.89f);
        }
        Box(slideB,new V(0,.193f,.04f),new V(.157f,.048f,.195f),brass,.02f);
        Oval(slideB,new V(0,.237f,.04f),new V(.076f,.047f,.076f),jade);
    }
    private void Gate(Node3D g)
    {
        var p=Group(g,new V(0,0,Peach?.552f:.8f));
        if(Peach)p.Scale=new V(1,.664f,.69f);
        Box(p,new V(0,.068f,0),new V(1.21f,.136f,.52f),oak,.037f);
        Box(p,new V(0,.139f,0),new V(1.13f,.038f,.38f),jade,.016f);
        Box(p,new V(0,.161f,.04f),new V(.92f,.015f,.11f),dark,.007f);
        gateBolt=Group(p,V.Zero);
        Box(gateBolt,new V(0,.187f,.04f),new V(.32f,.057f,.23f),brass,.026f);
        Oval(gateBolt,new V(0,.229f,.04f),new V(.095f,.054f,.095f),jade);
        p=Group(g,new V(0,0,.80f));
        for(int i=-1;i<=1;i+=2)
        {
            front.Add(Box(p,new V(i*1.3f,1.21f,.48f),new V(.12f,4.66f,.145f),oak,.039f));
            for(int j=0;j<4;j++)
                front.Add(Beam(p,new V(i*1.3f,.31f+j*.048f,.48f),new V(i*1.3f,.35f+j*.048f,.48f),.11f,brass));
        }
        Box(p,new V(0,3.5f,.48f),new V(2.84f,.16f,.22f),oak,.057f);
        // A rising hatch keeps the path clear. The rails are outside the bird's feeding platform.
        door=Group(p,new V(0,0,.46f));
        for(int j=0;j<2;j++)Box(door,new V(0,.18f+j*2.95f,0),new V(2.49f,.112f,.114f),jade,.031f);
        for(int i=-6;i<=6;i++)
            Beam(door,new V(i*.19f,.18f,0),new V(i*.19f,3.13f,0),.014f,brass,-1,10);
        Box(door,new V(0,3.12f,.06f),new V(.54f,.195f,.07f),brass,.033f);
        foreach(Node c in door.GetChildren())if(c is MeshInstance3D m)shutter.Add(m);
    }
    public void Sightline(V camera,V root,bool wide,State s)
    {
        if(Layout>=3)DomesticView(camera,root,wide);
        if(back!=null){back.Visible=camera.Z> -4.65f;sideRight!.Visible=camera.X<5.33f;sideLeft!.Visible=camera.X> -5.33f;}
        V gate=At(Site.Gate);
        var ray=camera-root;
        var local=ray.Rotated(V.Up,-Axis(Site.PerchB)).Normalized();
        clearLow=Peach&&!wide&&!s.Climbing&&s.Place==Site.PerchB&&
            (s.Action!=Act.Fly||s.Progress<.32) && local.Z>.095f;
        float k=Mathf.Abs(ray.Z)<.0001f?-1:(gate.Z+1.27f-root.Z)/ray.Z;
        bool cut=!wide&&k>0&&k<1&&Mathf.Abs(root.X+k*ray.X-gate.X)<1.92f;
        foreach(var post in front) post.Transparency=cut?.89f:0;
        foreach(var part in shutter)part.Transparency=cut?.92f:0;
    }
    private readonly List<MeshInstance3D> shutter=new();
    private void LivingRoom()
    {
        greenery=Group(this,V.Zero);
        var plaster=Paint("e9dfc9",.86f);
        var frame=Paint("eee5d0",.53f);
        for(int j=-12;j<=12;j++)
            Box(greenery,new V(0,-1.01f,j*.905f),new V(28,.17f,.9f),j%3==0?ash:oak,.012f);
        // Bright paned corner windows, sills and foliage are all geometry.
        for(int wall=0;wall<4;wall++)
        {
            var g=Group(greenery,V.Zero);
            g.RotateY(wall*Mathf.Pi*.5f);
            float z=wall<2?-8.1f:-13.8f;
            Box(g,new V(0,-.43f,z),new V(29,1.2f,.22f),plaster,0,false);
            Box(g,new V(0,.22f,z+.11f),new V(29,.19f,.59f),ash,.034f,false);
            Box(g,new V(0,7.18f,z),new V(29,.18f,.24f),frame,0,false);
            for(int k=-4;k<=4;k++)
                Box(g,new V(k*3.45f+.39f,4.48f,z),new V(.125f,10,.22f),frame,.019f,false);
            if(wall<2)
            {
                for(int k=0;k<1480;k++)
                {
                    float x=R(-13,13),y=R(-2,7.8f)+1.95f*Mathf.Sin(.72f*x);
                    var spot=g.ToGlobal(new V(x,y,z-R(1,6)));
                    float u=R(.26f,1.26f);
                    Leaf(spot,new V(u,u*.3f,u*1.4f),new V(R(-2,2),R(-3,3),R(-1,1)),
                        new []{"78974f","c0c886","496946","8aa969","efdd96","3d654f"}[rng.Next(6)]);
                }
            }
        }
        Bush(new V(-5.88f,-.90f,-2.28f),4.32f,china);
        Bush(new V(-2.8f,-.90f,-5.4f),4.9f,jade);
        Bush(new V(4.5f,-.90f,-4.36f),3.42f,china);
        Bush(new V(-7.02f,-.90f,4.19f),2.5f,jade);
        Enclosure(greenery);
        Foliage(greenery);
    }
    private void Foliage(Node3D greenery,bool outside=false)
    {
        var foliage=LeafMesh();
        foreach(var (tint,ts) in leaves)
        {
            var batch=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
                Mesh=ts.Count>250?new SphereMesh{Radius=1,Height=2,RadialSegments=outside?7:10,Rings=outside?3:5}:foliage,InstanceCount=ts.Count};
            for(int i=0;i<ts.Count;i++) batch.SetInstanceTransform(i,ts[i]);
            paints.TryGetValue(tint,out var coat);coat??=Paint(tint,.69f);
            coat.CullMode=BaseMaterial3D.CullModeEnum.Disabled;
            greenery.AddChild(new MultiMeshInstance3D{Multimesh=batch,MaterialOverride=outside?WindowTint(tint,true):coat,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        }
    }
    private void Enclosure(Node3D g)
    {
        if(Layout==0)return;
        // Two open-front indoor enclosures. Keep the path from the hatch to its outside perch open.
        sideLeft=Group(g,V.Zero);sideRight=Group(g,V.Zero);back=Group(g,V.Zero);
        var colour=Layout==1?Paint("42585e",.36f,.46f):Paint("815e40",.65f);
        for(int side=-1;side<=1;side+=2)
        {
            foreach(float z in new[]{-4.65f,2.96f})
            {
                var v=new V(5.33f*side,-.92f,z);
                Beam(g,v,v+V.Up*7.62f,.091f,oak);
                Beam(g,v+V.Up*6.75f,v+V.Up*7.1f,.119f,brass);
            }
            var edge=new V(5.33f*side,6.60f,-4.65f);
            Beam(g,edge,edge+V.Back*7.61f,.112f,oak);
        }
        for(int j=-20;j<=20;j++)
        {
            V basePoint=new V(j*.26f,-.88f,-4.65f);
            float top=7.57f+(Layout==2?1.36f*(1-MathF.Abs(j/20f)):0);
            Beam(back,basePoint,basePoint+V.Up*top,Layout==1?.014f:.027f,colour,-1,12);
        }
        foreach(float h in new[]{-.79f,-.2f,5.83f,6.57f})
            Box(back,new V(0,h,-4.65f),new V(10.75f,.127f,.12f),oak,.038f);
        for(int i=0;i<=12;i++)
        {
            float z=i*.635f-4.65f;
            if(Layout==2)
            {
                var high=new V(0,8.01f,z);
                for(int side=-1;side<=1;side+=2)
                    Beam(g,high,new V(5.36f*side,6.63f,z),.056f,ash);
            }
            else Beam(g,new V(-5.33f,6.6f,z),new V(5.33f,6.6f,z),.029f,colour);
        }
        for(int edge=-1;edge<=1;edge+=2)
        {
            float x=edge*5.33f;
            for(int i=0;i<26;i++)
            {
                V pt=new V(x,-.86f,-4.46f+i*.29f);
                Beam(edge==1?sideRight:sideLeft,pt,pt+V.Up*7.45f,.014f,colour,-1,10);
            }
        }
    }
    private static Mesh LeafMesh()
    {
        var st=new SurfaceTool();st.Begin(Mesh.PrimitiveType.Triangles);
        void Pt(int j,int side)
        {
            float t=j/12f,l=2*t-1,w=MathF.Pow(Mathf.Max(.0001f,MathF.Sin(MathF.PI*t)),.78f);
            st.SetNormal(new V(-side*.27f,1,.32f*l).Normalized());
            st.SetUV(new Vector2(side*.5f+.5f,t));
            st.AddVertex(new V(side*w,5*w-(1-l)*1.6f+1.5f*MathF.Abs(side)*w,l));
        }
        for(int i=0;i<12;i++)for(int k=-1;k<1;k++)
        {
            Pt(i,k);Pt(i,k+1);Pt(i+1,k);
            Pt(i,k+1);Pt(i+1,k+1);Pt(i+1,k);
        }
        st.Index();return st.Commit();
    }
    private void Leaf(V pos,V size,V rotation,string tint)
    {
        if(!leaves.TryGetValue(tint,out var list)) leaves[tint]=list=new();
        list.Add(new Transform3D(Basis.FromEuler(rotation)*Basis.FromScale(size),pos));
    }
    private void Bush(V origin,float height,Material pot)
    {
        Pot(greenery!,origin,pot,(0,0),(.51f,0),(.57f,.08f),(.75f,1.1f),(.76f,1.15f),(.68f,1.15f),(.66f,1f),(0,1f));
        var soil=origin+V.Up*1.04f;
        Beam(greenery!,soil,soil+V.Up*.01f,.68f,dark);
        for(int i=0;i<7;i++)
        {
            float phase=i*2.4f;
            var delta=V.Right.Rotated(V.Up,phase)*R(.52f,1.13f)+V.Up*R(height*.38f,height*.81f);
            Beam(greenery!,soil,soil+delta,.038f,Paint("57552e"),.009f,10);
            for(int j=0;j<9;j++)
            {
                var start=soil+delta*(.26f+j*.088f);
                float a=R(-1,1)+phase+j*Mathf.Pi,b=R(-.55f,.34f);
                float w=R(.46f,.79f);
                var turn=new V(b,a,R(-.48f,.49f));
                var dir=Basis.FromEuler(turn)*V.Back;
                Leaf(start+dir*w,new V(.41f*w,.046f*w,w),turn,
                    new[]{"365541","3e6742","709453","597942","749a58"}[rng.Next(5)]);
            }
        }
    }
    public void Update(State s,float dt,bool snap,State? other=null)
    {
        if(Layout>=3)
        {
            hourHand.Rotation=V.Back*(float)(-s.Hour*Math.PI/6);
            minuteHand.Rotation=V.Back*(float)(-s.Hour*Math.Tau);
            swivel=Mathf.MoveToward(swivel,Layout==4?-2.35f:0,3.3f*dt);
            hinge.Rotation=V.Up*swivel;
        }
        upperBusy=other!=null&&(other.Place==Site.PerchA||other.Destination==Site.PerchA);
        for(int i=0;i<caps.Length;i++)caps[i].Visible=fitted[i].Visible=i==(int)s.Cover;
        float swing=Mathf.Sin((float)s.Time*2.3f)*.005f;
        if(Branch(s.Place)&&s.Action!=Act.Fly)
            swing+=.027f*Mathf.Sin(17*(float)s.Elapsed)*Mathf.Exp(-4.1f*(float)s.Elapsed);
        for(int i=0;i<2;i++)roots[i].Position=sites[i]+V.Up*(!Peach&&i==(int)s.Place?swing:0);
        food.Position=At(s.Food);
        foreach(var g in grains)g.grain.Visible=s.GrainBed[g.patch]>=g.threshold;
        doubleBase.Visible=s.Puzzle;singleBase.Visible=!s.Puzzle;
        if(s.Puzzle)
        {
            var op=other?.Place==Site.Box?other:s;
            slideA.Position=V.Right*(-.34f+.176f*(float)op.Slider(0));
            slideB.Position=V.Right*( .34f+.176f*(float)op.Slider(1));
            float open=(float)Math.Abs(op.Lid);
            if(op.Action==Act.Push&&op.Displaced==3)open*=Mathf.SmoothStep(.70f,.95f,(float)op.Progress);
            hatch.Position=V.Forward*.305f*open;
            smallPrize.Visible=op.Action!=Act.Reward||op.Progress<.36;
        }
        lid.Position=V.Right*(float)(Habitat.Travel*(s.Lid!=0?s.Lid:other?.Lid??0));
        prize.Visible=(s.Action!=Act.Reward||s.Progress<.51)&&(other==null||other.Action!=Act.Reward||other.Progress<.51);
        float rail=(float)(s.GateLid!=0?s.GateLid:other?.GateLid??0);
        gateBolt.Position=V.Right*.27f*rail;
        door.Position=new V(0,Mathf.Lerp(door.Position.Y,Mathf.Abs(rail)>=.99f?3.38f:0,snap?1:1-Mathf.Exp(-dt*6)),.46f);
        dusk=Mathf.Lerp(dusk,1-(float)s.Light,snap?1:1-Mathf.Exp(-dt*2));
        sun.LightEnergy=Mathf.Lerp(1.81f,.215f,dusk);
        sun.LightColor=new Color("ffe3bf").Lerp(new Color("aacfff"),dusk);
        edge.LightEnergy=Mathf.Lerp(1.03f,.31f,dusk);
        edge.LightColor=new Color("ffefd4").Lerp(new Color("9ebefa"),dusk);
        env.AmbientLightColor=new Color("e2f1ff").Lerp(new Color("789aca"),dusk);
        env.AmbientLightEnergy=Mathf.Lerp(.49f,.39f,dusk);
        env.BackgroundColor=new Color("ebf4ff").Lerp(new Color("314971"),dusk);
    }
}
