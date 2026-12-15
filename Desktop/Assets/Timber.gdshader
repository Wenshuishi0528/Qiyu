shader_type spatial;
uniform vec3 tone: source_color;
uniform bool branch;
varying vec3 p;
float hash(vec2 x) {
    vec3 a=fract(x.xyx*vec3(.1031,.11369,.13787));
    a+=dot(a,a.yzx+19.19);
    return fract((a.x+a.y)*a.z);
}
float field(vec2 v) {
    vec2 i=floor(v);
    vec2 f=fract(v);
    f*=f*(3.-2.*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
}
void vertex(){
    p=VERTEX;
}
void fragment(){
    vec2 u=branch ? vec2(UV.y*6.,UV.x) : vec2(p.x,p.z+p.y*.89);
    float b=field(u*vec2(.9,4.8));
    u.y+=.062*b+.015*field(u*vec2(2.,7.));
    float c=field(u*vec2(1.2,31.));
    float fine=field(u*vec2(6.,120.));
    float speck=field(u*vec2(49.,330.));
    float vein=field(u*vec2(3.,65.));
    float dark=smoothstep(.75,.93,vein)*smoothstep(.23,.75,fine);
    float grain=(b-.5)*.37+(c-.5)*.47+(fine-.5)*.32+(speck-.5)*.24-.31*dark;
    ALBEDO=tone*(1.+grain*(branch?1.22:.72));
    ROUGHNESS=clamp(.61-grain*.33,.27,.91);
    NORMAL_MAP=vec3(.5+(fine-.5)*.06,.5+grain*.26,1.);
    NORMAL_MAP_DEPTH=branch?.7:.29;
}
