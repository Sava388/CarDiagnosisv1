# sources.md — этапы 1–5 и итоговая сборка

Модель построена вручную из собственных примитивов (сечения, лофты, тела вращения, коробки со скруглением, трубы по сплайну) на Python + numpy. Чужие 3D-модели не копировались и не использовались как геометрия.

Файл jzx100-mark2.stl, присланный пользователем, — чужая модель с тюнингом (антикрыло). Его геометрия не использовалась ни на одном этапе. На этапе 1 один раз был построен его силуэт для сравнения пропорций, без переноса точек или поверхностей. На этапах 2–5 и при сборке GLB этот файл не открывался. Передние фары и решётка из него не брались.

## Этап 1 — кузов
- Drom, Toyota Mark II 2.5 Grande 09.1996–07.1998 (габариты, база, колея, клиренс, шины): https://www.drom.ru/catalog/toyota/mark_ii/31843/
- KimuraCars, каталог Mark II: https://kimuracars.com/autocatalog/toyota/mark+ii/14644/
- Toyota 75 years, E-JZX100 Grande G: https://www.toyota-global.com/company/history_of_toyota/75years/vehicle_lineage/car/id60013052/index.html
- Wikiwand, Toyota Mark II: https://www.wikiwand.com/en/articles/Toyota_Mark_II
- JDM Buy Sell, JZX100: https://www.jdmbuysell.com/learn/toyota/mark-2/jzx100/
- Ate Up With Motor, японские 4-дверные хардтопы: https://ateupwithmotor.com/model-histories/japanese-four-door-hardtops/2/
- JDM Restoration, накладки B-стойки: https://jdm-restoration.com/collections/exterior
- Drive2, хардтоп — безрамные стёкла: https://www.drive2.ru/l/614614906372642138/
- Блок предохранителей слева рядом с АКБ: https://vsepredohraniteli.ru/toyota/mark-2-100.html ; https://www.autopapyrus.ru/catalog/toyota/mark2/guides/gde-naiti-i-kak-chitat-skhemu-elektroprovodki/
- Amayama, период рестайлинга: https://www.amayama.com/en/catalogs/toyota/mark-ii/8-sedan-right-x100-1998-r-2357
- Фото Mark II X100 сзади (auto.ru), присланное пользователем.

## Этап 2 — колёса и тормоза
- Разболтовка 5×114,3, ЦО 60,1, диск 6J×15 ET50: https://razboltovka.ru/pcd/toyota/mark-ii/20i-gx100-viii-x100
- Шины 195/65 R15, диск 6J×15 ET50: https://azov-tek.ru/razmer-koles/toyota/mark-2/1998.html
- Передний диск Ø275, вентилируемый, толщина 25, высота 48 (Trialli DF 190114): https://trialli.ru/catalogue/tormoznaya-sistema/diskovaya-tormoznaya-sistema/diski-tormoznye/disk-tormoznoy-dlya-avtomobiley-toyota-mark-ii-chaser-cresta-x100-96-peredniy-d-275-df-190114/
- Задний диск Ø291 (Trialli DF 190117): https://trialli.ru/catalogue/tormoznaya-sistema/diskovaya-tormoznaya-sistema/diski-tormoznye/disk-tormoznoy-dlya-avtomobiley-toyota-mark-ii-x90-92-x100-96-zadniy-d-291-df-190117/
- Задний диск JNBK RN1487 (наружный Ø291, барабан Ø176): https://www.jnbk-brakes.com/catalogue/cars/brake/473151/RN1487
- Номинальная толщина заднего диска 10 мм: https://www.drive2.ru/l/1727068/

## Этап 3 — подкапотное
- 1JZ-GE: диаметр 86, ход 71,5, рядная 6: https://www.engine-specs.net/toyota/1jz-ge.html
- Drom, двигатель 1JZ-GE: https://www.drom.ru/catalog/toyota/engine/1jz-ge/
- Масса ~210 кг: https://4vezde.com/enginelist/toyota/toyota-1jz-ge/
- Габарит 1JZ-GTE 682×578×646 (слабый источник, только порядок величины): https://www.alibaba.com/product-insights/1jz-gte-vvti-engine.html
- Расположение блока предохранителей (см. этап 1).

## Этап 4 — трансмиссия, подвеска, выхлоп
- Drom, комплектация 2.5 Grande (подвеска спереди и сзади на двойных поперечных рычагах, без заднего стабилизатора, бак 70 л, 4AT): https://www.drom.ru/catalog/toyota/mark_ii/31843/
- АКПП A340E (A04A) для JZX100 с 1JZ-GE: https://evomotus.ru/akpp-a340e-a04a-na-1jzge-toyota-mark-ii-jzx100-toyota-mark-2/
- Каталог АКПП 35000-2C340: https://baza.drom.ru/oem/350002C340/
- Расшифровка шильдика (A340E): https://www.drive2.ru/l/7672065/
- Геометрия всех узлов этапа 4 построена вручную из примитивов (тела вращения, трубы по сплайну, скруглённые боксы) в chassis.py. Чужие 3D-модели не использовались; присланный STL другого автора не открывался как источник геометрии.
- Drom, 2.5 Grande, нет заднего стабилизатора: поэтому Stabilizer_Rear удалён из набора в финале (тот же источник): https://www.drom.ru/catalog/toyota/mark_ii/31843/

## Этап 5 — салон
- Справочных размеров салона не найдено. Все формы и положения — оценка по габаритам кузова (Drom, см. этап 1) и по общему устройству хардтопа (правый руль, АКПП с селектором на консоли).
- Геометрия салона построена вручную в interior.py: профили сечений с вырезами (ear clipping), выдавленные по Y, параметрические сетки подушек и спинок, тор обода, трубы спиц. Чужие модели не использовались.

## Итоговая сборка
- Формат glTF 2.0 (GLB) записан собственным кодом на numpy + json по спецификации Khronos: https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html
- Материалы PBR metallic-roughness заданы вручную (оценка значений).
