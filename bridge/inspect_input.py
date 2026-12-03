import UnityPy, os, glob
root = r'C:\Program Files (x86)\Steam\steamapps\common\Metal Max Xeno Reborn\METAL MAX Xeno Reborn_Data'
for path in glob.glob(os.path.join(root, '*')):
    if not os.path.isfile(path):
        continue
    name = os.path.basename(path)
    if not (name.endswith('.assets') or name.endswith('.resource') or name == 'globalgamemanagers' or name.startswith('level')):
        continue
    try:
        env = UnityPy.load(path)
        for obj in env.objects:
            if str(obj.type) == '13':
                tree = obj.read_typetree()
                axes = tree.get('m_Axes', [])
                names = [ax.get('m_Name','') for ax in axes]
                turret = [n for n in names if 'Turret' in n]
                print(name, 'type13 axes=', len(axes), 'turret=', turret[:5])
    except Exception:
        pass
