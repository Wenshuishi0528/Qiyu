using Godot;
using Qiyu.Core;
using System;
using System.Collections.Generic;
using V=Godot.Vector3;

namespace Qiyu;

public partial class Aviary
{
    private Node3D grille=null!,hinge=null!,latch=null!;
    private Material steel=null!,verdigris=null!,wire=null!,ghost=null!;
    private readonly List<(MultiMeshInstance3D Batch,V Normal,float Plane)> panels=new();
    private readonly List<(Node3D Part,V Normal,float Plane)> rims=new();
    private readonly List<Node3D> supports=new();
    private float swivel;
    private const float W=Space.HalfWidth,D=Space.HalfDepth,H=Space.Top;
    public void SetDoor(int layout){Layout=layout;}
    private void Wires(Node3D parent,V low,V high,V normal,float pitch)
    {
        V span=high-low;
        V axis=span.X>.01f?V.Right:V.Back;
        V up=span.Y>.01f?V.Up:V.Back;
        int count=(int)Math.Ceiling(span.Dot(axis)/pitch);
        float length=span.Dot(up);
        var mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
            Mesh=new CylinderMesh{Height=length,TopRadius=.0135f,BottomRadius=.0135f,RadialSegments=8,Rings=1},
            InstanceCount=count-1};
        for(int i=1;i<count;i++)
            mesh.SetInstanceTransform(i-1,new Transform3D(new Basis(new Quaternion(V.Up,up)),
                low+axis*(span.Dot(axis)*i/count)+up*length*.5f));
        var g=new MultiMeshInstance3D{Multimesh=mesh,MaterialOverride=wire,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        parent.AddChild(g);
        panels.Add((g,normal,low.Dot(normal)));
    }
    private void DomesticView(V camera,V focus,bool wide)
    {
        foreach(var (batch,n,plane) in panels)
        {
            bool near=batch.GetParent()==hinge?
                (Layout==3 && camera.Z>D) || (Layout==4 && !wide && focus.Z<=D+.5f) : camera.Dot(n)>plane && (wide||focus.Dot(n)<plane+.21f);
            batch.Visible=!near||wide;
            var mat=near?ghost:wire;
            if(batch.MaterialOverride!=mat)batch.MaterialOverride=mat;
        }
        foreach(var (part,n,plane) in rims)
            part.Visible=wide||camera.Dot(n)<plane+.03f||focus.Dot(n)>plane+.45f;
        grille.Visible=wide||camera.Z<D||focus.Z>D+.35f;
        hinge.Visible=wide||camera.Z<D || (Layout==4&&focus.Z>D+.5f);
        foreach(var cord in supports)
        {
            var dir=camera-focus;dir.Y=0;
            var basePoint=cord.GlobalPosition-focus;basePoint.Y=0;
            float t=basePoint.Dot(dir)/Math.Max(.01f,dir.LengthSquared());
            cord.Visible=wide || t<=0 || t>1 || (dir*t-basePoint).Length()>.91f;
        }
        RoomView(camera,focus,wide);
    }
    private void Cage(Node3D scene)
    {
        steel=Paint("344b4d",.42f,.48f);
        verdigris=Paint("244641",.44f,.26f);
        wire=Paint("687776",.46f,.52f);
        ghost=new StandardMaterial3D{AlbedoColor=new Color(.29f,.35f,.33f,.135f),
            Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.5f};
        var lining=Paint("efead9",.86f);
        var c=Group(scene,V.Zero);
        float pitch=Peach?.134f:.16f;
        // Removable lined pan and rolled lip.
        Box(c,new V(0,-.30f,0),new V(15.77f,.55f,9.13f),verdigris,.111f);
        Box(c,new V(0,-.052f,0),new V(15.27f,.104f,8.65f),lining,.044f);
        Box(c,new V(0,-.285f,4.57f),new V(14.92f,.38f,.095f),steel,.041f);
        Box(c,new V(0,-.285f,4.64f),new V(2.25f,.22f,.11f),brass,.045f);
        Box(c,new V(0,-.28f,4.7f),new V(1.99f,.095f,.034f),verdigris,.028f);
        foreach(int i in new[]{-1,1})
        {
            foreach(int j in new[]{-1,1})
            {
                var top=new V(W*i,H,D*j);
                var post=Box(c,new V(top.X,H/2,top.Z),new V(.185f,H+.29f,.185f),steel,.041f);
                rims.Add((post,new V(i,0,j).Normalized(),(W+D)*.707f));
                Box(c,top+V.Up*.077f,new V(.243f,.215f,.243f),brass,.05f);
                Box(c,new V(i*W,.16f,j*D),new V(.239f,.28f,.239f),brass,.046f);
            }
            V side=V.Right*i;V end=V.Back*i;
            var frame=Group(c,V.Zero);
            rims.Add((frame,side,W));
            Wires(c,new V(i*W,0,-D),new V(i*W,H,D),side,pitch);
            foreach(float y in new[]{.14f,3.15f,6.12f,9.22f,H})
                Box(frame,new V(W*i,y,0),new V(.11f,y==H?.18f:.073f,D*2),steel,.026f);
            foreach(float y in new[]{.12f,H})
            {
                Box(c,new V(0,y,D*i),new V(W*2+.12f,y==H?.19f:.24f,.144f),verdigris,.03f);
                Box(c,new V(W*i,y,0),new V(.144f,y==H?.19f:.24f,D*2),verdigris,.03f);
            }
        }
        Wires(c,new V(-W,H,-D),new V(W,H,D),V.Up,pitch);
        Wires(c,new V(-W,0,-D),new V(W,H,-D),V.Forward,pitch);
        var rear=Group(c,V.Zero);rims.Add((rear,V.Forward,D));
        for(int i=-1;i<=1;i++)
        {
            Box(rear,new V(0,6.12f+3.04f*i,-D),new V(W*2,.066f,.064f),steel,.018f);
            var topRail=Box(c,new V(W*i*.5f,H,0),new V(.072f,.071f,D*2),steel,.017f);
            rims.Add((topRail,V.Up,H));
        }
        // Front opening is 75 cm across. The landing board projects to both sides of the frame.
        grille=Group(c,V.Zero);
        const float w=3.75f,y0=3.28f,y1=9.22f;
        Wires(c,new V(-W,0,D),new V(-w,H,D),V.Back,pitch);
        Wires(c,new V(w,0,D),new V(W,H,D),V.Back,pitch);
        Wires(c,new V(-w,0,D),new V(w,y0,D),V.Back,pitch);
        Wires(c,new V(-w,y1,D),new V(w,H,D),V.Back,pitch);
        foreach(float y in new[]{y0,y1})
            Box(grille,new V(0,y,D),new V(2*W,.077f,.09f),steel,.021f);
        foreach(float side in new[]{-w,w})
            Box(grille,new V(side,H/2,D),new V(.095f,H,.10f),steel,.026f);
        hinge=Group(c,new V(-w,y0,D+.08f));
        Wires(hinge,V.Zero,new V(2*w,y1-y0,0),V.Back,pitch);
        foreach(float h in new[]{0,y1-y0})
            Box(hinge,new V(w,h,0),new V(w*2,.084f,.084f),steel,.021f);
        foreach(float x in new[]{0,w*2})
            Box(hinge,new V(x,(y1-y0)/2,0),new V(.092f,y1-y0,.092f),steel,.021f);
        foreach(float y in new[]{.47f,5.53f})
            Beam(hinge,new V(0,y-.26f,0),new V(0,y+.26f,0),.084f,brass);
        latch=Group(hinge,new V(w*2-.3f,2.83f,.08f));
        Box(latch,V.Zero,new V(.55f,.43f,.084f),verdigris,.067f);
        Beam(latch,new V(-.27f,0,.094f),new V(.49f,0,.094f),.052f,brass);
        Oval(latch,new V(-.15f,.09f,.095f),new V(.071f,.147f,.073f),brass);
        swivel=Layout==4?-2.35f:0;
        hinge.Rotation=V.Up*swivel;
        Box(roots[(int)Site.Gate],new V(0,-.08f,0),new V(3.6f,.16f,1.44f),ash,.05f);
        foreach(int i in new[]{-1,1})
        {
            var x=i*1.46f;
            Beam(c,new V(x,2.33f,D),new V(x,3.08f,D+.58f),.048f,steel);
            Beam(c,new V(x,2.33f,D),new V(x,3.08f,D-.58f),.048f,steel);
            Box(c,new V(x,2.38f,D),new V(.26f,.36f,.08f),steel,.033f);
        }
        NaturalPerch(0,-1);NaturalPerch(1,1);
        var bell=Group(c,V.Zero);var rings=Group(c,V.Zero);
        Hanging(bell,new V(5.99f,H,2.33f),0);
        Hanging(rings,new V(-6.34f,H,.91f),1);
        obstructions.Add((bell,new V(5.99f,8.12f,2.33f),1.97f));
        obstructions.Add((rings,new V(-6.34f,7.9f,.91f),1.96f));
        Stand(c);
    }
    private void NaturalPerch(int index,int sign)
    {
        var n=roots[index];float r=Radius((Site)index);
        var axis=V.Right.Rotated(V.Up,Axis((Site)index));
        float edge=Peach?1.86f:(W-sign*sites[index].X);
        var p=new V(sign*edge,-r,0);var q=new V(-sign*1.63f,-r,0);
        Beam(n,p,q,r,bark,r,56);
        var knot=q+new V(-.51f*sign,.06f,.08f);
        Beam(n,q,knot,r,bark,r*.81f);
        Beam(n,knot,knot+new V(-.36f*sign,.13f,-.072f),r*.81f,bark,.051f);
        Beam(n,knot,knot+new V(-.246f*sign,-.22f,.107f),r*.54f,bark,.042f);
        Oval(n,knot,V.One*(r*.8f),bark);
        if(Peach)
        {
            foreach(int dir in new[]{-1,1})
            {
                V point=sites[index]+axis*edge*dir-V.Up*r;
                supports.Add(Beam(greenery!,point,new V(point.X,H,point.Z),.028f,Paint("af9669")));
            }
        }
        else
        {
            Beam(n,p-V.Right*.064f,p+V.Right*.067f,.266f,steel);
            Beam(n,p,p+V.Right*(sign*.178f),.109f,brass);
        }
        for(int j=0;j<10;j++)
        {
            V point=p-V.Right*sign*(.19f+.032f*j);
            Beam(n,point,point-V.Right*sign*.028f,r+.022f,Paint("d3b68a",.87f));
        }
    }
    private void Hanging(Node3D g,V x,int form)
    {
        Material pine=Paint("629b92"),coral=Paint("d67447"),flax=Paint("d8b580"),yellow=Paint("dca23b");
        var ring=new TorusMesh{InnerRadius=.14f,OuterRadius=.192f,Rings=20,RingSegments=12};
        Add(g,ring,brass,x-V.Up*.115f).Rotation=V.Right*1.57f;
        var chain=x-V.Up*.24f;
        if(form==1)
        {
            for(int i=0;i<6;i++)
            {
                var y=chain-V.Up*i*.274f;
                Add(g,ring,brass,y).Rotation=new V(1.571f,.91f*i,0);
            }
            for(int i=0;i<3;i++)
                Add(g,new TorusMesh{InnerRadius=.411f,OuterRadius=.53f,Rings=36,RingSegments=10},
                    i==2?pine:i==1?coral:ash,chain-V.Up*(1.96f+i*.85f)).Rotation=new V(1.57f,.44f+i*1.51f,0);
            return;
        }
        Beam(g,x,x-V.Up*3.76f,.061f,flax);
        for(int i=0;i<7;i++)
        {
            var at=chain-V.Up*(.31f+i*.446f);
            if(i%2==0)Oval(g,at,V.One*.224f,i==2?coral:i==4?pine:yellow);
            else Box(g,at,new V(.82f,.31f,.47f),i==1?pine:i==3?ash:coral,.062f).Rotation=V.Up*(2.12f*i);
        }
        Pot(g,x-V.Up*4.34f,brass,(.29f,0),(.27f,.065f),(.19f,.43f),(.13f,.54f),(.043f,.61f),(0,.61f));
        Oval(g,x-V.Up*4.35f,V.One*.081f,dark);
    }
    private void Stand(Node3D g)
    {
        Box(g,new V(0,-.72f,0),new V(15.96f,.32f,9.35f),oak,.072f);
        var lower=Group(g,V.Up*-5.88f);
        Box(lower,V.Zero,new V(15.06f,.23f,8.52f),ash,.052f);
        foreach(float i in new[]{-1,1})foreach(float j in new[]{-1,1})
        {
            V foot=new V(i*7.27f,-6.51f,j*4);
            Beam(g,foot,foot+V.Up*5.85f,.173f,steel);
            Beam(g,foot-V.Right*.19f,foot+V.Right*.19f,.17f,brass);
            Beam(g,foot-V.Right*.128f-V.Up*.17f,foot+V.Right*.128f-V.Up*.17f,.32f,Paint("353537"));
        }
        for(int i=0;i<3;i++)
        {
            V a=new V((i-1)*4.78f,1.46f,.12f);
            Box(lower,a,new V(4.2f,2.72f,6.75f),i==1?Paint("8f9d87"):Paint("c3ac86"),.19f);
            Box(lower,a+V.Up*1.29f,new V(4.29f,.23f,6.86f),i==1?jade:ash,.061f);
            Box(lower,a+new V(0,.4f,3.39f),new V(1.52f,.41f,.043f),dark,.021f);
            Box(lower,a+new V(0,.38f,3.417f),new V(1.42f,.26f,.037f),Paint("e7dcba"),.014f);
        }
    }
}
