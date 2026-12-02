import UnityPy, os
p=r"C:\My\steamapps\common\Metal Max Xeno Reborn\Metal Max Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64\defaultlocalgroup_assets_portrait.bundle"
env=UnityPy.load(p)
out=r"C:\My\Modding Projects\Metal Max Xeno Reborn Modding\out\charref\portraits"
os.makedirs(out,exist_ok=True)
for o in env.objects:
    if o.type.name=="Texture2D":
        d=o.read(); n=d.m_Name
        try:
            img=d.image
            if img:
                img.save(os.path.join(out,n+".png")); print(n,img.size)
        except Exception as e: print("fail",n,e)
