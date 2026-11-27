using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarDiagnosis.Core
{
    // Связь каталога заказов с деталями модели по строковым именам узлов.
    // FormatErrors — проверка записи (входит в CatalogValidator, каталог с такими ошибками не принимается).
    // ModelErrors — сверка с конкретной моделью (Mark II). В игре это только предупреждения:
    // со старой машиной (без деталей) каталог должен работать, чтобы можно было откатиться.
    public static class CarPartMap
    {
        public const int MaxPartsPerNode = 16;
        public const int MaxNameLength = 64;

        public static IEnumerable<string> PartsOf(NodeDef n, bool withHighlight = true)
        {
            var seen = new HashSet<string>();
            if (n == null) yield break;
            if (n.parts != null) foreach (string p in n.parts) if (!string.IsNullOrEmpty(p) && seen.Add(p)) yield return p;
            if (withHighlight && n.highlightParts != null)
                foreach (string p in n.highlightParts) if (!string.IsNullOrEmpty(p) && seen.Add(p)) yield return p;
        }

        public static bool HasParts(NodeDef n) => n != null && n.parts != null && n.parts.Length > 0;

        public static List<string> FormatErrors(CatalogData c)
        {
            var e = new List<string>();
            if (c == null) return e;
            var byId = new Dictionary<string, NodeDef>();
            foreach (NodeDef n in c.nodes ?? new NodeDef[0])
            {
                if (n == null) continue;
                if (n.id != null && !byId.ContainsKey(n.id)) byId.Add(n.id, n);
                string where = "nodes[" + n.id + "]";
                var seen = new HashSet<string>();
                CheckList(e, where + ".parts", n.parts, seen);
                CheckList(e, where + ".highlightParts", n.highlightParts, seen);
            }
            foreach (FaultDef f in c.faults ?? new FaultDef[0])
            {
                if (f == null || f.observations == null) continue;
                foreach (ObservationDef o in f.observations)
                {
                    if (o == null || string.IsNullOrEmpty(o.part)) continue;
                    string where = "faults[" + f.id + "].observations(" + o.checkId + "/" + o.nodeId + ").part";
                    if (!ValidName(o.part)) { e.Add(where + ": недопустимое имя «" + o.part + "»."); continue; }
                    if (o.nodeId != null && byId.TryGetValue(o.nodeId, out NodeDef n) && !Contains(PartsOf(n), o.part))
                        e.Add(where + ": деталь «" + o.part + "» не входит в детали узла «" + o.nodeId + "».");
                }
            }
            TireServiceDef t = c.tireService;
            if (t != null)
            {
                Name(e, "tireService.wheelNode", t.wheelNode);
                Name(e, "tireService.tireNode", t.tireNode);
                Name(e, "tireService.winterTireNode", t.winterTireNode);
                CheckList(e, "tireService.removableNodes", t.removableNodes, new HashSet<string>());
                if (!string.IsNullOrEmpty(t.tireNode) && t.tireNode == t.winterTireNode)
                    e.Add("tireService: tireNode и winterTireNode совпадают.");
            }
            return e;
        }

        // modelHas — есть ли узел в модели (для Mark II: CarModelMarkII.Has или реестр собранного префаба).
        public static List<string> ModelErrors(CatalogData c, Func<string, bool> modelHas)
        {
            var e = new List<string>();
            if (c == null || modelHas == null) return e;
            var owner = new Dictionary<string, string>();
            var byId = new Dictionary<string, NodeDef>();
            foreach (NodeDef n in c.nodes ?? new NodeDef[0])
            {
                if (n == null || n.id == null) continue;
                if (!byId.ContainsKey(n.id)) byId.Add(n.id, n);
                foreach (string p in PartsOf(n))
                {
                    if (!modelHas(p)) e.Add("Узел «" + n.id + "»: детали «" + p + "» нет в модели.");
                    if (owner.TryGetValue(p, out string other) && other != n.id)
                        e.Add("Деталь «" + p + "» привязана к двум узлам: «" + other + "» и «" + n.id + "».");
                    else owner[p] = n.id;
                }
            }
            // Каждый узел, который нужен заказу (наблюдения неисправности и верный ремонт), должен иметь детали.
            var needed = new SortedSet<string>(StringComparer.Ordinal);
            foreach (OrderDef o in c.orders ?? new OrderDef[0])
            {
                if (o == null || !OrderTypes.IsDiagnosis(o)) continue;
                FaultDef f = Array.Find(c.faults ?? new FaultDef[0], x => x != null && x.id == o.faultId);
                if (f == null) continue;
                foreach (ObservationDef ob in f.observations ?? new ObservationDef[0]) if (ob != null && ob.nodeId != null) needed.Add(ob.nodeId);
                RepairDef r = Array.Find(c.repairs ?? new RepairDef[0], x => x != null && x.id == f.fixedBy);
                if (r != null && r.nodeIds != null) foreach (string id in r.nodeIds) if (id != null) needed.Add(id);
            }
            if (c.tutorial != null && c.tutorial.steps != null)
                foreach (TutorialStepDef s in c.tutorial.steps)
                {
                    if (s == null) continue;
                    if (!string.IsNullOrEmpty(s.node)) needed.Add(s.node);
                    if (s.trigger == TutorialTriggers.SelectNode && !string.IsNullOrEmpty(s.param)) needed.Add(s.param);
                }
            foreach (string id in needed)
                if (byId.TryGetValue(id, out NodeDef n) && !HasParts(n))
                    e.Add("Узел «" + id + "» нужен заказу или обучению, но не привязан к деталям модели (nodes[].parts пуст).");

            bool anyTire = Array.Exists(c.orders ?? new OrderDef[0], OrderTypes.IsTire);
            TireServiceDef t = c.tireService;
            if (anyTire && t != null)
            {
                Need(e, "tireService.wheelNode", t.wheelNode, modelHas, false);
                Need(e, "tireService.tireNode", t.tireNode, modelHas, false);
                Need(e, "tireService.winterTireNode", t.winterTireNode, modelHas, true);
                if (t.removableNodes == null || t.removableNodes.Length == 0) e.Add("tireService.removableNodes: пусто, снимать нечего.");
                else foreach (string p in t.removableNodes) Need(e, "tireService.removableNodes", p, modelHas, false);
                if (!string.IsNullOrEmpty(t.tireNode) && t.removableNodes != null && Array.IndexOf(t.removableNodes, t.tireNode) < 0)
                    e.Add("tireService: шина «" + t.tireNode + "» должна сниматься вместе с колесом (removableNodes).");
            }
            return e;
        }

        // Поиск узлов модели по имени. Повторы имён — ошибка данных модели: берётся первый, имя попадает в duplicates.
        public static Dictionary<string, Transform> Collect(Transform root, IEnumerable<string> wanted,
            List<string> missing = null, List<string> duplicates = null)
        {
            var found = new Dictionary<string, Transform>(StringComparer.Ordinal);
            if (root == null) { if (missing != null && wanted != null) missing.AddRange(wanted); return found; }
            var want = new HashSet<string>(wanted ?? new string[0], StringComparer.Ordinal);
            var dup = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<Transform>();
            stack.Push(root);
            var order = new List<Transform>();
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                order.Add(t);
                for (int i = t.childCount - 1; i >= 0; i--) stack.Push(t.GetChild(i));
            }
            foreach (Transform t in order)
            {
                if (!want.Contains(t.name)) continue;
                if (found.ContainsKey(t.name)) dup.Add(t.name); else found.Add(t.name, t);
            }
            if (missing != null) foreach (string w in want) if (!found.ContainsKey(w)) missing.Add(w);
            if (duplicates != null) duplicates.AddRange(dup);
            if (missing != null) missing.Sort(StringComparer.Ordinal);
            if (duplicates != null) duplicates.Sort(StringComparer.Ordinal);
            return found;
        }

        private static void CheckList(List<string> e, string where, string[] names, HashSet<string> seen)
        {
            if (names == null) return;
            if (names.Length > MaxPartsPerNode) e.Add(where + ": больше " + MaxPartsPerNode + " деталей.");
            foreach (string p in names)
            {
                if (!ValidName(p)) { e.Add(where + ": недопустимое имя детали «" + p + "»."); continue; }
                if (!seen.Add(p)) e.Add(where + ": деталь «" + p + "» указана дважды.");
            }
        }

        private static void Name(List<string> e, string where, string name)
        {
            if (name != null && name.Length > 0 && !ValidName(name)) e.Add(where + ": недопустимое имя «" + name + "».");
        }

        private static void Need(List<string> e, string where, string name, Func<string, bool> modelHas, bool generatedOk)
        {
            if (string.IsNullOrEmpty(name)) { e.Add(where + ": не задано."); return; }
            if (modelHas(name)) return;
            if (generatedOk && CarModelMarkII.IsGenerated(name)) return;
            e.Add(where + ": детали «" + name + "» нет в модели.");
        }

        public static bool ValidName(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > MaxNameLength) return false;
            foreach (char ch in s)
                if (!(ch == '_' || (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))) return false;
            return true;
        }

        private static bool Contains(IEnumerable<string> list, string v)
        {
            foreach (string x in list) if (x == v) return true;
            return false;
        }
    }
}
