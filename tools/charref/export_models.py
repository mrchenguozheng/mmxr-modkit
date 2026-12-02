import UnityPy, os, json
BASE=r"C:\My\steamapps\common\Metal Max Xeno Reborn\Metal Max Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64"
OUT=r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\charref"
chars={"pc000_talis":"talis","pc001_yokky":"yokky","pc002_toni":"toni","pc003_dylan":"dylan","pc004_maria":"maria","pc005_misaki":"misaki","pc006_ittica":"ittica","pc009_po-m":"pom","pc010_jingorou":"jingoro","pc011_d'annunzio":"dannunzio"}
manifest={}
for key,name in chars.items():
    path=None
    for f in os.listdir(BASE):
        if f.startswith("defaultlocalgroup_assets_character_human_"+key) and f.endswith(".bundle"):
            path=os.path.join(BASE,f); break
    env=UnityPy.load(path); cdir=os.path.join(OUT,key); texdir=os.path.join(cdir,"textures")
    os.makedirs(texdir,exist_ok=True)
    texs={}
    for o in env.objects:
        if o.type.name=="Texture2D":
            d=o.read(); nm=d.m_Name
            if nm.endswith(("_nml","_rough")): continue
            try:
                img=d.image
                if img: img.save(os.path.join(texdir,nm+".png")); texs[nm]=1
            except Exception as e: print("tex fail",nm,e)
    entries=[]
    for o in env.objects:
        if o.type.name=="SkinnedMeshRenderer":
            d=o.read(); rname=d.m_GameObject.read().m_Name
            if not d.m_Mesh: continue
            mesh=d.m_Mesh.read(); mname=mesh.m_Name
            tex=None
            if d.m_Materials:
                mat=d.m_Materials[0].read()
                for nm,tp in mat.m_SavedProperties.m_TexEnvs:
                    if nm=="_Main_Albedo_Tex" and tp.m_Texture:
                        tex=tp.m_Texture.read().m_Name
            obj=mesh.export("obj")
            mtl=f"{name}.mtl"
            obj=obj.replace(f"g {mname}\n", f"mtllib {mtl}\nusemtl {mname}\ng {mname}\n",1)
            open(os.path.join(cdir,mname+".obj"),"w",encoding="utf-8").write(obj)
            entries.append({"renderer":rname,"mesh":mname,"obj":mname+".obj","texture":tex})
    with open(os.path.join(cdir,name+".mtl"),"w",encoding="utf-8") as f:
        for e in entries:
            f.write(f"newmtl {e['mesh']}\nKd 0.85 0.85 0.85\n")
            if e["texture"]: f.write(f"map_Kd textures/{e['texture']}.png\n")
            f.write("\n")
    manifest[key]={"name":name,"bundle":os.path.basename(path),"renderers":entries}
    print(name,len(entries),"meshes; hair tex:",[e["texture"] for e in entries if e["mesh"].startswith("hair")])
json.dump(manifest,open(os.path.join(OUT,"manifest.json"),"w",encoding="utf-8"),ensure_ascii=False,indent=2)
