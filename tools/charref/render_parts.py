import bpy, sys, os, math
from mathutils import Vector
argv=sys.argv[sys.argv.index("--")+1:]
cdir,outdir=argv[0],argv[1]; names=argv[2:]
os.makedirs(outdir,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
for f in sorted(os.listdir(cdir)):
    if f.lower().endswith(".obj"):
        bpy.ops.wm.obj_import(filepath=os.path.join(cdir,f), forward_axis='NEGATIVE_Z', up_axis='Y')
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
pts=[o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
mn=Vector((min(p.x for p in pts),min(p.y for p in pts),min(p.z for p in pts)))
mx=Vector((max(p.x for p in pts),max(p.y for p in pts),max(p.z for p in pts)))
ctr=(mn+mx)/2; h=mx.z-mn.z
scene=bpy.context.scene
scene.render.engine='BLENDER_WORKBENCH'; scene.render.resolution_x=600; scene.render.resolution_y=800
sh=scene.display.shading; sh.light='STUDIO'; sh.color_type='TEXTURE'; sh.show_cavity=True
sh.background_type='VIEWPORT'; sh.background_color=(0.18,0.18,0.19); scene.display.render_aa='8'
cam_data=bpy.data.cameras.new("C"); cam_data.type='ORTHO'
cam=bpy.data.objects.new("C",cam_data); scene.collection.objects.link(cam); scene.camera=cam
def look(ang):
    a=math.radians(ang); cam.location=(ctr.x+math.sin(a)*max(6,h*4), ctr.y-math.cos(a)*max(6,h*4), ctr.z)
    cam.rotation_euler=(ctr-cam.location).to_track_quat('-Z','Y').to_euler(); cam.data.ortho_scale=h*1.12
for nm in names:
    keep=[o for o in meshes if o.name==nm or o.name.startswith(nm+".")]
    if not keep: print("NOT FOUND",nm); continue
    for o in meshes: o.hide_render = o not in keep
    for ang,tag in [(0,"f"),(90,"s")]:
        look(ang); scene.render.filepath=os.path.join(outdir,f"{nm}_{tag}.png"); bpy.ops.render.render(write_still=True)
    print("SHOT",nm)
