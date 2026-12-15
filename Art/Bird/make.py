# Rebuild with Blender 5.3. Standard library + bundled NumPy only.
from pathlib import Path
import sys,os
P=Path(__file__).parent.resolve()
species=os.environ.get('BIRD_SPECIES','cockatiel')
if species not in ('cockatiel','lovebird'):raise ValueError('Use BIRD_SPECIES=cockatiel or lovebird')
love=species=='lovebird'
prefix='rose_' if love else 'grey_'
filename='Lovebird.glb' if love else 'Bird.glb'
scripts=['cockatiel','down',prefix+'body','features','plumes',prefix+'flight','wings']
for s in scripts:
 p=P/(s+'.py')
 exec(compile(p.read_text('utf8'),str(p),'exec'))
print('Objects',len(bpy.data.objects),'Polygons',sum(len(x.polygons) for x in bpy.data.meshes))
if os.environ.get('WRITE_GLB','1')=='1':
 out=P/filename
 bpy.ops.export_scene.gltf(filepath=str(out),export_format='GLB',export_yup=True,export_animations=False,export_apply=False,export_texcoords=True,export_normals=True,export_vertex_color='ACTIVE',export_tangents=False,export_extras=False,export_image_format='AUTO')
 os.replace(out,ASSET/filename)
if os.environ.get('BIRD_RENDER','') or os.environ.get('WRITE_GLB','1') in ('1','blend'):
 p=P/'preview.py'
 exec(compile(p.read_text('utf8'),str(p),'exec'))

