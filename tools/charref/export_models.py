import UnityPy, os, json
BASE=r"C:\My\steamapps\common\Metal Max Xeno Reborn\Metal Max Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64"
OUT=r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\charref"
chars={"pc000_talis":"talis","pc001_yokky":"yokky","pc002_toni":"toni","pc003_dylan":"dylan","pc004_maria":"maria","pc005_misaki":"misaki","pc006_ittica":"ittica","pc009_po-m":"pom","pc010_jingorou":"jingoro","pc011_d'annunzio":"dannunzio"}
def path_of(go):
    t=go.m_Transform.read() if go.m_Transform.m_PathID else None
    parts=[go.m_Name]
    while t and t.m_Father and t.m_Father.m_PathID:
        t=t.m_Father.read(); parts.append(t.m_GameObject.read().m_Name)
    return "/".join(reversed(parts))
manifest={}
for key,name in chars.items():
    path=[os.path.join(BASE,f) for f in os.listdir(BASE) if f.startswith("defaultlocalgroup_assets_character_human_"+key)][0]
    root=key.split("_")[0].upper()+"_00"
    env=UnityPy.load(path); cdir=os.path.join(OUT,key); texdir=os.path.join(cdir,"textures")
    os.makedirs(texdir,exist_ok=True)
    for f in os.listdir(cdir):
        if f.endswith((".obj",".mtl")): os.remove(os.path.join(cdir,f))
    texs={}
    for o in env.objects:
        if o.type.name=="Texture2D":
            d=o.read(); nm=d.m_Name
            if nm.endswith(("_nml","_rough")): continue
            try:
                img=d.image
                if img: img.save(os.path.join(texdir,nm+".png")); texs[nm]=1
            except Exception: pass
    entries=[]
    for o in env.objects:
        if o.type.name!="SkinnedMeshRenderer": continue
        d=o.read(); go=d.m_GameObject.read()
        if not path_of(go).startswith(root+"/") or not d.m_Mesh: continue
        mesh=d.m_Mesh.read(); mname=mesh.m_Name
        mats=[]
        for mp in d.m_Materials:
            if not mp.m_PathID: continue
            m=mp.read(); t=None
            for nm,tp in m.m_SavedProperties.m_TexEnvs:
                if nm=="_Main_Albedo_Tex" and tp.m_Texture: t=tp.m_Texture.read().m_Name
            mats.append((m.m_Name,t))
        if not mats: mats=[("default",None)]
        obj=mesh.export("obj")
        subn=len(mesh.m_SubMeshes)
        mtl=f"{name}.mtl"
        obj=obj.replace(f"g {mname}\n", f"mtllib {mtl}\ng {mname}\n",1)
        defs=[]
        if subn<=1:
            obj=obj.replace(f"g {mname}\n", f"mtllib {mtl}\nusemtl {mname}\ng {mname}\n",1)
            defs.append((mname,mats[0][1]))
        else:
            for i in range(subn):
                tag=f"{mname}_{i}"
                obj=obj.replace(f"g {tag}\n", f"usemtl {tag}\ng {tag}\n")
                defs.append((tag,mats[min(i,len(mats)-1)][1]))
        open(os.path.join(cdir,mname+".obj"),"w",encoding="utf-8").write(obj)
        entries.append({"mesh":mname,"materials":defs})
    with open(os.path.join(cdir,name+".mtl"),"w",encoding="utf-8") as f:
        for e in entries:
            for mn,t in e["materials"]:
                f.write(f"newmtl {mn}\nKd 0.85 0.85 0.85\n")
                if t: f.write(f"map_Kd textures/{t}.png\n")
                f.write("\n")
    manifest[key]={"name":name,"entries":entries}
    print(name, "meshes", len(entries), "multi", sum(1 for e in entries if len(e["materials"])>1))
json.dump(manifest,open(os.path.join(OUT,"manifest.json"),"w",encoding="utf-8"),ensure_ascii=False,indent=2)
