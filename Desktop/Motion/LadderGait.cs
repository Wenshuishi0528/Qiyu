using Godot;
using System;
using static System.MathF;

namespace Qiyu.Motion;

/// <summary>
/// Kinematic approximation of a tripedal ascent. The animal faces the rungs, using
/// the bill as a third contact on steep grades. Descent is tail-first. This layer
/// draws the chosen movement and has no access to learning or item outcomes.
/// </summary>
internal readonly struct LadderGait
{
    private readonly int _count;
    private readonly Vector3 _delta;
    private readonly float _swingStart, _swingEnd, _phase, _swing, _swingSide, _rung, _fixedRung, _units;
    public readonly float Blend, Support, Shift, BillOpening, Contact;
    public readonly Vector3 BillTarget;

    private static float Ease(float lo, float hi, float t)
    {
        float u = Math.Clamp((t-lo)/(hi-lo),0f,1f);
        return u*u*(3f-2f*u);
    }

    // Both feet start and finish on the wider perches. On intermediate rungs the
    // bird takes alternating steps, hence the extra half-stride at either end.
    private static (int fixedRung, float phase, float swing, float root) Feet(float t, int count)
    {
        float age = (count+1) * Math.Clamp((t-.054f)/.892f,0f,1f);
        int fixedRung = Math.Min((int)Floor(age), count);
        float phase = age - fixedRung;
        float swing = Ease(.125f,.875f,phase);
        float start = Math.Max(0, fixedRung-1);
        float end = Math.Min(count, fixedRung+1);
        float root = .5f*(fixedRung + start + (end-start)*swing);
        return (fixedRung,phase,swing,root);
    }
    public static float Progress(float t, int count) => count<1 ? t : Feet(t,count).root/count;

    public LadderGait(RigPose pose)
    {
        if (pose.Rungs < 4 || pose.Climb <= 0f || pose.Climb >= 1f) return;
        _count = pose.Rungs;
        _delta = new Vector3(0, Abs(pose.RungDelta.Y), Abs(pose.RungDelta.Z));
        _units = _delta.Y/.16f; // Rod dimensions transformed into this individual's local dm.
        float t = pose.RungDelta.Y<0f ? 1f-pose.Climb : pose.Climb;
        (int fixedRung, _phase, _swing, _rung) = Feet(t,_count);
        _fixedRung = fixedRung;
        _swingStart = Math.Max(0,fixedRung-1);
        _swingEnd = Math.Min(_count,fixedRung+1);
        _swingSide = (fixedRung%2)==0 ? 1f : -1f;
        Blend = Ease(0f,.065f,t)*Ease(1f,.935f,t);
        Shift = -_swingSide*Sin(PI*_phase)*Blend;

        // The hook travels over a pair of rungs as the supporting feet alternate.
        // For a shallow bridge, keep the bill free. Incline threshold informed by
        // Young et al. 2022, doi:10.1098/rspb.2022.0245 (six rosy-faced lovebirds).
        float incline = Atan2(_delta.Y,_delta.Z);
        if (incline < PI*.25f) return;
        float pair = Max(0f, (fixedRung+_phase-.67f)*.5f);
        float lower = Min(_count, 4f+2f*Floor(pair));
        float advance = Min(2f,_count-lower);
        float transfer = advance > 0f ? Ease(.63f,.975f,pair-Floor(pair)) : 0f;
        float goal = lower + advance*transfer;
        // Lift the hook away from the plane before moving it to the next grip.
        float lift = Sin(PI*transfer);
        Vector3 normal = new Vector3(0,_delta.Z,-_delta.Y).Normalized();
        float radius = _units*(lower >= _count ? .085f :
            (lower+advance >= _count ? .06f+.025f*transfer : .06f));
        // Catch the near lip, then lift away before advancing over the next rung.
        const float overhang = -.037f;
        float drop = radius-Sqrt(radius*radius-overhang*overhang);
        // The curved outer horn is the actual contact when the head tips down.
        float shell = .0005f+.0068f*Ease(3.65f,2.48f,goal-_rung);
        BillTarget = _delta*Max(2.42f,goal-_rung) + new Vector3(0,-drop,overhang)
            + normal*(.101f*lift + shell);
        Support = Ease(.003f,.061f,t)*Ease(_count-1.44f,_count-2.54f,_rung);
        Contact = Support*(1f-lift);
        BillOpening = Support*(.205f+.53f*lift);
    }

    public PercherFeet.Support Foot(float side, float halfStance)
    {
        bool moving = _swingSide == side;
        float rung = moving ? _swingStart + (_swingEnd-_swingStart)*_swing : _fixedRung;
        float clear = moving ? Ease(.008f,.22f,_phase)*Ease(.992f,.78f,_phase) : 0f;
        Vector3 normal = new Vector3(0,_delta.Z,-_delta.Y).Normalized();
        var sole = Vector3.Right*(side*halfStance) + _delta*(rung-_rung) + normal*(.112f*clear*clear);
        // Foot rotates around the cylinder while the contact marker remains at its top.
        float turn = -Atan2(_delta.Y,_delta.Z)*Blend;
        float contactRung = moving ? (_swing<.5f ? _swingStart : _swingEnd) : _fixedRung;
        float radius = _units*(contactRung <= 0f ? .12f : contactRung >= _count ? .085f : .06f);
        return new PercherFeet.Support(sole,clear,.06f*clear,radius,turn);
    }
}
