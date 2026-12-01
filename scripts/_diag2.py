import UnityPy, traceback
p = r"C:\My\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data\level26"
env = UnityPy.load(p)
for obj in env.objects:
    if obj.type.name == "Transform":
        try:
            d = obj.read()
            print("OK", d)
        except Exception:
            traceback.print_exc()
            print("raw head:", obj.get_raw_data()[:48].hex())
        break
print("--- GameObject read sample ---")
for obj in env.objects:
    if obj.type.name == "GameObject":
        d = obj.read()
        print(type(d), d.m_Name)
        break
