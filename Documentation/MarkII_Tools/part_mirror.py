# Python-зеркало CarPartMap.FormatErrors/ModelErrors. НЕ запуск C#: сверка данных каталогов с узлами модели.
import json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
W = os.environ.get('CD_ROOT', os.path.normpath(os.path.join(HERE, '..', '..')))
src = open(os.path.join(W, 'Assets/Diagnoz/Scripts/Core/CarModelMarkII.cs'), encoding='utf-8').read()
block = src[src.index('Pairs ='):src.index('};', src.index('Pairs ='))]
vals = re.findall(r'"([^"]*)"', block)
pairs = list(zip(vals[0::2], vals[1::2]))
cs_nodes = [a for a, b in pairs]
asm = [l.split()[0] for l in open(os.path.join(HERE, 'nodes.txt'), encoding='utf-8') if l.strip()]
print('узлов в CarModelMarkII.cs:', len(cs_nodes), 'уникальных:', len(set(cs_nodes)), '; в assembly (nodes.txt):', len(asm),
      '; совпадают:', set(cs_nodes) == set(asm))
asm_par = {l.split()[0]: (l.split() + [''])[1] for l in open(os.path.join(HERE, 'nodes.txt'), encoding='utf-8') if l.strip()}
bad_par = [a for a, b in pairs if asm_par.get(a, None) not in (b, '-' if b == '' else b)]
print('родители расходятся:', bad_par[:10])
HAS = set(cs_nodes); GEN = {'Tire_FL_Winter', 'ServiceWheel_FL'}
NAME = re.compile(r'^[A-Za-z0-9_]{1,64}$')
def parts_of(n, hl=True):
    out = []
    for p in (n.get('parts') or []) + ((n.get('highlightParts') or []) if hl else []):
        if p and p not in out: out.append(p)
    return out
def format_errors(c):
    e = []; by = {n['id']: n for n in c.get('nodes', [])}
    for n in c.get('nodes', []):
        seen = set()
        for key in ('parts', 'highlightParts'):
            lst = n.get(key)
            if lst is None: continue
            if len(lst) > 16: e.append(n['id'] + ' >16')
            for p in lst:
                if not p or not NAME.match(p): e.append('имя ' + str(p)); continue
                if p in seen: e.append('дважды ' + p)
                seen.add(p)
    for f in c.get('faults', []):
        for o in f.get('observations', []):
            p = o.get('part')
            if not p: continue
            if not NAME.match(p): e.append('имя ' + p); continue
            if o.get('nodeId') in by and p not in parts_of(by[o['nodeId']]): e.append(f['id'] + ': ' + p + ' не входит в ' + o['nodeId'])
    return e
def model_errors(c):
    e = []; owner = {}; by = {n['id']: n for n in c.get('nodes', [])}
    for n in c.get('nodes', []):
        for p in parts_of(n):
            if p not in HAS: e.append(n['id'] + ': нет ' + p)
            if p in owner and owner[p] != n['id']: e.append('две ' + p)
            else: owner[p] = n['id']
    need = set()
    for o in c.get('orders', []):
        if o.get('type') not in (None, '', 'diagnosis'): continue
        f = next((x for x in c['faults'] if x['id'] == o['faultId']), None)
        if not f: continue
        need |= {x['nodeId'] for x in f['observations']}
        r = next((x for x in c['repairs'] if x['id'] == f['fixedBy']), None)
        if r: need |= set(r.get('nodeIds') or [])
    for s in (c.get('tutorial') or {}).get('steps', []):
        if s.get('node'): need.add(s['node'])
        if s['trigger'] == 'select_node' and s.get('param'): need.add(s['param'])
    for i in sorted(need):
        if i in by and not by[i].get('parts'): e.append('без деталей ' + i)
    t = c.get('tireService')
    if t and any(o.get('type') == 'tire_service' for o in c.get('orders', [])):
        for k in ('wheelNode', 'tireNode'):
            if t.get(k) not in HAS: e.append('tire ' + k)
        if t.get('winterTireNode') not in HAS | GEN: e.append('tire winter')
        for p in t.get('removableNodes') or []:
            if p not in HAS: e.append('tire removable ' + p)
        if t.get('tireNode') not in (t.get('removableNodes') or []): e.append('tire не снимается')
    return e, sorted(need)
ok = True
for rel in ['Assets/StreamingAssets/CarDiagnosis/orders.json', 'Assets/Diagnoz/Resources/CarDiagnosis/DefaultCatalog.json',
            'CatalogExamples/orders_base.json', 'CatalogExamples/orders_extended.json', 'CatalogExamples/orders_tire_first.json',
            'CatalogExamples/orders_rc1_compat.json']:
    c = json.load(open(os.path.join(W, rel), encoding='utf-8'))
    fe = format_errors(c); me, need = model_errors(c)
    compat = rel.endswith('rc1_compat.json')
    print(rel, '| формат:', fe or 'OK', '| модель:', ('(RC1, без деталей) ' + str(len(me)) + ' замечаний') if compat else (me or 'OK'), '| узлы заказов:', need)
    if fe or (me and not compat): ok = False
for f in sorted(os.listdir(os.path.join(W, 'CatalogExamples/invalid'))):
    try: c = json.load(open(os.path.join(W, 'CatalogExamples/invalid', f), encoding='utf-8'))
    except Exception: continue   # повреждённый JSON — так задумано примером
    if not isinstance(c, dict): continue
    if format_errors(c): print('invalid/' + f, 'новые ошибки формата:', format_errors(c))
print('ИТОГ:', 'OK' if ok else 'ОШИБКИ')
