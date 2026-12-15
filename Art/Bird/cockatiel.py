"""Qiyu / shared mesh and material routines for the two parrot species.
blender --background --factory-startup --python-exit-code 1 --python make.py
All positions in decimetres, +Y up, +Z forward. No imported art or network.
"""
import bpy, sys, math, os, random
from math import sin, cos, pi, sqrt, exp
from mathutils import Vector as V
import numpy as np
from pathlib import Path
P=Path(__file__).parent.resolve()
ASSET=P.parents[1]/'Desktop'/'Assets'
ASSET.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
rnd=random.Random(15023)
rng=np.random.default_rng(15023)
tau=2*pi
X=V((1,0,0));Y=V((0,1,0));Z=V((0,0,1))
def xyz(p):
 x,y,z=p;return (x,-z,y)
def rgb(h):return V(tuple((int(h[i:i+2],16)/255)**2.2 for i in (0,2,4)))
def smooth(a): a=max(0,min(1,a));return a*a*(3-2*a)
def bez(ps,t):
 ps=list(map(V,ps))
 while len(ps)>1:ps=[a.lerp(b,t) for a,b in zip(ps,ps[1:])]
 return ps[0]
def spline(p,t):
 n=len(p);t=max(0,min(n-1-1e-7,t));i=int(t);u=t-i
 a,b,c,d=(V(p[max(0,min(n-1,j))]) for j in (i-1,i,i+1,i+2))
 return .5*((2*b)+(c-a)*u+(2*a-5*b+4*c-d)*u*u+(3*(b-c)+d-a)*u*u*u)
def tex(name,data):
 h,w,_=data.shape
 im=bpy.data.images.new(name,w,h,alpha=False)
 rgba=np.empty((h,w,4),np.float32);rgba[:,:,:3]=np.clip(data/255,0,1);rgba[:,:,3]=1
 im.pixels.foreach_set(rgba.ravel());im.update();im.pack()
 return im
def mat(name,rough=.78,image=None,vertex=True,double=False):
 m=bpy.data.materials.new(name);m.use_backface_culling=not double
 nt=m.node_tree;sh=nt.nodes.get('Principled BSDF');sh.inputs['Roughness'].default_value=rough
 sh.inputs['Specular IOR Level'].default_value=.30 if rough>.5 else .45
 socket=None
 if vertex:
  v=nt.nodes.new('ShaderNodeVertexColor');v.layer_name='Tint';v.location=(-640,300)
  socket=v.outputs['Color']
 if image:
  t=nt.nodes.new('ShaderNodeTexImage');t.image=image;t.location=(-680,-30)
  if socket:
   mix=nt.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1
   mix.location=(-335,235);nt.links.new(socket,mix.inputs[1]);nt.links.new(t.outputs[0],mix.inputs[2]);socket=mix.outputs[0]
  else:socket=t.outputs[0]
 nt.links.new(socket,sh.inputs['Base Color']);return m
def wave(u,v,w,h):
 a=rng.normal(size=(h+1,w)).astype('f')
 x=u*w;y=np.clip(v*h,0,h-.0001);i=np.floor(x).astype(int);j=np.floor(y).astype(int);dx=x-i;dy=y-j
 dx=dx*dx*(3-2*dx);dy=dy*dy*(3-2*dy)
 i%=w;I=(i+1)%w
 return ((1-dx)*a[j,i]+dx*a[j,I])*(1-dy)+((1-dx)*a[j+1,i]+dx*a[j+1,I])*dy
def flecks(u,v,q):
 # Staggered short tracts of overlapping contour feathers, irregular cream edge.
 # The leading/downstream sides of the same edge have opposite luminance.
 a=wave(u,v,19,10)
 flow=q+.013*wave(u,v,23,15)
 h=v*16+.091*a+.082*wave(u,v,37,15)+.014*wave(q,v,149,72)
 ramp=flow*37+1.61*np.floor(h)
 d=np.abs(ramp%1-.5)*2
 arc=h%1-.47*d*d-.155
 tip=np.exp(-(arc+.014)**2*151)-.77*np.exp(-(arc+.132)**2*61)
 barb=.53*np.exp(-(d-.121)**2*76)-.42*np.exp(-d*d*217)
 return (tip*8.9+barb*5.4+2*wave(flow,h%1,60,4))*np.clip(.86+.22*a,.50,1.3)
def noise(n=1024,ht=768,head=False):
 v,u=np.mgrid[0:ht,0:n].astype('f');u/=n;v/=ht
 # angle zero is midline front, forward growing plumage swept sideways on cheeks
 a=np.abs((u-.5)*tau)
 def step(t):
  t=np.clip(t,0,1);return t*t*(3-2*t)
 def mix(c,b,t):return c+(np.array(b,dtype='f')-c)*t[:,:,None]
 low=wave(u,v,20,7)
 drift=.004*wave(u,v,26,12)+.006*low
 # angled flow around the ear coverts
 q=u+drift+(.069 if head else .015)*np.sin((u-.5)*tau)*np.sin((v-.47)*3)
 f1=wave(q,v,n//2,25);f2=wave(q,v,n//4,12)
 y=(v+.008*low+.003*f1)
 t=y*(15 if head else 12)
 r=q*(34 if head else 25)+.5*np.floor(t)
 tip=(t%1)-.43*(np.abs(r%1-.5)*2)**2
 shade=(np.exp(-tip**2*120)-np.exp(-(tip+.115)**2*62))*7
 grain=(6.2*f1+5.6*f2+3.5*low+shade+2.6*rng.normal(size=u.shape))
 if head:
  gold=step((2.227-a)*1.27+(v-.38)*.42+drift*9+.058*f2)
  gold*=step((v-.07)*5.45+.08*f2+.062*low)
  c=mix(np.array([116,114,111],'f'),[254,236,152],gold)
  c=mix(c,[254,229,100],step((v-.37)*2.3)*gold)
  c=mix(c,[255,201,45],step((v-.65)*1.9)*step(1.7-a))
  # cheek centred behind and below eye
  dist=(((a-1.55)/.354)**2+((v-.419)/.123)**2)**.5
  d=dist+.028*f1+.042*f2+.033*low
  c=mix(c,[255,144,25],step((1.14-d)*2.4))
  c=mix(c,[247,105,5],step((.99-d)*2.5))
  c=mix(c,[254,111,6],step((.96-d)*1.3)*(1-step((v-.29)*2)))
  lore=step(1.16-((a-.478)/.543)**2-((v-.511)/.039)**2+.134*f2)
  c=mix(c,[122,108,73],lore*.44)
  grain*=np.clip(1.1-.44*gold,.45,1)
 else:
  mid=np.array([111,106,104],'f')
  c=mix(mid,[137,132,128],step(np.cos((u-.5)*tau)*.72+.5))
  c=mix(c,[81,79,79],(1-step((v-.09)*2.5))*.75)
  grain=grain*.77+flecks(u,v,q)
 return c+grain[:,:,None]
def feather():
 v,u=np.mgrid[0:512,0:192].astype('f');u/=191;v/=511;d=np.abs(2*u-1)
 t=v-.17*d**.85*(1-.53*v)+.0015*wave(u,v,5,16)
 g=6*wave(u,t,6,198)+4.1*wave(u,t,6,83)+5*wave(u,t,7,33)
 val=(227+g)+15*d**2+29*np.exp(-d*d*590)-21*np.exp(-(d-.07)**2*180)-16*(1-v)**3+14*v**9
 return np.repeat(val[:,:,None],3,2)
vane=mat('Vanes',.81,tex('Barbs',feather()),True,True)
skin=mat('Keratin',.56);eye=mat('Cornea',.125);derm=mat('Orbital',.83)
class Group:
 def __init__(self,name,origin,parent=None,obj=None):
  self.o=V(origin);self.name=name;self.obj=obj or bpy.data.objects.new(name,None)
  bpy.context.collection.objects.link(self.obj)
  if parent:self.obj.parent=parent.obj
  self.obj.location=xyz(self.o-(parent.o if parent else V()))
class Mesh:
 def __init__(self,name,o,parent,morph=''):
  self.o=V(o);self.name=name;self.parent=parent;self.v=[];self.f=[];self.end=[];self.cs=[];self.uv=[];self.ms=[];self.slot=[];self.morph=morph
 def put(self,p,c=(1,1,1),uv=(0,0),end=None):
  if hasattr(self,'wingscale'):
   p=p*self.wingscale
   if end!=None:end=end*self.wingscale
  if hasattr(self,'zoom'):
   pivot,f=self.zoom;p=pivot.lerp(p,f)
   if end!=None:end=pivot.lerp(end,f)
  self.v.append(xyz(p-self.o));self.cs.append((*c,1));self.uv.append(uv)
  if self.morph:self.end.append(xyz((p if end is None else end)-self.o))
 def grid(self,nu,nv,func,m,reverse=False,join=False):
  if m not in self.ms:self.ms.append(m)
  idx=self.ms.index(m);off=len(self.v);w=nu+int(not join)
  for j in range(nv+1):
   for i in range(w):
    self.put(*func(i/nu,j/nv))
    if j and (i or join):
     a=off+w*j+i;b=a-1 if i else a+w-1
     q=(b-w,a-w,a,b)
     self.f.append(q[::-1] if reverse else q);self.slot.append(idx)
 def finish(self):
  me=bpy.data.meshes.new(self.name);me.from_pydata(self.v,[],self.f)
  for m in self.ms:me.materials.append(m)
  me.polygons.foreach_set('material_index',np.asarray(self.slot,'i'))
  me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),bool))
  uv=me.uv_layers.new(name="VaneUV")
  ix=np.empty(len(me.loops),'i');me.loops.foreach_get('vertex_index',ix)
  uv.data.foreach_set('uv',np.asarray(self.uv,'f')[ix].ravel())
  if self.name=='Plumage':
   dv=me.uv_layers.new(name='NeckWeights')
   pos=np.asarray(self.v,'f')
   y=pos[:,2]+self.o.y;z=-pos[:,1]+self.o.z
   t=np.clip((y+neck_factor*(z-neck_z)-neck_lo)/(neck_hi-neck_lo),0,1)
   w=t*t*(3-2*t)
   dv.data.foreach_set('uv',np.column_stack([w,t])[ix].astype('f').ravel())
   me.uv_layers.active_index=0;me.uv_layers[0].active_render=True
  col=me.color_attributes.new('Tint','FLOAT_COLOR','POINT')
  col.data.foreach_set('color',np.asarray(self.cs,'f').ravel())
  me.update();obj=bpy.data.objects.new(self.name,me);g=Group(self.name,self.o,self.parent,obj)
  if self.morph:
   obj.shape_key_add(name='Basis');k=obj.shape_key_add(name=self.morph);k.value=0.0;k.data.foreach_set('co',np.asarray(self.end,'f').ravel())
  return g
