# Mark II: привязка узлов каталога к деталям модели и тексты про массу на блоке двигателя. Повторный запуск безопасен.
import json, os, sys
W = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
FILES = ['Assets/StreamingAssets/CarDiagnosis/orders.json', 'Assets/Diagnoz/Resources/CarDiagnosis/DefaultCatalog.json',
         'CatalogExamples/orders_base.json', 'CatalogExamples/orders_extended.json', 'CatalogExamples/orders_tire_first.json']
PARTS = {
    'battery':    (['Battery', 'Battery_TerminalPlus', 'Battery_TerminalMinus'], ['Battery_Tray']),
    'alternator': (['Alternator'], ['Belt']),
    'engine':     (['Engine_Block'], []),
    'brakes':     (['Brake_Booster', 'Master_Cylinder', 'Brake_Fluid_Reservoir'], []),
}
HINT_ENGINE = 'Провод массы от аккумулятора крепится к блоку двигателя.'
GROUND_TEXT = 'Провод массы в месте крепления к блоку двигателя окислен, наконечник ослаблен. Через такой контакт стартеру не хватает тока.'
GROUND_FIXED = 'Провод массы на блоке двигателя зачищен и затянут, окислов нет.'
GROUND_MM = 'При прокрутке стартера показания на блоке двигателя нестабильны. Похоже на плохой контакт в цепи массы.'
GROUND_MM_FIXED = 'Показания на блоке двигателя стабильны.'
OPEN_DIAG = 'Наведите курсор на подсвеченный капот и нажмите левую кнопку мыши: капот откроется.'
for rel in FILES:
    path = os.path.join(W, rel)
    d = json.load(open(path, encoding='utf-8'))
    for n in d['nodes']:
        if n['id'] in PARTS:
            n['parts'], n['highlightParts'] = PARTS[n['id']]
        if n['id'] == 'engine' and n.get('hint'):
            n['hint'] = HINT_ENGINE
    for f in d['faults']:
        for o in f['observations']:
            if f['id'] == 'poor_contact' and o['checkId'] == 'inspect_contacts' and o['nodeId'] == 'battery':
                o['part'] = 'Battery_TerminalMinus'
            if f['id'] == 'bad_ground' and o['nodeId'] == 'engine':
                o['part'] = 'Engine_Block'
                if o['checkId'] == 'inspect_contacts': o['text'], o['fixedText'] = GROUND_TEXT, GROUND_FIXED
                if o['checkId'] == 'multimeter': o['text'], o['fixedText'] = GROUND_MM, GROUND_MM_FIXED
    t = d.get('tireService')
    if t is not None:
        t.update(wheelNode='Wheel_FL', tireNode='Tire_FL', winterTireNode='Tire_FL_Winter', removableNodes=['Tire_FL', 'Wheel_Rim_FL'])
    tut = d.get('tutorial')
    if tut:
        for s in tut['steps']:
            if s['trigger'] == 'open_diagnostics': s['text'] = OPEN_DIAG
    json.dump(d, open(path, 'w', encoding='utf-8'), ensure_ascii=False, indent=2); open(path, 'a').write('\n')
    print('ok', rel)
