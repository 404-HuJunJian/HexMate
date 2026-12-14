"""Developer-only fetcher. End users run entirely from the bundled snapshot."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import json, time, urllib.request as http, re

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT/'.work'
DD = 'https://ddragon.leagueoflegends.com/cdn/16.24.1/'
CD = 'https://raw.communitydragon.org/latest/'
V1 = CD+'plugins/rcp-be-lol-game-data/global/zh_cn/v1/'
DATA = {
    'patch': CD+'content-metadata.json',
    'champs.json': DD+'data/zh_CN/champion.json',
    'items.json': DD+'data/zh_CN/item.json',
    'modes.json': V1+'augment-lists.json',
    'aug.json': V1+'cherry-augments.json',
    'kiwi.json': CD+'game/maps/modespecificdata/kiwi.bin.json',
    'kiwi_jade.json': CD+'game/maps/modespecificdata/kiwi_jade.bin.json',
    'k4.json': CD+'game/zh_cn/data/menu/en_us/lol.stringtable.json'
}

def download(pair):
    key,urls=pair
    path=CACHE/key
    if path.exists(): return True
    path.parent.mkdir(exist_ok=True,parents=True)
    for i in range(2):
        for url in ([urls] if isinstance(urls,str) else urls):
            try:
                req=http.Request(url,headers={'User-Agent':'HexMate/0.1 (fan companion, local dataset)'})
                with http.urlopen(req,timeout=30) as resp: data=resp.read()
                if key.endswith('.png'):
                    if not data.startswith(b'\x89PNG'): raise ValueError('invalid PNG')
                else: json.loads(data)
                path.write_bytes(data)
                return True
            except Exception as exc:
                error=str(exc)
        time.sleep(.6)
    print('download failed',key,error,flush=True)
    return False

def read(name):
    return json.loads((CACHE/name).read_bytes())

def fetch():
    if not download(('patch',DATA['patch'])): raise RuntimeError('metadata unavailable')
    if not read('patch')['version'].startswith('16.24.'):
        raise RuntimeError('Use the matching patch snapshot. Re-check rules before switching versions.')
    with ThreadPoolExecutor(5) as pool:
        if not all(pool.map(download,DATA.items())): raise RuntimeError('missing core file')
        jobs={}
        for file in ('champs','items'):
            for row in read(file+'.json')['data'].values():
                img=row['image']['sprite']
                jobs['sprite/'+img]=DD+'img/sprite/'+img
        for mode in ('kiwi','kiwi_jade'):
            for row in read(mode+'.json').values():
                if not isinstance(row,dict) or row.get('__type')!='AugmentData': continue
                path=row.get('AugmentLargeIconPath','').lower().replace('.tex','.png')
                if not re.fullmatch(r'assets/[a-z0-9_./-]+\.png',path) or '..' in path: continue
                jobs['icons/'+str(row.get('AugmentPlatformId'))+'.png']=[
                    CD+'plugins/rcp-be-lol-game-data/global/default/'+path, CD+'game/'+path]
        print('Artwork to verify',len(jobs),flush=True)
        print('Available',sum(pool.map(download,jobs.items())),flush=True)

if __name__=='__main__': fetch()
