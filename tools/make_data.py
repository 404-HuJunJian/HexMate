"""Validate the release snapshot, then compile the locally bundled offline catalog."""
import html, json, re, sys
from fetch import CACHE, ROOT, read
sys.path.insert(0, str(CACHE/'pylib'))
from pypinyin import lazy_pinyin
from PIL import Image, ImageDraw
from profiles import ALIASES, FEATURES, GROUPS, BUILDS
from knowledge import TAGS, INSTANT, REQUIRE, PAIRS, EXCLUDES, ULT

ASSETS=ROOT/'src'/'HexMate'/'Assets'
ASSETS.mkdir(exist_ok=True)
catalog={'patch':'16.24.1','content':read('patch')['version'],'mode':'KIWI'}
atlas=Image.new('RGBA',(32*80,24*80))
icons=0
sprites={}
def place(img):
    global icons
    image=img.convert('RGBA').resize((80,80),Image.Resampling.LANCZOS)
    atlas.paste(image,((icons%32)*80,(icons//32)*80))
    icons+=1
    return icons-1
def sprite(entry):
    i=entry['image']
    if i['sprite'] not in sprites:
        sprites[i['sprite']]=Image.open(CACHE/'sprite'/i['sprite'])
    im=sprites[i['sprite']]
    return place(im.crop((i['x'],i['y'],i['x']+i['w'],i['y']+i['h'])))
def tokens(*texts):
    terms=[]
    for t in texts:
        if not t.strip(): continue
        py=lazy_pinyin(t)
        terms += [t, ''.join(py),''.join(a[:1] for a in py)]
    return ' '.join(dict.fromkeys(terms)).lower()
def plain(text):
    return re.sub(r'\s+',' ',html.unescape(re.sub(r'<[^>]*>|%i:[^%]*%','',re.sub('<br */?>',' ',text)))).strip()

catalog['builds']=[dict(key=i,name=v[0],tags=v[1].split(),items=list(map(int,v[2].split()))) for i,v in BUILDS.items()]
heroes=[]
for key,champ in read('champs.json')['data'].items():
    name=champ['title'].strip()
    group,=[k for k,v in GROUPS.items() if key in v.split()]
    features=[k for k,v in FEATURES.items() if key in v.split()]
    if champ['partype']=='法力': features.append('法力')
    heroes.append(dict(id=int(champ['key']),code=key,title=champ['name'],name=name,icon=sprite(champ),
                       search=tokens(name,champ['name'],key,*ALIASES.get(key,'').split()),build=group,
                       tags=features,range=champ['stats']['attackrange']))
catalog['heroes']=heroes

items=[]
reward={3040,3042,3121,223069,226668,228002,994403}
item_alias={3089:'大帽 帽子 大帽子',3157:'金身 沙漏 中亚',3078:'三相',3116:'冰杖',6653:'面具 大面具',3031:'无尽',3074:'吸血九头蛇',3065:'绿甲',3020:'法穿鞋',3006:'攻速鞋',3158:'CD鞋',3047:'布甲鞋',3111:'水银鞋',3153:'破败',3036:'大穿甲弓',3135:'法穿棒',3003:'大天使',6676:'收集者',3071:'黑切'}
for num,row in read('items.json')['data'].items():
    i=int(num)
    if i not in reward:
        if (i>9999 and i not in (124011,126697)) or i in (3330,3363,3599,3600,6032): continue
        if not row['maps'].get('12') or not row['gold']['purchasable'] or row.get('hideFromAll'): continue
    name=plain(row['name'])
    desc=plain(row['description'])
    if '@' in desc or '{{' in desc: desc=plain(row['plaintext'])
    # Dynamic tooltip placeholders in static data are frequently literal zeroes.
    desc=desc.replace('每个目标(0秒)','').replace('(0秒)','').replace('(0)','')
    if i==226668: desc=desc.split('。')[0]+'。'
    if i==3032: desc=desc.replace(' 0%暴击几率','')
    if i!=3039: desc=re.sub(r'(?<![\d.])0(?![\d.])(?:%|秒)?','',desc)
    desc=desc.replace('持续的','短暂的').replace('，持续。','。')
    items.append(dict(id=i,name=name,desc=desc,icon=sprite(row),price=row['gold']['total'],shop=i not in reward,
                     parts=[] if i in reward else list(map(int,row.get('from',[]))),tags=row['tags'],
                     search=tokens(name,row['colloq'],*item_alias.get(i,'').split())))
items_by_id={v['id']:v for v in items}
for item in items:
    for part in item['parts']: assert part in items_by_id,(item,part)
for b in catalog['builds']:
    for i in b['items']: assert items_by_id[i]['shop'],(b,i)
catalog['items']=items
strings=read('k4.json')['entries']
data=read('kiwi.json')
augments={i['id']:i for i in read('aug.json')}
mode=next(s['augmentList'] for s in read('modes.json') if s['modeName']=='KIWI')
allowed={k.lower().split('/')[-1] for k in mode}
def resolve(x):
    i=x['AugmentPlatformId']
    text=strings.get(x['DescriptionTra'].lower(),'')
    spell=data.get(x.get('RootSpell'),{}).get('mSpell',{})
    values={v['name'].lower():v['values'][0] for v in spell.get('DataValues',[]) if v.get('values') and len(set(v['values']))==1}
    sk={1103:'Q',1150:'W',1151:'E'}.get(i,'指定技能')
    def lookup(m):
        k=m[1].strip().lower()
        if k=='spellname':return sk
        if k=='item_keyword_onhit':return '攻击特效'
        return strings.get(k,'')
    for _ in range(3):
        text=re.sub(r'\{\{([^{}]+)\}\}',lookup,text)
    def val(m):
        k=m[1].lower()
        match=re.fullmatch(r'([a-z_0-9]+)(?:\*(\d+))?',k)
        if not match: return '□'
        n,mult=match.groups()
        if n not in values: return '□'
        return str(round(values[n]*int(mult or 1),3)).removesuffix('.0')
    return plain(re.sub('@([^@]+)@',val,text)).replace('【指定技能】技能','指定技能').replace('【Q】技能','Q 技能').replace('【W】技能','W 技能').replace('【E】技能','E 技能')
fixed={}
if (ROOT/'tools'/'descriptions.json').exists():
    fixed=json.loads((ROOT/'tools'/'descriptions.json').read_text(encoding='utf8'))
aug=[]
for x in data.values():
    if type(x)!=dict or x.get('__type')!='AugmentData': continue
    i=x['AugmentPlatformId']
    v=augments[i]
    assert v['augmentNameId'].lower() in allowed
    name=v['nameTRA'].strip()
    if not name: continue
    desc=fixed.get(str(i),resolve(x))
    if '□' in desc or '{{' in desc or '@' in desc or not desc:
        print(i,name,desc)
        desc='具体效果请以当前对局的游戏说明为准。'
    icon=place(Image.open(CACHE/'icons'/f'{i}.png'))
    tags=[k for k,ids in TAGS.items() if str(i) in ids.split()]
    groups,gate,reward_id=REQUIRE.get(i,([], '', 0))
    assert all(j in items_by_id for g in groups for j in g)
    aug.append(dict(id=i,name=name,code=x['AugmentNameId'],icon=icon,quality={'kSilver':0,'kGold':1,'kPrismatic':2}[v['rarity']],
                    desc=desc,search=tokens(name,v['augmentNameId']),tags=tags,requirements=groups,
                    gate=gate,reward=reward_id,instant=INSTANT.get(i,'')))
catalog['augments']=sorted(aug,key=lambda v:v['id'])
known={v['id'] for v in aug}
edges={}
for line in PAIRS.strip().splitlines():
    if not line.strip(): continue
    x,y,hint=line.split(' ',2)
    key=tuple(sorted([int(x),int(y)]))
    assert set(key)<=known and key not in edges and key[0]!=key[1],line
    edges[key]=dict(a=key[0],b=key[1],hint=hint)
catalog['links']=list(edges.values())
catalog['conflicts']=EXCLUDES
catalog['ult']=ULT
assert icons<=32*24
atlas.crop((0,0,32*80,((icons+31)//32)*80)).save(ASSETS/'Atlas.png',optimize=True)
(ASSETS/'Catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=1),encoding='utf-8')
print('Snapshot',len(heroes),'heroes',len(items),'items',len(aug),'augments',len(edges),'links',icons,'icons')
