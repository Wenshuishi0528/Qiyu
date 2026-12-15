"""Read-only structural and geometric validation of the two runtime assets.
Run with Python 3.10+ or Blender's embedded Python. No external packages.
"""
from pathlib import Path
from struct import unpack_from, iter_unpack
import json, math
BASE=Path(__file__).resolve().parents[2]/'Desktop'/'Assets'
def check(path,love):
 raw=path.read_bytes()
 magic,version,n,j,chunk=unpack_from('<4sIII4s',raw)
 assert (magic,version,n,chunk)==(b'glTF',2,len(raw),b'JSON')
 data=json.loads(raw[20:20+j])
 assert unpack_from('<4s',raw,24+j)[0]==b'BIN\0'
 binary=memoryview(raw)[28+j:]
 def read(a):
  acc=data['accessors'][a]
  view=data['bufferViews'][acc['bufferView']]
  offset=acc.get('byteOffset',0)+view.get('byteOffset',0)
  fmt={5121:'B',5123:'H',5125:'I',5126:'f'}[acc['componentType']]
  count={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[acc['type']]
  stride=count*{'B':1,'H':2,'I':4,'f':4}[fmt]
  assert view.get('byteStride',stride)==stride
  rows=list(iter_unpack('<'+fmt*count,binary[offset:offset+stride*acc['count']]))
  assert len(rows)==acc['count']
  return rows
 nodes=data['nodes'];by={x['name']:x for x in nodes}
 assert len(nodes)==len(by) and ('Crest' in by)==(not love)
 parents={nodes[i]['name']:node['name'] for node in nodes for i in node.get('children',[])}
 for name in ('WingP','WingN','Plumage','Tail','Neck','LegP'):assert parents[name]=='Body'
 for name in ('Bill','Jaw','Gaze','Lids'):assert parents[name]=='Head'
 assert parents['Head']=='Neck' and parents['BeakTip']=='Bill' and parents['TailTip']=='Tail'
 def plus(u,v):return tuple(a+b for a,b in zip(u,v))
 def absolute(name):
  p=tuple(by[name].get('translation',[0,0,0]))
  return plus(p,absolute(parents[name])) if name in parents else p
 for obj in nodes:
  assert 'matrix' not in obj and obj.get('rotation',[0,0,0,1])==[0,0,0,1]
  assert obj.get('scale',[1,1,1])==[1,1,1]
 assert all('bufferView' in t for t in data['images'])
 assert len(data['images'])>=2 and not data.get('animations')
 triangles=0
 for mesh in data['meshes']:
  for primitive in mesh['primitives']:
   attr=primitive['attributes'];indices=data['accessors'][primitive['indices']]
   n=data['accessors'][attr['POSITION']]['count']
   assert indices['count']%3==0 and max(read(primitive['indices']))[0]<n
   triangles+=indices['count']//3
   assert {'POSITION','NORMAL','TEXCOORD_0','COLOR_0'}<=attr.keys()
   for slot in list(attr.values())+[a for t in primitive.get('targets',[]) for a in t.values()]:
    assert data['accessors'][slot]['count']==n
    if data['accessors'][slot]['componentType']==5126:
     assert all(math.isfinite(x) for row in read(slot) for x in row)
 def mesh(name):return data['meshes'][by[name]['mesh']]
 for name,key in [('WingP','Spread'),('WingN','Spread'),('Lids','Blink'),('Tail','Fan')]:
  m=mesh(name);assert m['extras']['targetNames']==[key] and m['weights']==[0]
  p=m['primitives'][0]
  pos=[plus(v,absolute(name)) for v in read(p['attributes']['POSITION'])]
  opened=[plus(v,d) for v,d in zip(pos,read(p['targets'][0]['POSITION']))]
  wide=lambda rows:max(abs(p[0]) for p in rows)
  if name=='Tail':assert wide(opened)>1.5*wide(pos)
  if name.startswith('Wing'):
   assert wide(opened)>3*wide(pos)
   assert abs(wide(opened)-(1.29 if love else 2.04))<.12
  if name=='Lids':assert max(math.dist(x,y) for x,y in zip(pos,opened))>.01
 p=mesh('Plumage')['primitives'][0];attr=p['attributes']
 assert 'baseColorTexture' in data['materials'][p['material']]['pbrMetallicRoughness']
 error=0.;neck_vertices=0
 low,high,z0=(.496,.766,.225) if love else (.815,1.225,.36)
 for v,(w,inverse) in zip(read(attr['POSITION']),read(attr['TEXCOORD_1'])):
  x,y,z=plus(v,absolute('Plumage'))
  t=max(0,min(1,(y+.258*(z-z0)-low)/(high-low)))
  error=max(error,abs(1-t-inverse),abs(t*t*(3-2*t)-w))
  if 0<w<1:neck_vertices+=1
 assert error<.00001 and neck_vertices>100
 length=math.dist(absolute('BeakTip'),absolute('TailTip'))
 print(f'PASS {path.name} | {triangles:,} triangles | {len(raw):,} bytes | beak to tail in rest pose {length*10:.2f} cm | {neck_vertices:,} weighted neck vertices | max error {error:.1e}')
for file,love in [('Bird.glb',False),('Lovebird.glb',True)]:check(BASE/file,love)

