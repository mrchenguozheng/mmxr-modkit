import UnityPy, sys, json, os, collections
sys.stdout.reconfigure(encoding='utf-8')

BASE = r'C:\Program Files (x86)\Steam\steamapps\common\Metal Max Xeno Reborn\Metal Max Xeno Reborn_Data\StreamingAssets\aa\Windows\StandaloneWindows64'
BUNDLE = os.path.join(BASE, 'defaultlocalgroup_assets_.bundle')

def scan(path, needle='ActionMenuInformation'):
    env = UnityPy.load(path)
    hits = []
    for obj in env.objects:
        if obj.type.name != 'MonoBehaviour':
            continue
        try:
            tt = obj.read_typetree()
        except Exception:
            continue
        # try find script name via m_Script
        try:
            mons = obj.read()
            script = mons.m_Script
            name = script.read().m_ClassName if script else ''
        except Exception:
            name = ''
        if name == needle:
            hits.append(tt)
    return hits

hits = scan(BUNDLE)
print('hits', len(hits))
for h in hits[:2]:
    for k in sorted(h.keys()):
        if k.startswith('_'):
            v = h[k]
            if isinstance(v, (list, dict)):
                print(k, '->', str(v)[:120])
            else:
                print(k, '=', v)
    print('-----')
