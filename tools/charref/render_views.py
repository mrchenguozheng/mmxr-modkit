import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--")+1:]
cdir = argv[0]
outdir = argv[1] if len(argv)>1 else os.path.join(cdir,"render")
os.makedirs(outdir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
for f in sorted(os.listdir(cdir)):
    if f.lower().endswith(".obj"):
        bpy.ops.wm.obj_import(filepath=os.path.join(cdir,f), forward_axis='NEGATIVE_Z', up_axis='Y')
objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
pts=[]
for o in objs:
    for c in o.bound_box:
        pts.append(o.matrix_world @ Vector(c))
mn=Vector((min(p.x for p in pts),min(p.y for p in pts),min(p.z for p in pts)))
mx=Vector((max(p.x for p in pts),max(p.y for p in pts),max(p.z for p in pts)))
ctr=(mn+mx)/2
h=mx.z-mn.z
print("BBOX",tuple(round(v,3) for v in mn),tuple(round(v,3) for v in mx),"H",round(h,3))

scene=bpy.context.scene
scene.render.engine='BLENDER_WORKBENCH'
scene.render.resolution_x=720
scene.render.resolution_y=960
scene.render.film_transparent=False
sh=scene.display.shading
sh.light='STUDIO'
sh.color_type='TEXTURE'
sh.show_shadows=True
sh.show_cavity=True
sh.cavity_type='WORLD'
sh.background_type='VIEWPORT'
sh.background_color=(0.18,0.18,0.19)
scene.display.render_aa='16'

cam_data=bpy.data.cameras.new("Cam"); cam_data.type='ORTHO'
cam=bpy.data.objects.new("Cam",cam_data); scene.collection.objects.link(cam); scene.camera=cam

def shoot(name, angle_deg, target, ortho, elev_ratio=0.0):
    a=math.radians(angle_deg)
    dist=max(6,h*4)
    cam.location=(target.x+math.sin(a)*dist, target.y-math.cos(a)*dist, target.z+ortho*elev_ratio)
    # look at target
    direction=(target-cam.location)
    cam.rotation_euler=direction.to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=ortho
    scene.render.filepath=os.path.join(outdir,name+".png")
    bpy.ops.render.render(write_still=True)
    print("SHOT",name)

# full body: 0,90,180,270 ; assume 0 is front (check later)
for nm,ang in [("front",0),("side",90),("back",180),("side2",270)]:
    shoot(nm,ang,ctr,h*1.12)
# face closeup: region top 22%
head=Vector((ctr.x,ctr.y,mn.z+h*0.895))
shoot("face",0,head,h*0.32)
