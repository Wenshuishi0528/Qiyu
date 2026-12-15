using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;
using Arr = Godot.Collections.Array;

namespace Qiyu.Motion;

/// <summary>Procedural zygodactyl foot. Coordinates in dm. The branch is tangent to Y=0 along X.
/// Contact anchors are in the branch frame, independent of torso animation and breath.</summary>
internal sealed class PercherFeet
{
    internal readonly record struct Support(Vector3 Anchor, float Uncurl, float Tuck,
        float SurfaceRadius=0f, float Pitch=0f);
    private readonly Leg[] _legs;
    private readonly StandardMaterial3D _skin = new()
    {
        ResourceName = "Parrot feet, scutes and down",
        Roughness = 0.72f, VertexColorUseAsAlbedo = true,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };
    private readonly Dictionary<int,Mesh> _contactMeshes = new();
    private readonly float _scale;
    private readonly Vector3 _hipP;
    private readonly bool _peach;
    private sealed record Leg(MeshInstance3D Thigh, MeshInstance3D Tarsus, MeshInstance3D Foot)
    {
        internal float Radius = .12f;
    }
    internal PercherFeet(Node3D root, Vector3 hipP, bool peach)
    {
        _hipP = hipP; _peach = peach;
        _scale = peach ? .657f : 1f;
        MeshInstance3D Part(string name, Mesh m)
        {
            var node = new MeshInstance3D {Name = name, Mesh = m, MaterialOverride = _skin};
            root.AddChild(node); return node;
        }
        Mesh fem = FeatheredShin(), tar = ScaledTarsus();
        Leg Make(int s, string tag) => new(Part("Thigh" + tag, fem), Part("Hock" + tag, tar),
            Part("Toes" + tag, Sole(s,.12f)));
        _legs = new[] {Make(-1, "N"), Make(1, "P")};
    }
    internal void Update(Transform3D body, Support n, Support p, float branchRadius)
    {
        LegPose(_legs[0], body, -1f, n, branchRadius);
        LegPose(_legs[1], body,  1f, p, branchRadius);
    }
    private Mesh Sole(int sign, float radius)
    {
        int key = sign*(int)Round(radius*10000);
        if (!_contactMeshes.TryGetValue(key,out var result))
        {
            // Growth changes the apparent perch radius slightly over the animal's life.
            if (_contactMeshes.Count >= 12) _contactMeshes.Clear();
            _contactMeshes[key] = result = Foot(sign,radius/_scale);
        }
        return result;
    }
    private Transform3D Between(Vector3 from, Vector3 to)
    {
        Vector3 y = to - from;
        Vector3 z = Vector3.Right.Cross(y).Normalized();
        Vector3 x = y.Cross(z).Normalized();
        return new Transform3D(new Basis(x*_scale, y, z*_scale), from);
    }

    private void LegPose(Leg l, Transform3D body, float side, Support s, float radius)
    {
        if (s.SurfaceRadius > 0f) radius = s.SurfaceRadius;
        if (radius > .04f && Abs(radius-l.Radius)>.0001f)
        {
            l.Foot.Mesh = Sole((int)side,radius);
            l.Radius = radius;
        }
        Vector3 hip = body * new Vector3(side * _hipP.X,_hipP.Y,_hipP.Z);
        var turn = new Basis(Vector3.Right, .58f * s.Tuck + s.Pitch).Scaled(Vector3.One * _scale);
        Vector3 toe = s.Anchor + new Vector3(0,Cos(s.Pitch)-1f,Sin(s.Pitch))*radius;
        var ankle = toe + turn * new Vector3(0f, .038f, -.009f);

        // Intertarsal joint points caudally. Solve the two visible limb segments in the
        // local sagittal plane. Feathered proximal section contains the concealed knee.
        var axis = hip - ankle;
        float d = Max(axis.Length(), .0001f);
        axis /= d;
        float prox = .250f*_scale, dist = .169f*_scale;
        var caudal = new Vector3(.13f * side, 0f, -1f);
        caudal = (caudal - caudal.Dot(axis) * axis).Normalized();
        float along = Math.Clamp((dist * dist - prox * prox + d * d) / (2f * d), .038f*_scale, dist);
        var joint = ankle + axis*along + caudal * Sqrt(Max(.000001f, dist*dist - along*along));
        var cuff = Between(joint, hip);
        float fold = 1f-.49f*s.Tuck;
        cuff.Basis.X *= fold; cuff.Basis.Z *= fold;
        l.Thigh.Transform = cuff;
        l.Tarsus.Transform = Between(ankle, joint);
        l.Foot.Transform = new Transform3D(turn, toe);
        l.Foot.SetBlendShapeValue(0, radius > .04f ? (1f - s.Uncurl) * (1f - s.Tuck) : 0f);
        l.Foot.SetBlendShapeValue(1, s.Tuck);
    }

    private static Color Linear(string hex) => Color.FromHtml(hex).SrgbToLinear();
    private static Color Shade(Color c, float amount) => new(c.R*amount,c.G*amount,c.B*amount);
    private readonly record struct Ring(Vector3 Center, float R, Color Shade, float Depth=1f);
    /// Rings of tubes with explicit normals and scute coloration. Identical vertex
    /// order in all three foot states permits curling individual toes onto the rod.
    private sealed class Builder
    {
        private readonly List<Vector3> _vertices = new(), _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _triangles = new();
        public void Tube(int rings, int sides, Func<int,Ring> at)
        {
            int start = _vertices.Count;
            var sections = new Ring[rings];
            for(int j=0;j<rings;j++) sections[j]=at(j);
            for(int j=0;j<rings;j++)
            {
                var curr=sections[j]; var last=sections[Math.Max(0,j-1)]; var next=sections[Math.Min(j+1,rings-1)];
                Vector3 forward = next.Center - last.Center;
                float slope=(next.R-last.R)/Max(.000001f,forward.Length());
                forward=forward.Normalized();
                var right=(Vector3.Right - forward.X*forward).Normalized();
                var cross = right.Cross(forward);
                for(int a=0;a<sides;a++)
                {
                    float angle = Tau*a/sides;
                    var ray=right*Cos(angle) + cross*Sin(angle)*curr.Depth;
                    _vertices.Add(curr.Center+ray*curr.R);
                    _normals.Add((ray.Normalized()-forward*slope).Normalized());
                    _colors.Add(Shade(curr.Shade,.97f+.055f*Sin(3f*angle+.15f*j)));
                    if(j==0) continue;
                    int i = start + (j-1)*sides, ia=i+a, ib=i+(a+1)%sides;
                    _triangles.Add(ia);_triangles.Add(ib);_triangles.Add(ia+sides);
                    _triangles.Add(ib);_triangles.Add(ib+sides);_triangles.Add(ia+sides);
                }
            }
        }
        private Arr Arrays(bool full)
        {
            var arr = new Arr();arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex]=_vertices.ToArray();
            arr[(int)Mesh.ArrayType.Normal]=_normals.ToArray();
            if(full) {
                arr[(int)Mesh.ArrayType.Color]=_colors.ToArray();
                arr[(int)Mesh.ArrayType.Index]=_triangles.ToArray();
            }
            return arr;
        }
        internal ArrayMesh MeshData(Builder? gripping=null, Builder? relaxed=null)
        {
            var data=new ArrayMesh();
            var targets = new Godot.Collections.Array<Arr>();
            if(gripping!=null && relaxed!=null){
                data.BlendShapeMode=Mesh.BlendShapeMode.Normalized;
                data.AddBlendShape("Grip"); data.AddBlendShape("Tuck");
                targets.Add(gripping.Arrays(false));targets.Add(relaxed.Arrays(false));
            }
            data.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,Arrays(true),targets);
            return data;
        }
    }

    private Mesh ScaledTarsus()
    {
        var b=new Builder();
        var skin=Linear(_peach?"827f83":"8c7a79");var heel=Linear(_peach?"6b676a":"796c6c");
        b.Tube(54,14,i=>{
            float t=i/53f;
            float radius=.0235f+.0085f*Pow(2*t-1f,2);
            float ridge=i%4==0 ? .949f : 1f;
            float cap=i is 0 or 53 ? .05f:1f;
            return new(new Vector3(0f,t*1.19f-.09f,.008f*Sin(t*PI)), radius*ridge*cap,
                Shade(skin.Lerp(heel, t),i%4==0?.78f:1f));
        });
        return b.MeshData();
    }
    private Mesh FeatheredShin()
    {
        var b=new Builder();
        var belly=Linear(_peach?"67942b":"858587");var above=Linear(_peach?"7d9b39":"747478");
        float Radius(float y) => .111f*Pow(Max(0f,Sin((y+.156f)/1.626f*PI)),.515f);
        b.Tube(26,28,i=>{
            float t=i/25f, y=t*1.626f-.156f;
            return new(new(.0f,y,0f),Radius(y),above.Lerp(belly,t),1.16f);
        });
        // Staggered short contour feathers soften the transition to the exposed tarsus.
        for(int k=0;k<37;k++)
        {
            float angle = k*Tau/37;
            b.Tube(9,6,i=>{
                float t=i/8f;
                float f= -.069f+(.436f+.312f*Sin(3.05f*k)+.192f)*t+.08f*Sin(8.32f*k);
                float r=Radius(f) - .0009f;
                float phi=angle+.107f*t+.04f*Sin(9.5f*k);
                return new(new Vector3(Cos(phi)*r, f, Sin(phi)*r*1.16f),
                    (.004f+.0025f*Cos(k*2.3f))*Pow(Max(0f,Sin(t*PI)),.87f),
                    Shade(above.Lerp(belly,t), 1f+.075f*Cos(k*4.1f)));
            });
        }
        return b.MeshData();
    }

    private Mesh Foot(int sign, float radius)
    {
        var baseSkin=Linear(_peach?"827f83":"907d7a");var joint=Linear(_peach?"928d91":"a59188");
        var darkClaw=Linear("483e39");var claw=Linear("746459");
        Builder Make(int pose)
        {
            var b=new Builder();
            b.Tube(14,16,i=>{
                float t=i/13f;
                return new(new(0f,.002f+t*.063f,-.008f),.038f*Sqrt(Max(0f,1f-Pow(2*t-1,2))),baseSkin,1.15f);
            });
            // II & III forward, I & IV back, all four wrap independently on contact.
            Toe( 1,-.052f,.150f,.019f,3);
            Toe( 1, .060f,.203f,.022f,4);
            Toe(-1,-.050f,.117f,.021f,2);
            Toe(-1, .061f,.169f,.020f,4);
            return b;
            void Toe(int front, float spread, float length, float thick, int joints)
            {
                Vector3 Point(float t, float nail, float r)
                {
                    float lateral=sign*spread*(.27f+.73f*t);
                    float s=.014f+length*t;
                    const float nailLength=.062f;
                    float arc=s+nail*nailLength;
                    if(pose==1)
                    {
                        // On a thin rung the distal pads relax before a claw can wrap
                        // behind the shaft. This allows a clear tangential release.
                        float angle=arc/Max(.115f,radius+.013f);
                        float rr=radius+r+.005f*(1f-t)+.005f*Sin(nail*PI);
                        return new(lateral, rr*Cos(angle)-radius, front*rr*Sin(angle));
                    }
                    if(pose==2)
                    {
                        float angle=arc/.081f;
                        return new(lateral*(1f-(front>0?.05f:.54f)*t),.086f*Cos(angle)-.059f,
                            front*.086f*Sin(angle));
                    }
                    return new(lateral, r+.004f*(1f-t)+.006f*Sin(nail*PI),front*arc);
                }
                int steps=joints*12;
                b.Tube(steps+1,11,i=>{
                    float t=i/(float)steps;
                    float swell=Pow(.5f+.5f*Cos(joints*Tau*t),2f);
                    float scute=i%3==1?.945f:1f;
                    float r=thick*(1f-.30f*t+.098f*swell)*scute;
                    return new(Point(t,0f,r),r,Shade(baseSkin.Lerp(joint,swell*.5f),i%3==1?.74f:1.06f));
                });
                b.Tube(13,10,i=>{
                    float t=i/12f;
                    float r=thick*.73f*(1f-Pow(t,1.25f));
                    return new(Point(1f,t,r),r,claw.Lerp(darkClaw,Sqrt(t)));
                });
            }
        }
        return Make(0).MeshData(Make(1),Make(2));
    }
}

