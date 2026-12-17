"""Copy reviewed economy artifacts from the disposable Unity project, preserving terrain settings."""
from pathlib import Path
import hashlib, json, re, shutil
root=Path(__file__).resolve().parents[1]
clone=root/'Temp/EconomyVerification'
scene=root/'Assets/Scenes/DrillGame.unity'
expected=json.loads((root/'Temp/Economy-scene-original-hash.json').read_text(encoding='utf-8-sig'))['Hash']
if hashlib.sha256(scene.read_bytes()).hexdigest().upper()!=expected:
    raise RuntimeError('The source scene changed during verification. Reapply against the current scene instead of overwriting it.')
report=(root/'Tests/RockEconomy/WebGL-results.txt').read_text(encoding='utf-8-sig')
if 'RESULT: 40/40 passed' not in report or 'PASS Actual IndexedDB wallet survives page reload' not in report:
    raise RuntimeError('Browser verification must pass before applying artifacts.')
folder=Path('Assets/Prefabs/DrillGame')
keys=['displayName','coinValue','unlockPrice','unlockedByDefault','enabledByDefault','purchasable','rockSprites','crusherFragments']
for name in ['Default Rock Type','XP Rock Type','Red Rock Type','Dash Down Type','Dash Left Type','Dash Right Type']:
    rel=folder/(name+'.asset')
    source=(clone/rel).read_text(encoding='utf-8-sig')
    target=(root/rel).read_text(encoding='utf-8-sig')
    for key in (['coinValue'] if name.startswith('Dash') else keys):
        pattern=r'^  '+key+r':.*?(?=^  [A-Za-z_]\w*:|\Z)'
        block=re.search(pattern,source,re.M|re.S)
        if block is None and name.startswith('Dash') and key=='coinValue':
            block=re.match(r'.*', '  coinValue: 0\n', re.S)
        if block is None:raise RuntimeError('Missing generated field '+key)
        if re.search(pattern,target,re.M|re.S):target=re.sub(pattern,lambda m:block.group(),target,flags=re.M|re.S)
        else:target=target.rstrip()+'\n'+block.group().rstrip()+'\n'
    (root/rel).write_bytes(target.replace('\r\n','\n').replace('\n','\r\n').encode('utf-8'))
for asset in list((clone/folder).glob('Future Rock *.asset'))+[clone/folder/'Rock Catalog.asset']:
    for source in [asset,Path(str(asset)+'.meta')]:
        dest=root/source.relative_to(clone)
        if dest.exists() and dest.read_bytes()!=source.read_bytes():raise RuntimeError('New asset path already has different data: '+str(dest))
        shutil.copyfile(source,dest)
for source in (clone/'Assets/Art/UI/Economy').rglob('*'):
    if source.is_file():
        dest=root/source.relative_to(clone);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(source,dest)
for rel in ['Assets/Art/UI/Economy.meta','Assets/Art/Economy/Coin.png.meta']:
    if (clone/rel).exists():shutil.copyfile(clone/rel,root/rel)
# Scene is copied last, after every referenced asset exists.
shutil.copyfile(clone/'Assets/Scenes/DrillGame.unity',scene)
(root/'Temp/Economy-applied-scene-hash.txt').write_text(hashlib.sha256(scene.read_bytes()).hexdigest())
print('Applied catalog, 15 future families, coin importer, font and reviewed scene. Existing terrain HP/weights/artwork preserved.')
