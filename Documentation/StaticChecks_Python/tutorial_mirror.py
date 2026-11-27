# RC3. Python-зеркало TutorialModel.Validate и прохождения шагов. Это модель, а не C#: тесты Unity — TutorialTests.cs.
import json, os, copy
W = os.environ.get('CD_ROOT', os.path.join(os.path.dirname(__file__), '..', '..'))
TR = ["look","approach","open_diagnostics","select_node","check","choose_cause","repair","control_check","complete"]
def find(a, p): return next((x for x in (a or []) if p(x)), None)
def check_allowed(k, n): return bool(n) and (not k.get('nodeIds') or n in k['nodeIds'])
def repair_allowed(r, n): return bool(n) and bool(r.get('nodeIds')) and n in r['nodeIds']
def validate(c):
    e=[]; t=c.get('tutorial') or {}; st=t.get('steps') or []
    if not st: return ['нет шагов']
    first=c['orders'][0] if c.get('orders') else None
    if not first or t.get('orderId')!=first['id']: e.append('orderId')
    elif first.get('type') not in (None,'','diagnosis'): e.append('первый не диагностика')
    fault=find(c['faults'],lambda f:f['id']==first.get('faultId')) if first else None
    rep=False
    for i,s in enumerate(st):
        if s.get('trigger') not in TR: e.append(f'{i}: trigger'); continue
        if not (s.get('title') or '').strip() or not (s.get('text') or '').strip(): e.append(f'{i}: текст')
        node_ok=find(c['nodes'],lambda n:n['id']==s.get('node')) is not None
        tr=s['trigger']
        if tr=='select_node' and not find(c['nodes'],lambda n:n['id']==s.get('param')): e.append(f'{i}: узел')
        if tr in('check','control_check'):
            k=find(c['checks'],lambda x:x['id']==s.get('param'))
            if not k or not node_ok or not check_allowed(k,s.get('node')): e.append(f'{i}: проверка')
            if tr=='control_check' and not rep: e.append(f'{i}: контроль до ремонта')
        if tr=='repair':
            r=find(c['repairs'],lambda x:x['id']==s.get('param'))
            if not r or not node_ok or not repair_allowed(r,s.get('node')): e.append(f'{i}: ремонт')
            elif not fault or fault['fixedBy']!=s['param']: e.append(f'{i}: ремонт не устраняет')
            rep=True
        if tr=='choose_cause':
            cs=s.get('causes') or []
            if not(2<=len(cs)<=3) or sum(1 for x in cs if x.get('correct'))!=1 or any(not (x.get('text') or '').strip() for x in cs): e.append(f'{i}: причины')
        if tr=='complete' and i!=len(st)-1: e.append(f'{i}: complete не последний')
    return e
ok=True
for rel in ['Assets/StreamingAssets/CarDiagnosis/orders.json','Assets/Diagnoz/Resources/CarDiagnosis/DefaultCatalog.json',
            'CatalogExamples/orders_base.json','CatalogExamples/orders_extended.json']:
    c=json.load(open(os.path.join(W,rel),encoding='utf-8')); e=validate(c)
    # прохождение по правилам: время и успех
    first=c['orders'][0]; fault=find(c['faults'],lambda f:f['id']==first['faultId']); spent=0; fixed=False; checked=False; reps=0
    for s in c['tutorial']['steps']:
        if s['trigger'] in('check','control_check'):
            spent+=find(c['checks'],lambda x:x['id']==s['param'])['cost']
            if reps and s['node']==last: checked=True
        if s['trigger']=='repair':
            spent+=find(c['repairs'],lambda x:x['id']==s['param'])['cost']; reps+=1; last=s['node']; checked=False
            fixed = fixed or s['param']==fault['fixedBy']
    success = fixed and checked and spent<=first['timeBudget']
    print(f"{rel}: ошибок {len(e)}, шагов {len(c['tutorial']['steps'])}, время {spent}/{first['timeBudget']}, успех {success}")
    ok &= not e and success
base=json.load(open(os.path.join(W,'Assets/StreamingAssets/CarDiagnosis/orders.json'),encoding='utf-8'))
def mut(f): c=copy.deepcopy(base); f(c); return c
st=lambda c,t: next(s for s in c['tutorial']['steps'] if s['trigger']==t)
bad={'trigger':lambda c:c['tutorial']['steps'][0].update(trigger='jump'),
     'orderId':lambda c:c['tutorial'].update(orderId='order_02_intermittent'),
     'ремонт':lambda c:st(c,'repair').update(param='clean_terminals'),
     'узел':lambda c:st(c,'select_node').update(param='turbo'),
     'причины':lambda c:[x.update(correct=False) for x in st(c,'choose_cause')['causes']],
     'complete':lambda c:c['tutorial']['steps'][0].update(trigger='complete'),
     'текст':lambda c:c['tutorial']['steps'][1].update(text=''),
     'пусто':lambda c:c['tutorial'].update(steps=[])}
for k,f in bad.items():
    r=validate(mut(f)); print(f"  ошибочные данные «{k}»: обучение выключено = {bool(r)}"); ok&=bool(r)
print("ИТОГ:", "OK" if ok else "FAIL")
