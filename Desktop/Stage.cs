using Godot;
using Qiyu.Core;
using Qiyu.Motion;
using System;
using V=Godot.Vector3;
using static Godot.Mathf;

namespace Qiyu;

public partial class Stage : Node3D
{
    public Aviary Room=new();
    private CockatielRig primary=new(),partner=new();
    private bool peach;
    private int setup;
    private void Configure(State s)
    {
        bool next=s.Species==Species.PeachFaced;
        if(next==peach&&setup==s.Layout)return;
        if(next==peach&&setup>=3&&s.Layout>=3)
        {
            setup=s.Layout;Room.SetDoor(setup);return;
        }
        var old=Room;RemoveChild(old);old.QueueFree();
        Room=new Aviary();AddChild(Room);Room.Build(next,s.Layout);setup=s.Layout;
        if(next!=peach)
        {
            peach=next;primary.QueueFree();partner.QueueFree();
            primary=new CockatielRig();partner=new CockatielRig();
            foreach(var rig in new[]{primary,partner})
            {
                AddChild(rig);
                rig.LoadModel(peach?"res://Assets/Lovebird.glb":"res://Assets/Bird.glb",peach);
            }
        }
        reset=true;
    }
    public CockatielRig Bird{get;private set;}=null!;
    public CockatielRig Peer{get;private set;}=null!;
    private float actionCam,ladderCam;
    private bool manual;
    private Camera3D cam=new(){Near=.045f,Far=230,Fov=28};
    private CameraAttributesPractical lens=new()
    {
        DofBlurFarEnabled=false,DofBlurNearEnabled=false,DofBlurAmount=.215f,
        DofBlurFarTransition=3.5f
    };
    public bool BackgroundBlur
    {
        get=>lens.DofBlurFarEnabled;
        set=>lens.DofBlurFarEnabled=value;
    }
    public bool Wide{get;private set;}
    public bool Corner{get;private set;}
    // The wide camera has a long lens. Project the head into a virtual listening space in metres.
    internal V SoundPoint(State s)
    {
        var e=s.EarPosition;
        var toHead=new V(e.X,e.Y,e.Z)-center;
        var x=Clamp(toHead.Dot(cam.GlobalBasis.X)/Max(3f,span*.52f),-.95f,.95f);
        float depth=Clamp(1.55f+toHead.Dot(-cam.GlobalBasis.Z)*.071f,.95f,3.5f);
        return cam.ToGlobal(new V(x*depth,0,-depth));
    }
    public bool Stylized;
    public double VoiceDelay;
    private (bool wide,bool manual,float angle,float elevation,float zoom) savedView;
    public void SetCorner(bool enabled)
    {
        if(Corner==enabled)return;
        if(enabled)
        {
            savedView=(Wide,manual,angle,elevation,zoom);
            Default(false);
        }
        else (Wide,manual,angle,elevation,zoom)=savedView;
        Corner=enabled;
        Snap();
    }
    private V center;
    public int Inspection {get;private set;}
    public void InspectRoom(int index)
    {
        if(index==Inspection)return;
        Inspection=index;reset=true;
    }
    private float angle=1.12f,elevation=.17f,zoom=1,span=4.2f;
    private bool reset=true;
    public void Build()
    {
        Default(true);
        AddChild(Room);Room.Build();
        AddChild(primary);primary.LoadModel();AddChild(partner);partner.LoadModel();partner.Visible=false;Bird=primary;Peer=partner;
        AddChild(cam);cam.Attributes=lens; cam.MakeCurrent();
    }
    public void Orbit(Vector2 motion)
    {
        manual=true;angle-=motion.X*.006f;
        elevation=Clamp(elevation+motion.Y*.005f,-.04f,1.31f);
    }
    public void Zoom(float steps)=>zoom=Clamp(zoom*Pow(.87f,steps),.44f,1.58f);
    public void Default(bool wide=false)
    {
        Inspection=0;Wide=wide;manual=false;
        angle=wide?.36f:1.12f;
        elevation=wide?.40f:.17f;
        zoom=1;
    }
    public void Closeup(){Default(); zoom=.57f; elevation=.23f;}
    public void Snap()=>reset=true;
    private static float Smooth(float a,float b,float x)
    {
        var t=Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);
    }
    private static float Pulse(float a,float b,float c,float d,float x)=>Smooth(a,b,x)*(1-Smooth(c,d,x));
    public int Pick(Vector2 mouse)
    {
        int i=0;float closest=110;
        foreach(var rig in new[]{primary,partner})
        {
            if(!rig.Visible)continue;
            float d=cam.UnprojectPosition(rig.ToGlobal(V.Up*.91f)).DistanceTo(mouse);
            if(d<closest){i=rig==primary?1:2;closest=d;}
        }
        return i;
    }
    public void ShowState(State s,float dt,float drawerFraction,float aspect,State? peer=null,bool other=false)
    {
        Configure(s);Room.Update(s,dt,reset,peer);
        Bird=other?partner:primary;Peer=other?primary:partner;
        Bird.Visible=true;Peer.Visible=peer!=null&&(!Corner||s.Meeting!=Encounter.None);
        Bird.SetLook(Stylized,other?.76f:0);Peer.SetLook(Stylized,other?0:.76f);
        V root;
        if(peer!=null && peer.Meeting==Encounter.Groom)
        {
            root=Pose(s,Bird,s.Seat);
            Pose(peer,Peer,peer.Seat,Bird.ToGlobal(Bird.Crown));
        }
        else
        {
            if(peer!=null)Pose(peer,Peer,peer.Seat,Room.At(s.Place)+V.Up*(peach?.78f:1.24f));
            root=Pose(s,Bird,s.Seat,peer==null?null:Peer.ToGlobal(Peer.Crown));
        }
        if(Corner&&peer!=null&&s.Meeting!=Encounter.None)root=(root+Peer.Position)*.5f;
        Camera(s,root,dt,drawerFraction,aspect);
        Room.UseCorner(Corner,s,s.Seat);
    }
    private V Pose(State s,CockatielRig rig,int seat,V? crown=null)
    {
        var a=s.Action;
        float p=(float)s.Progress;
        V Seat(Site place,float shift)
        {
            if(place is Site.PerchA or Site.PerchB)
                return Room.At(place)+V.Right.Rotated(V.Up,Room.Axis(place))*(shift+.73f*seat);
            return Room.At(place);
        }
        V start=Seat(s.Place,(float)s.StepX+.73f*((s.TransitSeat??seat)-seat));
        V end=Seat(s.Destination,0);
        bool climbing=s.Climbing&&a==Act.Fly;
        bool walk=s.GroundTravel, hop=s.Mode==Passage.Hop;
        float fly=a==Act.Fly&&!climbing&&!walk?p:0;
        float step=(float)s.StepProgress, stride=(float)s.StepDistance;
        if(s.Mutual)
        {
            float span=(float)s.NearShift;
            int count=Math.Max(1,(int)Math.Ceiling(Abs(span)/(peach?.20f:.23f)));
            float along=(float)s.Approach;
            float cycle=(p<.5f?along:1-along)*count;
            step=cycle-Floor(cycle);
            stride=(p<.5f?span:-span)/count;
        }
        float direction=Room.Axis(s.Place);
        float byLadder=peach&&s.Place==Site.PerchB?1:0;
        float climb=0;
        var root=start;
        if(climbing)
        {
            climb=Clamp((p-.12f)/.76f,0,1);
            float u=CockatielRig.ClimbProgress(climb,10);
            root=start.Lerp(end,u);
            byLadder=s.Place==Site.PerchB?1-u:u;
        }
        else if(walk)
        {
            var span=end-start;
            float u=Clamp((p-.10f)/.80f,0,1);
            int count=(int)Math.Ceiling(span.Length()/(peach?.21f:.26f));
            float cycle=u*count;
            step=cycle-Floor(cycle);
            stride=Sign(span.X)*span.Length()/count;
            root=start.Lerp(end,u);
            direction=Atan2(-span.Z*Sign(span.X),Abs(span.X))*Pulse(0,.1f,.9f,1,p);
        }
        else if(a==Act.Fly)
        {
            var delta=end-start;
            float u=Clamp((p-.09f)/.82f,0,1);
            float along=Smooth(0,1,u);
            float loft=Sin(Pi*u);
            root=start.Lerp(end,along);
            // Take off early when climbing, complete the descent only after clearing the perch.
            root.Y+=loft*(hop?.27f+.22f*Abs(delta.Y):.69f+.47f*Abs(delta.Y)+.06f*delta.Length());
            root.Z+=(hop?.095f:.34f)*loft;
            // Clear the rungs on the low side before passing the top rail.
            if(peach&&(s.Place==Site.PerchB||s.Destination==Site.PerchB))
            {
                float fromLow=s.Place==Site.PerchB?u:1-u;
                var clear=new V(0,1.34f,-1.15f).Rotated(V.Up,Room.Axis(Site.PerchB));
                root+=clear*(loft*(1.39f-.78f*fromLow));
            }
            if(s.Space.Domestic && !hop)
            {
                V FlightPoint(float phase)
                {
                    var point=s.Space.Air(s.Place,s.Destination,new(start.X,start.Y,start.Z),new(end.X,end.Y,end.Z),Clamp(phase,0,1));
                    return new(point.X,point.Y,point.Z);
                }
                root=FlightPoint(u);
                delta=FlightPoint(u+.015f)-FlightPoint(u-.015f);
            }
            float heading=Atan2(delta.X,delta.Z);
            float outAngle=Room.Axis(s.Destination);
            direction=LerpAngle(direction,heading,Smooth(.10f,.38f,p));
            direction=LerpAngle(direction,outAngle,Smooth(.62f,.87f,p));
        }
        float growth=1-.06f*(1-(float)s.Maturity);
        rig.Transform=new Transform3D(new Basis(V.Up,direction).Scaled(V.One*growth),root);
        V local=rig.ToLocal(Room.Contact(s));
        float watch=a==Act.Inspect?Pulse(0,.21f,.84f,1,p):0;
        float relief=(float)s.Digestion.Crouch;
        float rest=a==Act.Rest?(1-relief)*Smooth(0,1.45f,(float)s.Elapsed)*Smooth(0,1.1f,(float)(s.Duration-s.Elapsed)):0;
        float groom=(float)s.GroomWeight;
        double soundTime=s.Elapsed-VoiceDelay;
        float note=a==Act.Call?s.Opening(soundTime):0;
        float voiceBreath=a==Act.Call?s.Exhale(soundTime):0;
        float interest=(float)s.OrientWeight;
        V focal=s.Auditory>s.OfferSignal?new V(.8f,1.74f,3.4f):rig.ToLocal(Room.At(Site.Box)+Room.Knob);
        if(s.Place==Site.Box || watch>0)focal=local;
        if(a==Act.Look&&s.LookAt is {} target)focal=rig.ToLocal(Room.At(target)+Room.Knob);
        bool scanning=s.Place>=Site.Sill && a==Act.Look && s.LookAt==null;
        if(scanning)
        {
            V spot=s.Place switch
            {
                Site.Sill=>new V((s.Started&1)==0?4.8f:-5.2f,2.12f,-4.18f),
                Site.Tree=>new V(2.97f,-1.84f,.28f),
                _=>new V(3.66f,-1.7f,1.68f)
            };
            focal=rig.ToLocal(Room.At(s.Place)+spot);
        }
        if(interest>.01f&&watch==0)
            focal=s.Focus switch{
                Attention.Whistle=>new V(.8f,1.74f,3.4f),Attention.Knock=>new V(-2,1.05f,2),
                Attention.Latch=>rig.ToLocal(Room.At(Site.Gate)+Room.Knob),
                _=>rig.ToLocal(Room.At(Site.Box)+Room.Knob)};
        float attention=Max(watch,Max(a==Act.Look&&(s.LookAt!=null||scanning)?Pulse(0,.18f,.75f,1,p)*.82f:0,interest*.87f));
        if(a==Act.Fly||a==Act.Rest)attention=0;
        if(s.Watching is {} location && a is Act.Idle or Act.Look or Act.Step)
        {
            focal=rig.ToLocal(Room.At(location)+Room.Knob);
            attention=Smooth(0,14,s.WatchTicks);
        }
        float bend=0, socialReach=0;
        if(s.Meeting!=Encounter.None || s.Focus==Attention.Companion&&s.OrientWeight>.1)
        {
            if(s.Meeting!=Encounter.None)
            {
                attention=Pulse(0,.16f,.79f,1,p);
                if(s.Meeting==Encounter.Invite)bend=.76f*attention;
                if(s.Meeting==Encounter.Receive)bend=Pulse(.14f,.27f,.73f,.88f,p);
                if(s.Meeting==Encounter.Groom && crown is V point)
                {
                    socialReach=(float)s.Interaction;
                    local=rig.ToLocal(point)+new V(0,.027f*Sin(11*(float)s.Elapsed),.031f*Cos(8*(float)s.Elapsed));
                }
            }
            focal=s.Meeting==Encounter.None&&crown is V who?rig.ToLocal(who):new V((s.Meeting==Encounter.Decline?seat:-seat)*1.3f,peach?.8f:1.18f,.33f);
        }
        double phase=s.Seed==37?0:((s.Seed*31337)%15887)*.021;
        rig.Pose(new RigPose{Relieve=relief,
            Insulation=s.Space.Domestic?(float)s.Thermal.Fluff:0, CoolingWings=s.Space.Domestic?(float)s.Thermal.WingLift:0,
            RecoveryBreath=s.Space.Domestic?(float)s.Thermal.Breath:0,
            Time=s.Time+phase,Juvenile=1-(float)s.Maturity,ActionStart=s.Started/60d+phase,Alert=(float)s.Alert,Rest=rest,Preen=groom,Flight=fly,FlightSeconds=(float)s.Duration,
            ByLadder=byLadder,Climb=climb,Rungs=climbing?10:0,RungDelta=new V(0,s.Place==Site.PerchB?.16f:-.16f,.14f)/growth,
            Step=step,StepDistance=stride/growth,Zone=s.Zone,Hop=hop,
            PerchRadius=Room.Radius(fly>.5f?s.Destination:s.Place)/growth,
            Reach=(float)s.Reach+watch*.21f+socialReach,Bow=bend,AttendPeer=-seat,
            Bite=socialReach>0?socialReach*(.35f+.26f*Cos(23f*(float)s.Elapsed)):a==Act.Push?.64f*Pulse(.17f,.27f,.31f,.38f,p)+.46f*Pulse(.68f,.72f,.75f,.86f,p):
                a is Act.Peck or Act.Drink or Act.Reward?.82f*Pulse(.20f,.33f,.41f,.52f,p)+
                    (a==Act.Peck?.37f*Pulse(.65f,.70f,.90f,.98f,p)*(.62f+.38f*Cos(34f*(float)s.Elapsed)):0):0,
            Swallow=a==Act.Drink?Pulse(.6f,.78f,.84f,1,p):0,
            Target=local,Chirp=note*.88f,VoiceBreath=voiceBreath,Focus=focal,Attention=attention});
        return root;
    }
    private void Camera(State s,V root,float dt,float drawerFraction,float aspect)
    {
        Act a=s.Action;
        float p=(float)s.Progress,fly=a==Act.Fly&&!s.Climbing&&!s.GroundTravel?p:0;
        bool station=!Aviary.Branch(fly>.5f?s.Destination:s.Place);
        float tight=1-Smooth(.47f,.9f,zoom);
        float down=Smooth(.05f,.96f,(float)s.Reach);
        float landing=station?1:0;
        if(a==Act.Fly)landing=Lerp(Aviary.Branch(s.Place)?0:1,Aviary.Branch(s.Destination)?0:1,p);
        var want=root+new V(0,.66f+.08f*landing,-.185f+.38f*landing);
        want+=new V(0,.44f-.74f*down,.49f+.32f*down)*tight;
        want.Y-=.1f*down;
        float flightView=Pulse(0,.33f,.68f,1,fly);
        float vert=3.84f+.14f*landing+1.8f*flightView;
        if(peach)
        {
            vert=2.25f+.26f*landing+1.64f*flightView+(s.Climbing?.50f:0);
            want=root+new V(0,.49f-.04f*landing,.03f+.13f*landing);
            var inward=Bird.Basis*new V(0,.22f-.36f*down,.22f+.09f*down);
            want+=inward*tight;
        }
        if(s.WorkingPuzzle&&!Wide)
        {
            want+=new V(0,-.20f,.18f)*tight;
            vert+=.41f*tight;
        }
        bool house=s.Layout>=3;
        if(Wide)
        {
            want=s.Layout switch{3=>new V(0,4.9f,0),4=>new V(10.1f,2.45f,8.8f),_=>new V(-.34f,1.31f,.42f)};
            vert=s.Layout switch{3=>16.35f,4=>43.75f,_=>8.75f};
        }
        else if(house&&a==Act.Fly&&(s.Place>=Site.Sill||s.Destination>=Site.Sill))
        {
            vert+=8.9f*flightView;
        }
        var widthFactor=Max(1f,(house&&Wide?(s.Layout==3?1.18f:1.38f):1.23f)/((1-drawerFraction)*aspect));
        if(Corner){vert*=s.Meeting==Encounter.None?1.04f:1.3f;want.Y-=.06f;}
        vert=vert*zoom*widthFactor;
        if(Inspection>0&&house)
        {
            (want,vert)=Inspection switch{
                1=>(new V(20.7f,10.2f,-7.2f),21f),
                2=>(new V(33,17,5),8.9f),
                3=>(new V(-11,-3,12),11f),
                4=>(new V(-7,1.6f,19),6f),
                _=>(new V(10.1f,3.6f,8.8f),44f)};
            vert*=Max(1,1.31f/((1-drawerFraction)*aspect));
        }
        float blend=reset?1:1-Exp(-dt*(a==Act.Fly?(house?23f:10.6f):7.2f));
        center=center.Lerp(want,blend);
        span=Lerp(span,vert,reset?1:1-Exp(-dt*5.5f));
        float tilt=manual||Wide?0:(s.Place is Site.Box or Site.Gate?1:0);
        actionCam=Lerp(actionCam,tilt,reset?1:1-Exp(-dt*3));
        float pitch=Clamp(elevation+(Wide&&house?(s.Layout==3?-.15f:.075f):0)+(Wide?0:.13f*landing)+.178f*actionCam,-.045f,1.43f);
        float nearLadder=!manual&&peach&&(s.Climbing||s.Place is Site.PerchB or Site.PerchA)?1:0;
        ladderCam=Lerp(ladderCam,nearLadder,reset?1:1-Exp(-dt*4));
        float ramp=s.Climbing?Pulse(0,.18f,.82f,1,(float)s.Progress):0;
        float framing=Wide&&house?(s.Layout==4?.008f:peach?.51f:.04f):0;
        float orbitOffset=house?Lerp(1.36f,.30f,ramp):.39f;
        float axis=angle-framing-.29f*actionCam-(Wide?0:orbitOffset*ladderCam);
        if(Inspection>0)
        {
            axis=Inspection switch{1=>.08f,2=>-1.15f,3=>1.73f,4=>.27f,_=>-.50f};
            pitch=Inspection switch{2=>-.08f,1=>.08f,3=>.10f,4=>.28f,_=>.37f};
        }
        V look=new V(Sin(axis)*Cos(pitch),Sin(pitch),Cos(axis)*Cos(pitch));
        float dist=Min(house?110f:10.8f,span/(2*Tan(DegToRad(14))));
        if(Inspection==3)dist=8.6f;
        // Keep the camera inside the room even when the user zooms far out.
        cam.Fov=RadToDeg(2*Atan(span*.5f/dist));
        cam.Position=center+look*dist;
        cam.LookAt(center,V.Up);
        cam.HOffset=span*aspect*drawerFraction*.5f;
        if(BackgroundBlur)
        {
            lens.DofBlurFarDistance=dist+(Wide?2.65f:1.12f);
            lens.DofBlurAmount=Wide?.09f:.225f;
        }
        Room.Sightline(cam.Position,root,Wide,s);
        reset=false;
    }
}
