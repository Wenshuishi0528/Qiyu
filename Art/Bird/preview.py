# Studio for the Blender file and diagnostics. Always run after the glTF export.
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=int(os.environ.get('BIRD_SAMPLES','6'))
scene.cycles.max_bounces=3
scene.cycles.use_denoising=True
scene.render.resolution_percentage=100
scene.render.resolution_x=scene.render.resolution_y=int(os.environ.get('BIRD_RES','768'))
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.world=bpy.data.worlds.new('Softbox')
scene.world.color=(.50,.52,.55)
scene.render.image_settings.file_format='PNG'
studio=bpy.data.collections.new('Studio')
scene.collection.children.link(studio)
def light(name,pos,energy,size,color):
 data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.shape='DISK';data.size=size;data.color=color
 o=bpy.data.objects.new(name,data);studio.objects.link(o);o.location=xyz(pos)
 o.rotation_euler=(V(xyz((0,1,0)))-o.location).to_track_quat('-Z','Y').to_euler()
light('Main',(3.5,6,4),430,4,(1,.968,.91))
light('Edge',(-1.2,4.5,-4.5),365,3,(.96,.98,1))
light('Ambient',(-4,1.3,4),146,4,(.86,.9,1))
cam=bpy.data.cameras.new('Proof')
cam.type='ORTHO';obj=bpy.data.objects.new('Proof',cam);studio.objects.link(obj);scene.camera=obj
def proof_view(key):
 target,loc,scale={
 'head':[(0,1.34,.34),(7,1,5),1.30],
 'face':[(0,1.35,.35),(.65,.45,9),1.18],
 'side':[(0,.65,-.54),(8,1.2,.62),3.55],
 'three':[(0,.675,-.28),(8,1.58,6),3.13],
 'front':[(0,.77,0),(.9,1.8,10),2.9],
 'flying':[(0,.68,-.45),(1,10,2.1),4.65],
 'wing':[(.2,.54,-.41),(10,3,-2),2.14],
 'chest':[(0,1.025,.27),(2.1,1,5),1.77],
 'middle':[(0,.68,-.43),(3,6,6),3.21],
 'above':[(0,.55,-.73),(.3,9,-3),3.57],
 'blink':[(0,1.38,.37),(7,1,5),1.19],
 'back':[(0,.58,-.63),(4,7,-8),3.61]
 }[key]
 if love:
  target=V(target)*.634;target.z+=.057
  scale*=.669
  if key in ('three','front','side','back','above'):scale*=.84;target.y+=.039;target.z+=.191
  if key in ('head','face','blink'):target.z+=.028
 for o in bpy.data.objects:
  if o.type=='MESH' and o.data.shape_keys:
   for v in o.data.shape_keys.key_blocks:
    if v.name in ('Spread','Fan'):v.value=1 if key=='flying' else .55 if key=='middle' else 0
    if v.name=='Blink':v.value=1 if key=='blink' else 0
 cam.ortho_scale=scale
 obj.location=V(xyz(target))+V(xyz(loc))
 obj.rotation_euler=(-V(xyz(loc))).to_track_quat('-Z','Y').to_euler()
 return target,scale
focus,frame=proof_view('three')
for item in scene.objects:
 if item.type=='EMPTY':item.empty_display_size=.035
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type!='VIEW_3D':continue
  space=area.spaces.active
  space.overlay.show_extras=False
  space.overlay.show_floor=False
  space.overlay.show_axis_x=False;space.overlay.show_axis_y=False
  space.shading.type='MATERIAL'
  region=space.region_3d
  region.view_rotation=obj.rotation_euler.to_quaternion()
  region.view_perspective='ORTHO';region.view_location=xyz(focus)
  region.view_distance=frame*1.22
scene.render.filepath='//Qiyu-'
if os.environ.get('WRITE_GLB','1') in ('1','blend'):
 bpy.ops.wm.save_as_mainfile(filepath=str(P/('Qiyu-Lovebird.blend' if love else 'Qiyu-Cockatiel.blend')))
for key in filter(None,os.environ.get('BIRD_RENDER','').split(',')):
 proof_view(key)
 scene.render.filepath=str(P/(('love-' if love else '')+key+'.png'))
 bpy.ops.render.render(write_still=True)

