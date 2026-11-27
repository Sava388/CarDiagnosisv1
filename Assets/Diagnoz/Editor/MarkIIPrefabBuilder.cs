using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CarDiagnosis.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Diagnoz.Editor
{
    // Mark II: сборка префаба Toyota Mark II X100 из FBX и замена машины в сцене мастерской.
    // Старая машина Car_SedanStudy не удаляется, а выключается: «Revert to Old Car» возвращает её.
    // Имена узлов и pivot берутся из CarModelMarkII (= assembly_nodes.md), детали заказов — из orders.json.
    public static class MarkIIPrefabBuilder
    {
        public const string ModelPath = "Assets/Diagnoz/Art/MarkII/Mark2.fbx";
        public const string PrefabFolder = "Assets/Diagnoz/Prefabs/MarkII";
        public const string PrefabPath = PrefabFolder + "/Car_MarkII.prefab";
        private const string MaterialFolder = PrefabFolder + "/Materials";
        private const string ScenePath = "Assets/Diagnoz/Generated/Workshop_RC2/Diagnoz_Workshop.unity";
        private const string OldCarName = "Car_SedanStudy";
        private const string NewCarName = "Car_MarkII";
        private const string LayerName = "DiagnozInteractive";
        private const int PropLayer = 2;              // Ignore Raycast: блокирует ходьбу, не перекрывает луч взаимодействия
        private const float PivotTolerance = .02f;    // 2 см
        private const string Title = "Car Diagnosis — Mark II";
        // Ожидаемые габариты Toyota Mark II X100: X — ширина, Y — высота от земли, Z — длина. Допуск 5 %.
        private static readonly Vector3 ExpectedSize = new Vector3(1.755f, 1.400f, 4.760f);
        private const float SizeTolerance = .05f;
        // Капот должен лежать с этой стороны Z относительно Trunk_Lid (true — с положительной).
        private const bool HoodTowardPositiveZ = true;
        private const string ReversedMenuLabel = "Build MarkII Prefab (allow reversed)";
        private static bool allowReversedOnce;

        // Поправка поворота дочернего объекта «Model» (корень Car_MarkII остаётся без поворота).
        // rootCorrectionEuler — первый кандидат при переборе; по умолчанию (90, 0, 0). Остальные — в фиксированном порядке ниже.
        // Билдер сам выбирает первого кандидата, который даёт нужные габариты, нос по +Z и крышу выше колёс (меню и EditorPrefs не нужны).
        public static Vector3 rootCorrectionEuler = new Vector3(90f, 0f, 0f);
        private static readonly Vector3[] CorrectionOrder =
        {
            new Vector3(90f, 0f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(90f, 0f, 180f), new Vector3(-90f, 0f, 180f),
            // Добавлены сверх списка из задания: все четыре варианта выше вращают вокруг X на ±90 градусов и дают одинаковые
            // размеры по осям. Если модель из Blender уже стоит прямо (Forward -Z, Up Y), нужен вариант без поворота по X.
            new Vector3(0f, 0f, 0f), new Vector3(0f, 180f, 0f),
        };

        private static List<Vector3> Candidates()
        {
            var list = new List<Vector3> { rootCorrectionEuler };
            foreach (Vector3 v in CorrectionOrder) if (!list.Contains(v)) list.Add(v);
            return list;
        }

        // Явный флаг: собрать, даже если капот не с ожидаемой стороны Z. Флаг действует на одну сборку.
        [MenuItem("Tools/CarDiagnosis/" + ReversedMenuLabel)]
        public static void BuildPrefabAllowReversedMenu()
        {
            allowReversedOnce = true;
            try { BuildPrefabMenu(); } finally { allowReversedOnce = false; }
        }

        [MenuItem("Tools/CarDiagnosis/Build MarkII Prefab")]
        public static void BuildPrefabMenu()
        {
            try { BuildPrefab(); }
            catch (Exception ex) { Debug.LogException(ex); Dialog("Сборка остановлена из-за исключения:\n" + ex.Message + "\n\nПодробности в Console."); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        private static void BuildPrefab()
        {
            if (Shader.Find("Universal Render Pipeline/Lit") == null)
            { Dialog("Не найден шейдер Universal Render Pipeline/Lit. Дождитесь импорта URP и повторите."); return; }

            GameObject model = SelectedModel() ?? AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Dialog("Не найдена модель.\n\nПоложите FBX в " + ModelPath +
                    " или выделите импортированную модель в окне Project и запустите команду снова.");
                return;
            }
            string modelPath = AssetDatabase.GetAssetPath(model);

            List<string> catalogErrors = new List<string>();
            CatalogData catalog = ReadCatalog(catalogErrors);
            if (catalog == null) { Fail("Каталог заказов не прочитан", catalogErrors); return; }

            int layer = EnsureLayer();
            if (layer < 0) return;

            var warnings = new List<string>();
            GameObject root = new GameObject(NewCarName);
            try
            {
                EditorUtility.DisplayProgressBar(Title, "Создание экземпляра модели", .1f);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = "Model";
                inst.transform.SetParent(root.transform, false);
                inst.transform.localPosition = Vector3.zero; inst.transform.localScale = Vector3.one;
                // Корень Car_MarkII без поворота; поправка применяется к дочернему объекту модели после выбора варианта (шаг 2).
                inst.transform.localRotation = Quaternion.identity;

                RemoveCamerasAndLights(inst, warnings);

                // 1. Все узлы из assembly_nodes.md, без повторов имён.
                var missing = new List<string>(); var dups = new List<string>();
                Dictionary<string, Transform> found = CarPartMap.Collect(inst.transform, CarModelMarkII.Nodes, missing, dups);
                if (missing.Contains(CarModelMarkII.Root) && !found.ContainsKey(CarModelMarkII.Root))
                {
                    // Unity сливает единственный корневой узел FBX с объектом модели (имя файла вместо «Car»).
                    found[CarModelMarkII.Root] = inst.transform; missing.Remove(CarModelMarkII.Root);
                }
                if (missing.Count > 0 || dups.Count > 0)
                {
                    var e = new List<string>();
                    foreach (string m in missing) e.Add("нет узла «" + m + "» (ожидаемый родитель «" + CarModelMarkII.ParentOf(m) + "»)");
                    foreach (string d in dups) e.Add("имя «" + d + "» встречается несколько раз");
                    Fail("В модели " + modelPath + " не совпадают имена узлов с assembly_nodes.md (" + missing.Count +
                        " не найдено, " + dups.Count + " повторов). Переименуйте объекты в Blender и экспортируйте FBX заново", e);
                    return;
                }
                Transform winterOwn = FindByName(inst.transform, CarModelMarkII.GeneratedWinterTire);

                // 2. Выбор поправки поворота по габаритам. Всё считается математически: объекты в сцене не поворачиваются.
                // Для каждого меша: углы sharedMesh.bounds (8 штук) * матрица меша относительно модели * поправка. Затем общий AABB.
                // Участвуют только Body_Shell, бамперы и колёса; Hood, Trunk_Lid и двери (могут быть повёрнуты) не учитываются.
                // Hood и Trunk_Lid берутся отдельно, только чтобы определить, с какой стороны Z нос машины.
                foreach (string panel in new[] { "Hood", "Trunk_Lid", "Door_FL", "Door_FR", "Door_RL", "Door_RR" })
                {
                    float ang = Quaternion.Angle(found[panel].rotation, found["Body_Shell"].rotation);
                    if (ang > 1f)
                        warnings.Add(panel + " повёрнут на " + ang.ToString("0") + " градусов относительно Body_Shell. Сбросьте его поворот в Blender " +
                            "(закрытое положение, Apply Rotation) и экспортируйте заново: иначе закрытым будет считаться текущее положение.");
                }
                int skipped = 0;
                List<MeshRef> shellM = MeshesOf(inst.transform, new[] { found["Body_Shell"] }, ref skipped);
                List<MeshRef> bfM = MeshesOf(inst.transform, new[] { found["Bumper_Front"] }, ref skipped);
                List<MeshRef> brM = MeshesOf(inst.transform, new[] { found["Bumper_Rear"] }, ref skipped);
                var wheelNodes = new List<Transform>();
                foreach (KeyValuePair<string, Vector3> w in CarModelMarkII.WheelPivots) wheelNodes.Add(found[w.Key]);
                List<MeshRef> wheelM = MeshesOf(inst.transform, wheelNodes, ref skipped);
                int ignored = 0;
                List<MeshRef> hoodM = MeshesOf(inst.transform, new[] { found["Hood"] }, ref ignored);
                List<MeshRef> trunkM = MeshesOf(inst.transform, new[] { found["Trunk_Lid"] }, ref ignored);
                var hullM = new List<MeshRef>(); hullM.AddRange(shellM); hullM.AddRange(bfM); hullM.AddRange(brM); hullM.AddRange(wheelM);
                Debug.Log("Mark II: габарит считается по деталям (" + (3 + wheelNodes.Count) + "): Body_Shell, Bumper_Front, Bumper_Rear, " +
                    string.Join(", ", wheelNodes.Select(t => t.name)) + ". Мешей в расчёте: " + hullM.Count + " (Body_Shell " + shellM.Count +
                    ", бамперы " + (bfM.Count + brM.Count) + ", колёса " + wheelM.Count + "). Рендереров без MeshFilter/меша пропущено: " + skipped +
                    ". Не учитываются Hood, Trunk_Lid и двери (мешей Hood+Trunk_Lid только для проверки носа: " + (hoodM.Count + trunkM.Count) + ").");
                if (hullM.Count == 0 || shellM.Count == 0 || wheelM.Count == 0)
                { Fail("В расчёте габарита нет мешей (Body_Shell " + shellM.Count + ", колёса " + wheelM.Count + ")", null); return; }
                if (hoodM.Count == 0 || trunkM.Count == 0)
                { Fail("У Hood или Trunk_Lid нет мешей (MeshFilter)", null); return; }

                Matrix4x4 Place(Vector3 euler) => Matrix4x4.TRS(inst.transform.localPosition, Quaternion.Euler(euler), inst.transform.localScale);
                AabbInRoot(hullM, Place(Vector3.zero), out Bounds beforeB);
                Debug.Log("Mark II: bounds ДО поправки (модель как импортирована): размер " + V3(beforeB.size) + ", min " + V3(beforeB.min) + ", max " + V3(beforeB.max));

                var fits = new List<Fit>();
                foreach (Vector3 cand in Candidates())
                {
                    Matrix4x4 m = Place(cand);
                    var f = new Fit { euler = cand };
                    AabbInRoot(hullM, m, out f.hull); AabbInRoot(shellM, m, out f.shell); AabbInRoot(wheelM, m, out f.wheels);
                    AabbInRoot(hoodM, m, out f.hood); AabbInRoot(trunkM, m, out f.trunk);
                    f.sizeOk = SizeMatches(f.hull.size);
                    f.roofOk = f.shell.max.y > f.wheels.max.y && f.shell.center.y > f.wheels.center.y;
                    f.hoodPositive = f.hood.center.z > f.trunk.center.z;
                    f.noseOk = f.hoodPositive == HoodTowardPositiveZ;
                    fits.Add(f);
                }
                var table = new List<string>();
                table.Add("Ожидается: X = " + M(ExpectedSize.x) + ", Y = " + M(ExpectedSize.y) + ", Z = " + M(ExpectedSize.z) + " м, допуск 5 %");
                foreach (Fit f in fits) table.Add(f.Line());
                Debug.Log("Mark II: перебор поправки поворота (таблица)\n" + string.Join("\n", table));

                Fit chosen = fits.FirstOrDefault(f => f.sizeOk && f.roofOk && f.noseOk);
                if (chosen == null && allowReversedOnce)
                {
                    chosen = fits.FirstOrDefault(f => f.sizeOk && f.roofOk);
                    if (chosen != null)
                        warnings.Add("Машина развёрнута задом вперёд (Hood на отрицательной стороне Z), собрано по явному флагу «" + ReversedMenuLabel + "», поправка " + E(chosen.euler) + ".");
                }
                if (chosen == null)
                {
                    var why = new List<string>(table);
                    Fit near = fits.OrderBy(f => SizeError(f.hull.size)).First();
                    if (!fits.Any(f => f.sizeOk))
                    {
                        why.Add("Ни один вариант не даёт габарит 1,755 x 1,400 x 4,760 м. Ближайший по размерам: " + E(near.euler) + " (" + V3(near.hull.size) + ").");
                        why.Add("Масштаб модели: размер до поправки " + V3(beforeB.size) + ". Если все три значения в разы отличаются от ожидаемых, проверьте Scale Factor = 1, Convert Units и Apply Scale в Blender.");
                    }
                    else if (!fits.Any(f => f.sizeOk && f.roofOk))
                        why.Add("Габарит подходит у " + E(fits.First(f => f.sizeOk).euler) + ", но верх Body_Shell не выше колёс (машина перевёрнута). Проверьте поворот в Blender.");
                    else
                        why.Add("Габарит и крыша подходят у " + E(fits.First(f => f.sizeOk && f.roofOk).euler) + ", но капот (Hood) лежит на отрицательной стороне Z относительно Trunk_Lid: " +
                            "машина развёрнута задом вперёд. Модель автоматически не разворачивается. Исправьте направление в Blender " +
                            "(Forward -Z, Up Y, капот к +Z) или запустите Tools > CarDiagnosis > " + ReversedMenuLabel + ".");
                    Fail("Ни один вариант поправки поворота не подходит. Префаб не создан", why);
                    return;
                }
                Vector3 correction = chosen.euler;
                inst.transform.localRotation = Quaternion.Euler(correction);
                Debug.Log("Mark II: выбрана поправка " + E(correction) + (fits.IndexOf(chosen) > 0 ? " (первая подходящая по порядку, предыдущие не прошли)" : " (первая в порядке)") +
                    ". Размер после поправки " + V3(chosen.hull.size) + ", min " + V3(chosen.hull.min) + ", max " + V3(chosen.hull.max) +
                    ". Hood Z = " + M(chosen.hood.center.z) + ", Trunk_Lid Z = " + M(chosen.trunk.center.z) + ", верх кузова Y = " + M(chosen.shell.max.y) + ", верх колёс Y = " + M(chosen.wheels.max.y));
                // Для сравнения: Renderer.bounds в мировых координатах после поворота (они в расчёте не используются).
                if (RendererBounds(found["Body_Shell"], out Bounds rbShell))
                    Debug.Log("Mark II: Renderer.bounds Body_Shell в мире (только для сравнения): размер " + V3(rbShell.size) +
                        "; ручной расчёт: " + V3(chosen.shell.size));
                warnings.Add("Выбрана поправка поворота модели " + E(correction) + ".");

                // Дальше используются те же ручные границы (корень Car_MarkII не повёрнут, мир = координаты корня).
                Matrix4x4 chosenM = Place(correction);
                AabbInRoot(shellM, chosenM, out Bounds body);
                AabbInRoot(bfM, chosenM, out Bounds bf);
                AabbInRoot(brM, chosenM, out Bounds br);
                Transform carNode = found[CarModelMarkII.Root];

                // 3. Pivot шарниров и колёс по assembly_nodes.md (допуск 2 см, ось X может быть отражена импортом).
                int mirrored = 0, direct = 0;
                var pivotIssues = new List<string>();
                var expected = CarModelMarkII.Hinges.Select(h => new KeyValuePair<string, Vector3>(h.Node, h.Pivot)).Concat(CarModelMarkII.WheelPivots);
                foreach (KeyValuePair<string, Vector3> kv in expected)
                {
                    Vector3 p = root.transform.InverseTransformPoint(found[kv.Key].position) - root.transform.InverseTransformPoint(carNode.position);
                    Vector3 m = new Vector3(-kv.Value.x, kv.Value.y, kv.Value.z);
                    if ((p - kv.Value).magnitude <= PivotTolerance) direct++;
                    else if ((p - m).magnitude <= PivotTolerance) mirrored++;
                    else pivotIssues.Add(kv.Key + ": pivot " + V(p) + ", по assembly_nodes.md " + V(kv.Value));
                }
                if (pivotIssues.Count > 0)
                    warnings.Add("Pivot не совпадает с assembly_nodes.md (допуск 2 см) — капот/двери могут вращаться не вокруг петель:\n  " + string.Join("\n  ", pivotIssues));
                if (mirrored > direct)
                    warnings.Add("Ось X отражена при импорте: Wheel_FL и Door_FL оказались справа (+X). Подписи «левая/правая» берутся из имён узлов.");

                // 4. Связь заказов с моделью.
                EditorUtility.DisplayProgressBar(Title, "Проверка деталей заказов", .3f);
                List<string> modelErrors = CarPartMap.ModelErrors(catalog,
                    n => found.ContainsKey(n) || (n == CarModelMarkII.GeneratedWinterTire));
                if (modelErrors.Count > 0) { Fail("Заказы ссылаются на детали, которых нет в модели", modelErrors); return; }

                // 5. Материалы: копии в Prefabs/MarkII/Materials (URP Lit), стекло прозрачное.
                EditorUtility.DisplayProgressBar(Title, "Материалы", .4f);
                EnsureFolder(PrefabFolder); EnsureFolder(MaterialFolder);
                var matCache = new Dictionary<Material, Material>();
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = OwnMaterial(mats[i], matCache, warnings);
                    r.sharedMaterials = mats;
                }
                Material selected = SaveMaterial("MarkII_Selected", m =>
                {
                    m.SetColor("_BaseColor", new Color(.99f, .74f, .13f)); m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", .4f);
                });

                // 6. Узлы диагностики: DiagnosticNode + простые BoxCollider по мешам деталей.
                EditorUtility.DisplayProgressBar(Title, "Узлы диагностики", .5f);
                var keepDynamic = new HashSet<Transform>();
                Transform diag = Child(root.transform, "DiagNodes");
                int colliderCount = 0;
                foreach (NodeDef n in catalog.nodes ?? new NodeDef[0])
                {
                    if (n == null || !CarPartMap.HasParts(n)) continue;
                    GameObject g = Child(diag, "Node_" + n.id).gameObject; g.layer = layer;
                    var renderers = new List<Renderer>();
                    foreach (string p in CarPartMap.PartsOf(n))
                    {
                        renderers.AddRange(found[p].GetComponentsInChildren<Renderer>(true));
                        MarkSubtree(found[p], keepDynamic);
                    }
                    foreach (string p in n.parts)
                        foreach (MeshFilter mf in found[p].GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (mf.sharedMesh == null) continue;
                            GameObject hit = new GameObject("Hit_" + mf.name) { layer = layer };
                            hit.transform.SetParent(g.transform, false);
                            hit.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                            hit.transform.localScale = mf.transform.lossyScale;
                            BoxCollider box = hit.AddComponent<BoxCollider>();
                            Bounds mb = mf.sharedMesh.bounds;
                            box.center = mb.center;
                            box.size = Vector3.Max(mb.size, Vector3.one * .02f);
                            colliderCount++;
                        }
                    NodeKind kind = Enum.TryParse(n.id, true, out NodeKind k) ? k : NodeKind.Battery;
                    DiagnosticNode node = g.AddComponent<DiagnosticNode>();
                    node.Configure(kind, string.IsNullOrEmpty(n.name) ? n.id : n.name, renderers.ToArray(), selected);
                    node.SetId(n.id);
                }

                // 7. Капот, багажник, двери: CarOpenable с автоматическим выбором знака угла.
                EditorUtility.DisplayProgressBar(Title, "Капот, багажник и двери", .6f);
                var openables = new List<CarOpenable>();
                CarOpenable hood = null;
                Vector3 carCenter = body.center;
                foreach (HingeSpec h in CarModelMarkII.Hinges)
                {
                    Transform part = found[h.Node];
                    MarkSubtree(part, keepDynamic);
                    CarOpenable o = part.gameObject.AddComponent<CarOpenable>();
                    Vector3 worldAxis = h.Vertical ? Vector3.up : Vector3.right;
                    Vector3 localAxis = Quaternion.Inverse(part.rotation) * worldAxis;
                    o.Configure(part, h.Label, localAxis, h.Angle, h.Node != "Hood");
                    float sign = ChooseSign(o, part, h, carCenter, warnings);
                    o.Configure(part, h.Label, localAxis, sign * h.Angle, h.Node != "Hood");
                    openables.Add(o);
                    if (h.Node == "Hood") { hood = o; continue; }
                    // Щелчок по двери/багажнику: триггер по габариту детали, поворачивается вместе с ней.
                    Bounds lb = LocalBounds(part);
                    GameObject t = new GameObject("Point_Open");
                    t.transform.SetParent(part, false);
                    BoxCollider tc = t.AddComponent<BoxCollider>();
                    tc.isTrigger = true; tc.center = lb.center; tc.size = lb.size + Vector3.one * .03f;
                    t.AddComponent<WorkshopInteractable>().Configure(WorkshopPoint.CarOpenable);
                    keepDynamic.Add(t.transform);
                }

                // 8. Точка осмотра над капотом (в закрытом положении).
                RendererBounds(found["Hood"], out Bounds hb);
                Point(root.transform, "Point_InspectCar", WorkshopPoint.InspectCar,
                    new Vector3(hb.center.x, (hb.min.y - .22f + hb.max.y + .1f) / 2f, hb.center.z),
                    new Vector3(hb.size.x * .96f, hb.max.y + .1f - (hb.min.y - .22f), hb.size.z));

                // 9. Обслуживаемое колесо: Tire_FL + Wheel_Rim_FL переносятся в ServiceWheel_FL (поза сохраняется).
                EditorUtility.DisplayProgressBar(Title, "Колесо FL", .7f);
                Transform wheelPivot = found["Wheel_FL"];
                Transform slot = Child(root.transform, "WheelSlot_FL");
                slot.position = wheelPivot.position; slot.rotation = root.transform.rotation;
                Transform holder = Child(slot, CarModelMarkII.ServiceWheelHolder);
                TireServiceDef tire = catalog.tireService;
                string[] removable = tire != null && tire.removableNodes != null && tire.removableNodes.Length > 0
                    ? tire.removableNodes : new[] { "Tire_FL", "Wheel_Rim_FL" };
                foreach (string p in removable) found[p].SetParent(holder, true);
                Transform summer = found[tire != null && !string.IsNullOrEmpty(tire.tireNode) ? tire.tireNode : "Tire_FL"];
                GameObject winter;
                if (winterOwn != null) { winterOwn.SetParent(holder, true); winter = winterOwn.gameObject; }
                else
                {
                    winter = Object.Instantiate(summer.gameObject, holder);
                    winter.name = CarModelMarkII.GeneratedWinterTire;
                    winter.transform.SetPositionAndRotation(summer.position, summer.rotation);
                    winter.transform.localScale = summer.localScale;
                    var winterCache = new Dictionary<Material, Material>();
                    foreach (Renderer r in winter.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = WinterMaterial(mats[i], winterCache);
                        r.sharedMaterials = mats;
                    }
                    warnings.Add("Tire_FL_Winter нет в модели: создана копия Tire_FL с тёмным материалом. Надпись на колесе добавляет «Use MarkII in Workshop Scene».");
                }
                winter.SetActive(false);
                MarkSubtree(holder, keepDynamic);
                float outward = Mathf.Sign(root.transform.InverseTransformPoint(slot.position).x - carCenter.x);
                Point(root.transform, "Point_Wheel", WorkshopPoint.WheelSlot,
                    root.transform.InverseTransformPoint(slot.position) + new Vector3(.06f * outward, .02f, 0), new Vector3(.40f, .70f, .72f));

                // 10. Габарит для ходьбы (кузов + бамперы), на слое Ignore Raycast.
                Bounds hull = body; hull.Encapsulate(bf); hull.Encapsulate(br);
                float top = Mathf.Max(hull.max.y, 1.3f);
                GameObject blocker = new GameObject("CarBlocker") { layer = PropLayer };
                blocker.transform.SetParent(root.transform, false);
                blocker.transform.localPosition = new Vector3(hull.center.x, top / 2f, hull.center.z);
                blocker.AddComponent<BoxCollider>().size = new Vector3(hull.size.x + .06f, top, hull.size.z + .04f);

                // 11. Производительность: статичный батчинг для неподвижных частей, без теней у мелочи снизу и в салоне.
                EditorUtility.DisplayProgressBar(Title, "Статичный батчинг и тени", .8f);
                int staticCount = 0, noShadow = 0;
                foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (keepDynamic.Contains(t)) continue;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                    if (t.GetComponent<Renderer>() != null) staticCount++;
                }
                foreach (string g in CarModelMarkII.NoShadowGroups)
                    foreach (Renderer r in found[g].GetComponentsInChildren<Renderer>(true))
                    { r.shadowCastingMode = ShadowCastingMode.Off; noShadow++; }

                // 12. Реестр деталей и шарниры.
                var registryMap = new Dictionary<string, Transform>(found);
                registryMap[CarModelMarkII.ServiceWheelHolder] = holder;
                registryMap[CarModelMarkII.GeneratedWinterTire] = winter.transform;
                root.AddComponent<CarPartRegistry>().Configure("Toyota Mark II X100", registryMap);
                root.AddComponent<VehicleRig>().Configure(hood, openables.ToArray());

                // 13. Сохранение префаба.
                EditorUtility.DisplayProgressBar(Title, "Сохранение префаба", .9f);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) { Fail("Не удалось сохранить " + PrefabPath, null); return; }

                long tris = 0;
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && mf.gameObject != winter && !mf.transform.IsChildOf(winter.transform))
                        for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3;
                var sb = new StringBuilder();
                sb.Append("Префаб сохранён: ").Append(PrefabPath).Append('\n');
                sb.Append("Поправка поворота модели: ").Append(E(correction)).Append(", габарит ").Append(V3(chosen.hull.size)).Append(" м").Append('\n');
                sb.Append("Узлов в реестре: ").Append(registryMap.Count).Append(", треугольников: ").Append(tris).Append('\n');
                sb.Append("Коллайдеров деталей: ").Append(colliderCount).Append(", открываемых частей: ").Append(openables.Count).Append('\n');
                sb.Append("Static batching: ").Append(staticCount).Append(" мешей, без теней: ").Append(noShadow).Append('\n');
                if (warnings.Count > 0) sb.Append("\nПредупреждения (").Append(warnings.Count).Append("), полный текст в Console:\n- ").Append(string.Join("\n- ", warnings.Take(6)));
                foreach (string w in warnings) Debug.LogWarning("Mark II: " + w);
                Debug.Log("Mark II: " + sb);
                Dialog(sb + "\n\nДальше: Tools > CarDiagnosis > Use MarkII in Workshop Scene.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ---------------------------------------------------------------- Use / Revert

        [MenuItem("Tools/CarDiagnosis/Use MarkII in Workshop Scene")]
        public static void UseMarkIIMenu()
        {
            try { UseMarkII(); }
            catch (Exception ex) { Debug.LogException(ex); Dialog("Замена остановлена из-за исключения:\n" + ex.Message); }
        }

        [MenuItem("Tools/CarDiagnosis/Revert to Old Car (SedanStudy)")]
        public static void RevertMenu()
        {
            try { Revert(); }
            catch (Exception ex) { Debug.LogException(ex); Dialog("Откат остановлен из-за исключения:\n" + ex.Message); }
        }

        private static void UseMarkII()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Dialog("Нет " + PrefabPath + ". Сначала выполните Tools > CarDiagnosis > Build MarkII Prefab."); return; }
            if (!OpenWorkshop()) return;
            GameObject old = FindInScene(OldCarName);
            if (old == null) { Dialog("В сцене нет " + OldCarName + ". Пересоздайте сцену: Tools > Diagnoz > Create Workshop Scene (RC2)."); return; }
            GameObject previous = FindInScene(NewCarName);
            if (previous != null) Object.DestroyImmediate(previous);

            GameObject car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.transform.parent);
            car.name = NewCarName;
            car.transform.localPosition = old.transform.localPosition;
            car.transform.localRotation = old.transform.localRotation;
            car.transform.localScale = Vector3.one;
            old.SetActive(false);

            Transform slot = car.transform.Find("WheelSlot_FL");
            Transform holder = slot != null ? slot.Find(CarModelMarkII.ServiceWheelHolder) : null;
            CarPartRegistry registry = car.GetComponent<CarPartRegistry>();
            Transform summer = registry != null ? registry.Find("Tire_FL") : null;
            Transform winter = registry != null ? registry.Find(CarModelMarkII.GeneratedWinterTire) : null;
            if (slot == null || holder == null || summer == null || winter == null)
            { Dialog("В префабе нет WheelSlot_FL/ServiceWheel_FL или шин. Пересоберите префаб."); return; }

            // Подставка под порог — копия старой, за колесом.
            Transform oldStand = old.transform.Find("AxleStand");
            GameObject stand = null;
            if (oldStand != null)
            {
                stand = Object.Instantiate(oldStand.gameObject, car.transform);
                stand.name = "AxleStand";
                Vector3 s = slot.localPosition;
                stand.transform.localPosition = new Vector3(s.x * .987f, 0, s.z + .46f);
                stand.transform.localRotation = Quaternion.identity;
                stand.SetActive(false);
            }

            WheelServiceView view = FindAll<WheelServiceView>().FirstOrDefault();
            TMP_FontAsset font = null;
            if (view != null)
            {
                var so = new SerializedObject(view);
                TMP_Text tag = so.FindProperty("tireTag").objectReferenceValue as TMP_Text;
                font = tag != null ? tag.font : null;
                so.FindProperty("wheel").objectReferenceValue = holder;
                so.FindProperty("carSlot").objectReferenceValue = slot;
                so.FindProperty("summerTire").objectReferenceValue = summer.gameObject;
                so.FindProperty("winterTire").objectReferenceValue = winter.gameObject;
                so.FindProperty("axleStand").objectReferenceValue = stand;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("Mark II: WheelServiceView не найден, колесо не привязано.");

            AddWinterMark(winter, slot, car.transform, font);
            BindBatteryNode(car.transform.Find("DiagNodes/Node_battery"));

            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            Dialog("В сцене включён " + NewCarName + ", " + OldCarName + " выключен (не удалён).\n" +
                "Откат: Tools > CarDiagnosis > Revert to Old Car (SedanStudy).\n\n" +
                "Внимание: команда Tools > Diagnoz > Create Workshop Scene (RC2) > «Пересоздать» создаёт сцену заново со старой машиной; после неё замену нужно повторить.");
        }

        private static void Revert()
        {
            if (!OpenWorkshop()) return;
            GameObject old = FindInScene(OldCarName);
            if (old == null) { Dialog("В сцене нет " + OldCarName + ". Откатывать не к чему — пересоздайте сцену генератором RC2."); return; }
            GameObject car = FindInScene(NewCarName);
            if (car != null) Object.DestroyImmediate(car);
            old.SetActive(true);
            Transform slot = old.transform.Find("WheelSlot_FL");
            Transform wheel = slot != null ? slot.Find("Wheel_L_Front") : null;
            WheelServiceView view = FindAll<WheelServiceView>().FirstOrDefault();
            if (view != null && wheel != null)
            {
                var so = new SerializedObject(view);
                so.FindProperty("wheel").objectReferenceValue = wheel;
                so.FindProperty("carSlot").objectReferenceValue = slot;
                so.FindProperty("summerTire").objectReferenceValue = wheel.Find("Tire_summer")?.gameObject;
                so.FindProperty("winterTire").objectReferenceValue = wheel.Find("Tire_winter")?.gameObject;
                Transform stand = old.transform.Find("AxleStand");
                so.FindProperty("axleStand").objectReferenceValue = stand != null ? stand.gameObject : null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("Mark II: колесо старой машины или WheelServiceView не найдены, привязку колеса проверьте вручную.");
            BindBatteryNode(old.transform.Find("Node_Battery"));
            EditorSceneManager.MarkSceneDirty(old.scene);
            EditorSceneManager.SaveScene(old.scene);
            Dialog("Возвращена старая машина " + OldCarName + ". Префаб " + PrefabPath + " не удалён.");
        }

        private static bool OpenWorkshop()
        {
            if (!File.Exists(ScenePath))
            { Dialog("Нет сцены " + ScenePath + ". Создайте её: Tools > Diagnoz > Create Workshop Scene (RC2)."); return false; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }

        private static void BindBatteryNode(Transform node)
        {
            DiagnosticNode n = node != null ? node.GetComponent<DiagnosticNode>() : null;
            BatteryOrderSession session = FindAll<BatteryOrderSession>().FirstOrDefault();
            if (session == null || n == null) return;
            var so = new SerializedObject(session);
            so.FindProperty("batteryNode").objectReferenceValue = n;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Надпись «ЗИМНЯЯ» на боковине зимней шины (шрифт интерфейса с кириллицей берётся из сцены).
        private static void AddWinterMark(Transform winter, Transform slot, Transform car, TMP_FontAsset font)
        {
            Transform oldMark = winter.Find("WinterMark");
            if (oldMark != null) Object.DestroyImmediate(oldMark.gameObject);
            bool was = winter.gameObject.activeSelf;
            winter.gameObject.SetActive(true);
            bool ok = RendererBounds(winter, out Bounds b);
            winter.gameObject.SetActive(was);
            if (!ok) return;
            float side = Mathf.Sign(car.InverseTransformPoint(slot.position).x);
            Vector3 outward = car.TransformDirection(new Vector3(side, 0, 0));
            float halfWidth = Vector3.Scale(b.extents, new Vector3(1, 0, 0)).magnitude;
            GameObject g = new GameObject("WinterMark", typeof(RectTransform), typeof(TextMeshPro));
            g.transform.SetParent(winter, false);
            g.transform.position = b.center + outward * (halfWidth + .004f) + car.up * (b.extents.y * .7f);
            g.transform.rotation = Quaternion.LookRotation(-outward, car.up);
            TextMeshPro t = g.GetComponent<TextMeshPro>();
            if (font != null) { t.font = font; t.text = "ЗИМНЯЯ"; } else t.text = "WINTER";
            t.fontSize = .7f; t.color = new Color(.85f, .9f, .95f); t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.rectTransform.sizeDelta = new Vector2(.36f, .08f);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- Helpers

        private static GameObject SelectedModel()
        {
            GameObject g = Selection.activeObject as GameObject;
            if (g == null || !EditorUtility.IsPersistent(g)) return null;
            return PrefabUtility.GetPrefabAssetType(g) == PrefabAssetType.Model ? g : null;
        }

        private static CatalogData ReadCatalog(List<string> errors)
        {
            string path = Path.Combine(Application.streamingAssetsPath, BatteryOrderSession.CatalogFolder, BatteryOrderSession.CatalogFile);
            if (!File.Exists(path)) { errors.Add("Нет файла " + path); return null; }
            CatalogData c = CatalogLoader.Parse(File.ReadAllText(path), BatteryOrderSession.CatalogFile, errors);
            if (c != null) errors.AddRange(CarPartMap.FormatErrors(c));
            return errors.Count > 0 ? null : c;
        }

        private static void RemoveCamerasAndLights(GameObject inst, List<string> warnings)
        {
            foreach (Component c in inst.GetComponentsInChildren<Camera>(true).Cast<Component>().Concat(inst.GetComponentsInChildren<Light>(true)))
            {
                if (c == null) continue;
                warnings.Add("Из модели удалён объект «" + c.name + "» (" + c.GetType().Name + "). Отключите Import Cameras/Lights в Import Settings.");
                if (c.transform.childCount == 0 && c.GetComponent<Renderer>() == null) Object.DestroyImmediate(c.gameObject);
                else Object.DestroyImmediate(c);
            }
        }

        // Открывается ли деталь «как надо» при положительном угле: капот и багажник — вверх, двери — наружу.
        private static float ChooseSign(CarOpenable o, Transform part, HingeSpec h, Vector3 carCenter, List<string> warnings)
        {
            Quaternion closed = part.localRotation;
            RendererBounds(part, out Bounds b0);
            part.localRotation = o.RotationAt(.5f);
            RendererBounds(part, out Bounds b1);
            part.localRotation = closed;
            Vector3 d = b1.center - b0.center;
            float score;
            if (h.Expect == HingeOpen.Up) score = d.y;
            else score = d.x * Mathf.Sign(b0.center.x - carCenter.x);
            if (Mathf.Abs(score) < .005f) warnings.Add(h.Node + ": не удалось определить направление открытия, проверьте вручную.");
            return score >= 0 ? 1f : -1f;
        }

        // Габарит мешей детали в её локальных координатах.
        private static Bounds LocalBounds(Transform part)
        {
            bool any = false; Bounds res = default;
            foreach (MeshFilter mf in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = part.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { res = new Bounds(p, Vector3.zero); any = true; } else res.Encapsulate(p);
                }
            }
            return res;
        }

        // Меш детали: матрица меша относительно объекта модели (не зависит от текущего поворота объекта) и локальные bounds меша.
        private struct MeshRef { public Matrix4x4 rel; public Bounds local; }

        private static List<MeshRef> MeshesOf(Transform model, IEnumerable<Transform> parts, ref int skipped)
        {
            var list = new List<MeshRef>(); var seen = new HashSet<Transform>();
            Matrix4x4 worldToModel = model.worldToLocalMatrix;
            foreach (Transform part in parts)
            {
                if (part == null) continue;
                foreach (Renderer r in part.GetComponentsInChildren<Renderer>(true))
                {
                    if (!seen.Add(r.transform)) continue;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) { skipped++; continue; }
                    list.Add(new MeshRef { rel = worldToModel * r.transform.localToWorldMatrix, local = mf.sharedMesh.bounds });
                }
            }
            return list;
        }

        // Общий AABB: 8 углов sharedMesh.bounds каждого меша -> матрица меша относительно модели -> поправка/положение модели в корне.
        private static bool AabbInRoot(List<MeshRef> meshes, Matrix4x4 modelToRoot, out Bounds b)
        {
            b = default; bool any = false;
            foreach (MeshRef m in meshes)
            {
                Matrix4x4 full = modelToRoot * m.rel;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = m.local.center + Vector3.Scale(m.local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = full.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any;
        }

        private sealed class Fit
        {
            public Vector3 euler;
            public Bounds hull, shell, wheels, hood, trunk;
            public bool sizeOk, roofOk, noseOk, hoodPositive;
            public string Line() =>
                E(euler).PadRight(15) + " X = " + M(hull.size.x) + ", Y = " + M(hull.size.y) + ", Z = " + M(hull.size.z) + " м | нос по +Z: " +
                (hoodPositive ? "да" : "нет") + " | верх по +Y: " + (roofOk ? "да" : "нет") + " | габарит: " + (sizeOk ? "в допуске" : "нет");
        }

        private static string V3(Vector3 v) => "X = " + M(v.x) + ", Y = " + M(v.y) + ", Z = " + M(v.z);

        private static bool SizeMatches(Vector3 size)
        {
            for (int a = 0; a < 3; a++)
                if (Mathf.Abs(size[a] - ExpectedSize[a]) > ExpectedSize[a] * SizeTolerance) return false;
            return true;
        }

        // Наибольшая относительная ошибка по осям.
        private static float SizeError(Vector3 size)
        {
            float e = 0f;
            for (int a = 0; a < 3; a++) e = Mathf.Max(e, Mathf.Abs(size[a] - ExpectedSize[a]) / ExpectedSize[a]);
            return e;
        }

        private static string E(Vector3 v) => "(" + v.x.ToString("0") + ", " + v.y.ToString("0") + ", " + v.z.ToString("0") + ")";

        private static string M(float v) => v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        private static bool RendererBounds(Transform t, out Bounds b)
        {
            b = default; bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        private static void MarkSubtree(Transform t, HashSet<Transform> set)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) set.Add(c);
        }

        private static Transform FindByName(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static void Point(Transform parent, string name, WorkshopPoint kind, Vector3 center, Vector3 size)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false); g.transform.localPosition = center;
            BoxCollider c = g.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = size;
            g.AddComponent<WorkshopInteractable>().Configure(kind);
        }

        private static Material OwnMaterial(Material src, Dictionary<Material, Material> cache, List<string> warnings)
        {
            string name = src != null ? src.name : "Missing";
            if (src != null && cache.TryGetValue(src, out Material done)) return done;
            bool urp = src != null && src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline");
            if (!urp) warnings.Add("Материал «" + name + "» заменён на URP Lit (цвет и основная текстура перенесены).");
            Material m = SaveMaterial("MarkII_" + Safe(name), dst =>
            {
                if (urp) dst.CopyPropertiesFromMaterial(src);
                else if (src != null)
                {
                    if (src.HasProperty("_Color")) dst.SetColor("_BaseColor", src.GetColor("_Color"));
                    if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null) dst.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
                    if (src.HasProperty("_Glossiness")) dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
                }
                if (name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Color c = dst.GetColor("_BaseColor");
                    if (c.a > .95f) c.a = .38f;
                    dst.SetColor("_BaseColor", c);
                    Transparent(dst);
                }
            });
            if (src != null) cache[src] = m;
            return m;
        }

        private static Material WinterMaterial(Material src, Dictionary<Material, Material> cache)
        {
            if (src != null && cache.TryGetValue(src, out Material done)) return done;
            Material m = SaveMaterial("MarkII_Rubber_Winter" + (cache.Count == 0 ? "" : "_" + cache.Count), dst =>
            {
                if (src != null) dst.CopyPropertiesFromMaterial(src);
                Color c = dst.HasProperty("_BaseColor") ? dst.GetColor("_BaseColor") : Color.gray;
                dst.SetColor("_BaseColor", new Color(c.r * .45f, c.g * .45f, c.b * .5f, 1f));
                dst.SetFloat("_Smoothness", .15f);
            });
            if (src != null) cache[src] = m;
            return m;
        }

        // Создаёт или обновляет материал URP Lit в Prefabs/MarkII/Materials (повторная сборка не плодит копии).
        private static Material SaveMaterial(string name, Action<Material> setup)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            else m.shader = Shader.Find("Universal Render Pipeline/Lit");
            setup(m);
            m.enableInstancing = false;
            if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        private static void Transparent(Material mat)
        {
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0); mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static int EnsureLayer()
        {
            int existing = LayerMask.NameToLayer(LayerName); if (existing >= 0) return existing;
            for (int i = 8; i < 32; i++)
            {
                if (!string.IsNullOrEmpty(LayerMask.LayerToName(i))) continue;
                SerializedObject settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
                settings.FindProperty("layers").GetArrayElementAtIndex(i).stringValue = LayerName;
                settings.ApplyModifiedProperties(); return i;
            }
            Dialog("Нет свободного пользовательского слоя для " + LayerName + "."); return -1;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static GameObject FindInScene(string name)
        {
            foreach (GameObject r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        private static IEnumerable<T> FindAll<T>() where T : Component
        {
            foreach (GameObject r in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (T c in r.GetComponentsInChildren<T>(true)) yield return c;
        }

        private static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in s) sb.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
            return sb.ToString();
        }

        private static string V(Vector3 v) => "(" + v.x.ToString("0.000") + ", " + v.y.ToString("0.000") + ", " + v.z.ToString("0.000") + ")";

        private static void Fail(string headline, List<string> details)
        {
            var sb = new StringBuilder(headline).Append('.');
            if (details != null && details.Count > 0)
            {
                foreach (string d in details) Debug.LogError("Mark II: " + d);
                sb.Append("\n\n- ").Append(string.Join("\n- ", details.Take(25)));
                if (details.Count > 25) sb.Append("\n... и ещё ").Append(details.Count - 25).Append(" (полный список в Console)");
            }
            Debug.LogError("Mark II: " + headline);
            Dialog(sb + "\n\nПрефаб не создан, сцена не изменена.");
        }

        private static void Dialog(string text) { EditorUtility.DisplayDialog(Title, text, "OK"); }
    }
}
