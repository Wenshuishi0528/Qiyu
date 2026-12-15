using Godot;
using static System.MathF;

namespace Qiyu.Motion;

/// <summary>
/// The head, throat, nape and breast share one uninterrupted surface. UV2.x stores
/// attachment to the skull and UV2.y the ramp coordinate. Eye, bill and crest pivots
/// follow the full rigid head transform. Intermediate rows follow a fraction of its
/// angular excursion, preserving the rounded cross-section even on large head turns.
/// </summary>
internal sealed class PlumageSkin
{
    private readonly ShaderMaterial _material;
    private readonly StringName _turn = "head_turn", _delta = "head_delta";

    public PlumageSkin(MeshInstance3D surface, Vector3 center, Vector3 ramp)
    {
        var baseCoat = (BaseMaterial3D)surface.GetActiveMaterial(0);
        _material = new ShaderMaterial
        {
            Shader = new Shader { Code = Spatial },
            ResourceName = "Continuous head and mantle"
        };
        _material.SetShaderParameter("plumes",baseCoat.AlbedoTexture);
        _material.SetShaderParameter("feather_roughness",baseCoat.Roughness);
        _material.SetShaderParameter("head_center",center);
        _material.SetShaderParameter("ramp",ramp);
        surface.SetSurfaceOverrideMaterial(0,_material);
        surface.ExtraCullMargin = .5f;
    }

    private float _lift=-1;
    public void Lift(float amount)
    {
        if(Abs(_lift-amount)<.0015f)return;
        _lift=amount;_material.SetShaderParameter("feather_lift",amount);
    }
    private float _age=-1,_shade=-1;
    private Shader? _natural,_bands;
    public void DrawStyle(bool enabled,string light)
    {
        _natural??=_material.Shader;
        _bands??=new Shader{Code=Spatial.Replace("texture(plumes, UV)","textureLod(plumes, UV, 3.6)")
            .Replace("ROUGHNESS = feather_roughness;","ALBEDO = clamp(mix(vec3(dot(ALBEDO,vec3(.299,.587,.114))),ALBEDO,1.47)*1.24,vec3(.005),vec3(1.0)); ROUGHNESS=0.85;")+"\n"+light};
        _material.Shader=enabled?_bands:_natural;
    }
    public void Tint(float amount)
    {
        if(Abs(_shade-amount)<.001f)return;
        _shade=amount;_material.SetShaderParameter("individual",amount);
    }
    public void SetAge(float young,bool peach)
    {
        if(Abs(_age-young)<.002f)return;
        _age=young;
        _material.SetShaderParameter("young",young);
        _material.SetShaderParameter("peach",peach);
    }
    public void Bend(Basis relative, Vector3 shift)
    {
        var rotation = new Quaternion(relative).Normalized();
        if (rotation.W < 0) rotation = -rotation;
        var direction = new Vector3(rotation.X, rotation.Y, rotation.Z);
        float s = direction.Length();
        var axis = s > .000001f ? direction/s : Vector3.Up;
        _material.SetShaderParameter(_turn, new Vector4(axis.X, axis.Y, axis.Z, 2f * Atan2(s,rotation.W)));
        _material.SetShaderParameter(_delta,shift);
    }

    private const string Spatial = """
        shader_type spatial;
        render_mode diffuse_burley, specular_schlick_ggx, cull_back;

        uniform sampler2D plumes : source_color, filter_linear_mipmap_anisotropic;
        uniform float feather_lift = 0.;
        uniform float individual = 0.;
        uniform float young = 0.0;
        uniform bool peach = false;
        uniform float feather_roughness = 0.82;
        uniform vec3 head_center;
        uniform vec3 ramp;
        uniform vec4 head_turn = vec4(0., 1., 0., 0.);
        uniform vec3 head_delta;

        vec3 rotate_arc(vec3 p, vec3 axis, vec2 sc) {
            vec3 tangent = cross(axis, p);
            return p + sc.x * tangent + sc.y * cross(axis, tangent);
        }

        void vertex() {
            float w = clamp(UV2.x, 0., 1.);
            float t = clamp(UV2.y, 0., 1.);
            float theta = head_turn.w * w;
            vec2 sc = vec2(sin(theta), 1. - cos(theta));
            vec3 axis = head_turn.xyz;
            // Erect the mantle and breast while preserving the skull, face and bill contacts.
            float fluff = feather_lift * (peach ? .028 : .046) * (1. - smoothstep(.08,.88,w));
            VERTEX += NORMAL * fluff;
            vec3 r = rotate_arc(VERTEX - head_center, axis, sc);
            VERTEX = head_center + r + w * head_delta;

            // Inverse-transpose of the bend Jacobian. Rotating normals alone would cause
            // a painted-looking band where chin and mantle move at different velocities.
            vec3 n = rotate_arc(NORMAL, axis, sc);
            vec3 gradient = rotate_arc(ramp, axis, sc) * (6. * t * (1. - t));
            vec3 velocity = head_turn.w * cross(axis, r) + head_delta;
            float determinant = max(.13, 1. + dot(gradient, velocity));
            NORMAL = normalize(n * determinant - gradient * dot(n, velocity));
        }

        void fragment() {
            vec3 feathers = texture(plumes, UV).rgb;
            float mask = smoothstep(.07,.45,feathers.r-feathers.b);
            vec3 young_color=peach ? mix(feathers,vec3(.31,.37,.08),.36*mask)
                                   : mix(feathers,vec3(.17,.153,.14),.70*mask);
            ALBEDO=mix(feathers,young_color,young)*mix(vec3(1.),vec3(.83,.93,1.10),individual);
            ROUGHNESS = feather_roughness;
            SPECULAR = 0.25;
        }
        """;
}
