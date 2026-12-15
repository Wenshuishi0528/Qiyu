using Godot;
using System;
using static System.MathF;

namespace Qiyu.Motion;

/// <summary>
/// Absolute time in seconds. Coordinates are in dm, with the rod parallel to X, Y up and
/// the bird facing +Z. The actor controls world position and yaw, this rig works locally.
/// Step and Flight are traversal progress, all other weights are normalized envelopes.
/// </summary>
public struct RigPose
{
    public double Time, ActionStart;
    public float Juvenile, Relieve;
    public bool Hop;
    public int Zone;
    public float Swallow, Bow, AttendPeer;
    public float Alert, Rest, Preen, Flight, FlightSeconds, Step, StepDistance;
    public float Insulation, CoolingWings, RecoveryBreath;
    public float Reach, Bite, Chirp, VoiceBreath, PerchRadius, Attention;
    public Vector3 Target, Focus;
    public float Climb, ByLadder;
    public int Rungs;
    public Vector3 RungDelta;
}

/// <summary>Render pose is derived from the animal's current motor intent. No actions or
/// rewards are decided here. The feeding solver returns the actual bill position for contact tests.</summary>
public partial class CockatielRig : Node3D
{
    private Node3D _body = null!, _neck = null!, _head = null!;
    private Node3D? _crest;
    private PlumageSkin? _skin;
    private Node3D _bill = null!, _jaw = null!, _tail = null!, _wingP = null!, _wingN = null!;
    private Morph _blink = null!, _fan = null!, _spreadN = null!, _spreadP = null!;
    private PercherFeet _feet = null!;
    private Vector3 _toNeck, _toHead, _toBill, _toTip;
    private Vector3 _bodyRest, _tailSpan;
    private float _size, _footSpan;
    private bool _peach;

    /// <summary>Rig-local end effectors in dm. Foot markers sit on the support at contact.</summary>
    public Vector3 Crown {get;private set;}
    public Vector3 BeakTip { get; private set; }
    public Vector3 FootN { get; private set; }
    public Vector3 FootP { get; private set; }
    public float GripN { get; private set; }
    public float GripP { get; private set; }
    public float ClimbBillGrip { get; private set; }
    public static float ClimbProgress(float t, int count) => LadderGait.Progress(t,count);

    private sealed class Morph
    {
        private readonly MeshInstance3D? _mesh;
        private readonly int _index;
        private float _last = -1f;
        public Morph(Node3D root, string target)
        {
            _mesh = Find(root, target);
            if (_mesh != null) _index = _mesh.FindBlendShapeByName(target);
            else GD.PushWarning($"Cockatiel mesh {root.Name} lacks the {target} blend shape.");
        }
        private static MeshInstance3D? Find(Node node, string target)
        {
            if (node is MeshInstance3D m && m.GetBlendShapeCount() > 0 &&
                m.FindBlendShapeByName(target) >= 0) return m;
            foreach (var child in node.GetChildren())
                if (Find(child, target) is { } found) return found;
            return null;
        }
        public void Set(float weight)
        {
            if (Abs(_last - weight) < .00005f) return;
            _mesh?.SetBlendShapeValue(_index, weight);
            _last = weight;
        }
    }

    public void LoadModel(string path = "res://Assets/Bird.glb", bool lovebird = false)
    {
        var bird = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        AddChild(bird);
        Node3D Part(string name) => bird.FindChild(name, true, false) as Node3D ??
            throw new InvalidOperationException($"Missing {name} pivot in {path}.");
        _body = Part("Body"); _neck = Part("Neck"); _head = Part("Head");
        _crest = bird.FindChild("Crest",true,false) as Node3D;
        _bill = Part("Bill"); _jaw = Part("Jaw");
        _wingP = Part("WingP"); _wingN = Part("WingN"); _tail = Part("Tail");
        _blink = new Morph(Part("Lids"), "Blink");
        _spreadP = new Morph(_wingP, "Spread"); _spreadN = new Morph(_wingN, "Spread");
        _fan = new Morph(_tail, "Fan");

        _peach = lovebird || _crest == null;
        _jaw.Position += _peach ? new Vector3(0,.0125f,.008f) : new Vector3(0,.013f,.01f);
        _bodyRest = _body.Position;
        _toNeck = _neck.Position;
        _toHead = _head.Position;
        _toBill = _bill.Position;
        _toTip = (bird.FindChild("BeakTip",true,false) as Node3D)?.Position ??
            new Vector3(0, 1.148f, .835f) - (_body.Position + _toNeck + _toHead + _toBill);
        _tailSpan = (bird.FindChild("TailTip",true,false) as Node3D)?.Position ??
            new Vector3(0,-1.06f,-1.48f);
        _size = _peach ? .637f : 1f;
        Vector3 hipP = (bird.FindChild("LegP",true,false) as Node3D)?.Position ??
            new Vector3(.15f,-.22f,.018f);
        _footSpan = hipP.X;
        if (bird.FindChild("Plumage",true,false) is MeshInstance3D surface)
            _skin = new PlumageSkin(surface,_toNeck+_toHead,new Vector3(0,1,.258f)/(_peach?.270f:.410f));
        _feet = new PercherFeet(this,hipP,_peach);
        Pose(new RigPose { PerchRadius = .12f });
    }

    private static float Unit(float x) => Math.Clamp(x, 0f, 1f);
    private static float Ease(float from, float to, float t)
    {
        float u = Unit((t - from) / (to - from));
        return u*u*(3f-2f*u);
    }
    private static float Pulse(float a, float b, float c, float d, float t) =>
        Ease(a,b,t) * (1f - Ease(c,d,t));
    private static float Mix(float a, float b, float m) => a + (b-a)*m;
    private static Basis Pitch(float a) => new(Vector3.Right, a);
    private static Basis Roll(float a) => new(Vector3.Back, a);
    private static Basis Aim(float yaw, float pitch, float roll) =>
        new Basis(Vector3.Up, yaw) * Pitch(pitch) * Roll(roll);

    // Counter-based sampling avoids consuming the ecology's random stream at display rate.
    private static float Noise(int k)
    {
        uint a = unchecked((uint)k * 747796405u + 2891336453u);
        uint b = unchecked(((a >> (int)((a >> 28) + 4)) ^ a) * 277803737u);
        return ((b >> 22) ^ b) * (1f / uint.MaxValue);
    }

    private static Vector3 LookSample(int index)
    {
        float yaw = Noise(index*7) * 2.48f - 1.21f;
        if (Noise(index*7 + 1) < .23f) yaw = .54f; // Occasionally inspect the near-side viewer.
        float tilt = (Noise(index*7 + 2) - .43f) * .57f;
        float roll = (Noise(index*7 + 3) - .5f) * (.13f + 1.04f * Pow(Noise(index*7 + 4), 5f));
        return new(yaw, tilt, roll);
    }

    private static Vector3 Scan(double time)
    {
        // Adjacent fixations have different start offsets. Hold the gaze between short darts.
        int k = (int)Math.Floor(time / 2.34);
        float phase = (float)(time - k * 2.34);
        float onset = .14f + Noise(k*7 + 5) * 1.78f;
        var previous = LookSample(k-1); var next = LookSample(k);
        float duration = .105f + .061f * Abs(previous.X - next.X);
        return previous.Lerp(next, Ease(onset, onset + duration, phase));
    }

    private static float Blink(double time)
    {
        int k = (int)Math.Floor((time+.53) / 4.6);
        float age = (float)(time + .53 - k * 4.6) - Noise(k + 546)*3.8f;
        float single = Pulse(0f,.048f,.063f,.148f,age);
        return Noise(k+681)<.18f ? single + Pulse(.246f,.286f,.309f,.398f,age) : single;
    }

    // The bill's hook and the neck/chest are treated as two unequal links in the plane
    // containing the target. Choose the elbow-up solution so the head stays over the bill.
    private (float body, float head, float yaw, float extra) ReachAngles(Vector3 ray, Vector3 hook,
        float extension)
    {
        Vector3 spine = _toNeck + _toHead;
        float d = Max(.001f, ray.Length()), h = hook.Length();
        float extra = Math.Clamp(Max(extension,d-h-spine.Length()+.006f*_size), 0f, .105f*_size);
        float s = spine.Length() + extra;
        float elevation = Acos(Math.Clamp(ray.Y / d, -1f, 1f));
        float alpha = Acos(Math.Clamp((d*d + s*s - h*h) / (2f*d*s), -1f, 1f));
        float beta  = Acos(Math.Clamp((d*d + h*h - s*s) / (2f*d*h), -1f, 1f));
        return (elevation - alpha - Atan2(spine.Z, spine.Y),
                elevation + beta  - Atan2(hook.Z, hook.Y), Atan2(ray.X, ray.Z), extra);
    }

    public void Pose(RigPose pose)
    {
        double t = pose.Time * (_peach ? 1.136 : 1.0);
        // Retain sub-frame phase resolution in sessions several days into a saved life.
        float Wave(double rate, float offset = 0f) => (float)Math.Sin(t*rate + offset);
        float f = Unit(pose.Flight), step = Unit(pose.Step);
        var ladder = new LadderGait(pose);
        ClimbBillGrip = ladder.Contact;
        float fly = Pulse(.034f,.235f,.712f,.954f,f);
        float brace = Pulse(0f,.075f,.091f,.18f,f) + Pulse(.808f,.907f,.922f,1f,f);
        float tuck = Pulse(.091f,.346f,.633f,.877f,f);
        float free = 1f - fly;
        float ground = pose.PerchRadius > .04f ? 0f : free;
        float reach = Max(Unit(pose.Reach), ladder.Support);
        float alert = Unit(pose.Alert), rest = Unit(pose.Rest)*(1f-reach)*free;
        float preen = Unit(pose.Preen)*(1f-reach)*free;
        float focus = Unit(pose.Attention)*(1f-preen);
        float _preenSide = (pose.Zone&1)==0 ? 1f : -1f;
        float _restSide = Math.Sin(pose.ActionStart*.637) > 0 ? 1f : -1f;
        float balance = Ease(.39f,.84f,rest);
        float snooze = Ease(.72f,1f,rest);

        float bow=pose.Bow;
        float relaxed=free*(1-ladder.Blend)*(1-reach)*(1-.82f*preen)*(1-.75f*bow);
        float insulating=relaxed*pose.Insulation;
        float pant=relaxed*pose.RecoveryBreath;
        float breathing = Wave(3.484, .37f*Wave(.62))*(1-.53f*pant) + pose.VoiceBreath*1.47f
            + pant*1.55f*Wave(8.23,.41f*Wave(1.37));
        float pecks = Wave(17.5, .91f*Wave(5.03));
        // Whole strokes, phase-locked to the first leap and last braking upstroke. The
        // order of magnitude follows Hedrick et al. (2003), JEB 206, Fig. 6, not a
        // measured gait for this short domestic trajectory.
        float duration = pose.FlightSeconds > 0 ? pose.FlightSeconds : 1.30f;
        float beats = Math.Clamp(Round(duration*(_peach?10.8f:8.7f)*.80f),pose.Hop?1f:3f,22f);
        if(pose.Hop) beats=_peach?2:1;
        float phase = Tau * beats * Unit((f-.10f)/.80f);
        float pulse = Cos(phase), recovery = Max(0f,-Sin(phase));
        float drift = Wave(1.42) * Wave(.93);
        float shift = Sign(pose.StepDistance) * (Pulse(.38f,.52f,.75f,.98f,step)
                    - Pulse(.00f,.107f,.335f,.476f,step));
        float stride = Abs(pose.StepDistance) > .0001f ? Abs(Sin(2f*PI*step)) : 0f;

        // Small intentional shifts of the sternum precede foot release and counterbalance
        // the neck. The eyes and bill are stabilized separately from the respiratory rhythm.
        var center = new Vector3(.009f*drift + .057f*shift + .024f*preen*_preenSide - .118f*balance*_restSide,
            .627f - .016f*ground + .006f*breathing - .047f*rest + .020f*alert
            - .083f*brace - .018f*stride + fly * (-.019f*pulse - .035f),
            -.078f + .008f*breathing - .018f*ground + .025f*alert);
        center.Y-=.076f*bow+.075f*pose.Relieve;
        center = center.Lerp(new Vector3(0,.526f,.014f),reach);
        // Scale the postural displacements, not the artwork. Limb anchors, bill and tail
        // come from each species' own mesh and are measured directly in its rest frame.
        center = _bodyRest + (center-new Vector3(0,.65f,-.055f))*_size;
        center.Z -= Unit(pose.ByLadder)*.105f*free;
        center = center.Lerp(new Vector3(.019f*ladder.Shift,.331f-.006f*Abs(ladder.Shift),-.207f),ladder.Blend);
        float opening = Unit(pose.Bite + pose.Chirp + .18f*Ease(.42f,.86f,pant)*(1-pose.Chirp) + preen*(.43f+.36f*pecks) + ladder.BillOpening);
        float upper = -.072f*opening;
        Vector3 hook = _toBill + Pitch(upper)*_toTip;
        var ray = (ladder.Support > 0 ? ladder.BillTarget : pose.Target) - center;
        // Shorter individuals unfold more of the neck at the upper end of a reach
        // to keep the breast clear of the rung below the bill.
        float unfold = ladder.Support*Ease(.70f,.83f,ray.Length())*
            (.007f+.91f*Max(0f,pose.RungDelta.Z/.14f-1f));
        var ik = ReachAngles(ray, hook,unfold);
        var scan = Scan(t);
        float chestYaw = .076f*Scan(t-.115).X*(1f-rest)*(1f-preen) +
            preen*_preenSide*.146f + balance*_restSide*.093f;
        float chestPitch = .165f*pose.Relieve + .012f * breathing - .051f*alert + .16f*ground + .11f*rest - .051f*(1f-ground)*free +
            .44f*bow + .091f*preen + .54f*fly + .16f*brace;
        float chestRoll = .011f * drift - .063f*shift - preen*_preenSide*.04f + .049f*balance*_restSide;
        chestYaw *= 1f-ladder.Blend;
        chestPitch = Mix(chestPitch,-.091f,ladder.Blend);
        chestRoll -= .08f*ladder.Shift;
        var chest = Aim(Mix(chestYaw*free, ik.yaw, reach),
                        Mix(chestPitch, ik.body, reach), chestRoll*(1f-reach));
        _body.Transform = new Transform3D(chest, center);

        Vector3 neckPivot = _body.Transform * _toNeck;
        var extension = new Vector3(.042f*scan.X*(1f-rest)*(1f-preen) + .063f*preen*_preenSide + .048f*snooze*_restSide,
            -.006f*breathing - .032f*insulating - .094f*rest - .059f*preen + .042f*alert,
            .019f*drift - .057f*rest + .036f*alert - .025f*preen);
        Vector3 neckSpan = _toHead + extension*((1f-reach)*free*_size) +
            (_toNeck + _toHead).Normalized()*(ik.extra*reach);
        Vector3 headCenter = neckPivot + chest*neckSpan;
        // Use an explicit frame so sub-degree neck shifts are not lost in rotation conversion.
        static Basis Along(Vector3 v)
        {
            var z = Vector3.Right.Cross(v).Normalized();
            return new Basis(v.Cross(z).Normalized(),v,z);
        }
        var sleeve = Along(neckSpan)*Along(_toHead).Inverse();
        _neck.Transform = new Transform3D(sleeve, _toNeck);
        Vector3 gaze = scan;
        if (focus > .001f)
        {
            var target = pose.Focus - headCenter;
            float azimuth = Math.Clamp(Atan2(target.X,target.Z),-1.89f,1.89f);
            float pitch = Math.Clamp(Atan2(-target.Y,Sqrt(target.X*target.X + target.Z*target.Z)),-.66f,.93f);
            gaze = gaze.Lerp(new Vector3(azimuth,pitch,.045f*Wave(2.78)),focus);
        }
        gaze = gaze.Lerp(new Vector3(.53f*_restSide,.22f,.046f), rest);
        gaze = gaze.Lerp(new Vector3(1.92f*_restSide,.37f,.195f*_restSide), balance);
        gaze = gaze.Lerp(new Vector3(_preenSide*((pose.Zone<2?2.19f:1.78f)+.078f*pecks),(pose.Zone<2?.46f:.72f)+.11f*pecks,
            .292f*_preenSide), preen);
        gaze = gaze.Lerp(new Vector3(0,.13f+.023f*pulse,0),fly);
        gaze = gaze.Lerp(new Vector3(0,-.086f,0),ladder.Blend);
        gaze = gaze.Lerp(new Vector3(0,-.29f,0),pose.Swallow);
        gaze = gaze.Lerp(new Vector3(.24f*pose.AttendPeer,1.03f,.18f*pose.AttendPeer),bow);
        gaze = gaze.Lerp(new Vector3(ik.yaw,ik.head,0),reach);
        Basis head = Aim(gaze.X,gaze.Y,gaze.Z);
        _head.Transform = new Transform3D((chest*sleeve).Inverse()*head, _toHead);
        _skin?.Lift(insulating);
        _skin?.SetAge(pose.Juvenile,_peach);
        _skin?.Bend(chest.Transposed()*head, neckSpan-_toHead);
        _bill.Basis = Pitch(upper);
        _jaw.Basis = Pitch(-.115f + opening*.478f);
        if (_crest != null) _crest.Basis = Pitch(-.042f + .42f*alert - .31f*rest - .19f*preen - .32f*fly
                             - .19f*reach + .025f*Wave(3.17) + .023f*drift);
        _blink.Set(Mix(Blink(t), 1f, Unit(rest*.99f)));
        Crown=headCenter+new Vector3(.226f*pose.AttendPeer,.138f,-.091f)*_size;
        BeakTip = _body.Transform * (_neck.Transform * (_head.Transform * hook));

        float open = Pulse(.021f,.138f,.855f,.98f,f)*(pose.Hop?.38f:1f);
        float spread = open*(1f-.132f*recovery);
        float airing=pose.CoolingWings*relaxed*(1-open);
        float wingbeat = open * (1.07f*pulse + .16f)+airing*(.166f+.012f*breathing)+.031f*insulating;
        spread+=.11f*airing;
        _spreadN.Set(spread); _spreadP.Set(spread);
        _wingN.Basis = Roll(-wingbeat + (1f-spread)*preen*Max(0f,-_preenSide)*.185f);
        _wingP.Basis = Roll( wingbeat - (1f-spread)*preen*Max(0f, _preenSide)*.185f);
        _fan.Set(Unit(.32f*fly+.66f*brace+.085f*stride+.068f*alert));
        float tail = .196f*pose.Relieve -.025f*breathing + .019f*drift + .068f*shift + .12f*fly + .077f*brace - .24f*reach;
        if (ground>0f)
        {
            // Neutral tail drops below a cylindrical rod. Raise it enough to clear a flat table.
            float tailY = (_body.Transform * _tail.Position).Y;
            float floor = Atan2(-_tailSpan.Y,-_tailSpan.Z)+Asin(Math.Clamp(
                (.068f*_size-tailY)/_tailSpan.Length(),-1f,1f));
            float bodyAngle = Atan2(-chest.Z.Y, chest.Y.Y);
            tail = Mix(tail,Max(tail,floor-bodyAngle),ground);
        }
        _tail.Basis = Aim(.03f*drift - .058f*shift,tail,.034f*shift);

        PercherFeet.Support Support(float side)
        {
            if (ladder.Blend > 0) return ladder.Foot(side,_footSpan);
            bool ahead = side*pose.StepDistance > 0;
            float phase = ahead ? step*2f : step*2f-1f;
            float swing = Abs(pose.StepDistance) < .0001f ? 0f : Pulse(.04f,.25f,.74f,.95f,phase);
            float release = Max(swing, Pulse(.02f,.12f,.85f,.984f,f));
            float offset = pose.StepDistance*(Ease(.14f,.87f,phase)-step);
            Vector3 anchor = new(_footSpan*side + offset, .074f*swing*_size, .021f*swing*_size);
            anchor = anchor.Lerp(new Vector3(.149f*side,.214f,-.234f)*_size,tuck);
            float lift = _restSide == side ? snooze : 0f;
            anchor = anchor.Lerp(new Vector3(.049f*side,.324f,.037f)*_size,lift);
            return new PercherFeet.Support(anchor, Max(release,lift), Max(tuck,lift));
        }
        var n = Support(-1f); var p = Support(1f);
        FootN = n.Anchor; FootP = p.Anchor;
        GripN = (1f-n.Uncurl)*(1f-n.Tuck); GripP = (1f-p.Uncurl)*(1f-p.Tuck);
        _feet.Update(_body.Transform, n, p, pose.PerchRadius);
    }
}
