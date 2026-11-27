using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CarDiagnosis.Core.Tests
{
    // Mark II: таблица «заказ → детали модели» и поиск деталей по имени. Сцена не запускается.
    // Реестр CarPartRegistry (MonoBehaviour из Runtime) недоступен сборке тестов, поэтому проверяется
    // его основа: CarPartMap.Collect (поиск по именам) и CarModelMarkII (узлы из assembly_nodes.md).
    public sealed class CarPartTests
    {
        private static readonly string[] SceneNodes = { "battery", "alternator", "engine", "brakes" };
        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string StreamingPath => Path.Combine(Application.dataPath, "StreamingAssets", "CarDiagnosis", "orders.json");

        private static CatalogData Load(string path)
        {
            var errors = new List<string>();
            CatalogData c = CatalogLoader.Parse(File.ReadAllText(path), Path.GetFileName(path), errors);
            Assert.IsEmpty(errors);
            return c;
        }

        private static IEnumerable<string> MarkIICatalogs()
        {
            yield return StreamingPath;
            foreach (string f in new[] { "orders_base.json", "orders_extended.json", "orders_tire_first.json" })
                yield return Path.Combine(ProjectRoot, "CatalogExamples", f);
        }

        // ---------- Каталог ↔ модель ----------

        [Test] public void EveryOrder_RefersToExistingParts()
        {
            foreach (string path in MarkIICatalogs())
            {
                List<string> e = CarPartMap.ModelErrors(Load(path), CarModelMarkII.Has);
                Assert.IsEmpty(e, Path.GetFileName(path) + ":\n" + string.Join("\n", e));
            }
        }

        [Test] public void EveryDiagnosisOrder_NodesHaveParts()
        {
            CatalogData c = Load(StreamingPath);
            foreach (OrderDef o in c.orders.Where(OrderTypes.IsDiagnosis))
            {
                FaultDef f = c.faults.First(x => x.id == o.faultId);
                RepairDef r = c.repairs.First(x => x.id == f.fixedBy);
                foreach (string id in f.observations.Select(x => x.nodeId).Concat(r.nodeIds ?? new string[0]).Distinct())
                {
                    NodeDef n = c.nodes.First(x => x.id == id);
                    Assert.IsTrue(CarPartMap.HasParts(n), o.id + ": узел " + id + " без деталей");
                    foreach (string p in CarPartMap.PartsOf(n)) Assert.IsTrue(CarModelMarkII.Has(p), o.id + ": " + p);
                }
            }
        }

        [Test] public void TutorialNodes_HaveParts()
        {
            CatalogData c = Load(StreamingPath);
            Assert.IsNotNull(c.tutorial);
            foreach (TutorialStepDef s in c.tutorial.steps)
            {
                string id = s.trigger == TutorialTriggers.SelectNode ? s.param : s.node;
                if (string.IsNullOrEmpty(id)) continue;
                Assert.IsTrue(CarPartMap.HasParts(c.nodes.First(x => x.id == id)), s.trigger + ": " + id);
            }
        }

        [Test] public void TireService_UsesMarkIIWheel()
        {
            TireServiceDef t = Load(StreamingPath).tireService;
            Assert.AreEqual("Wheel_FL", t.wheelNode);
            Assert.AreEqual("Tire_FL", t.tireNode);
            Assert.AreEqual(CarModelMarkII.GeneratedWinterTire, t.winterTireNode);
            CollectionAssert.Contains(t.removableNodes, t.tireNode);
            foreach (string p in t.removableNodes) Assert.IsTrue(CarModelMarkII.Has(p), p);
        }

        [Test] public void ObservationPart_BelongsToItsNode()
        {
            CatalogData c = Load(StreamingPath);
            int withPart = 0;
            foreach (FaultDef f in c.faults)
                foreach (ObservationDef o in f.observations.Where(x => !string.IsNullOrEmpty(x.part)))
                {
                    withPart++;
                    CollectionAssert.Contains(CarPartMap.PartsOf(c.nodes.First(x => x.id == o.nodeId)).ToList(), o.part, f.id + "/" + o.checkId);
                }
            Assert.Greater(withPart, 0);
            ObservationDef ground = c.faults.First(x => x.id == "bad_ground").observations.First(x => x.checkId == "inspect_contacts");
            Assert.AreEqual("engine", ground.nodeId);
            Assert.AreEqual("Engine_Block", ground.part);
        }

        [Test] public void NodeIds_Unchanged()
        {
            CollectionAssert.AreEquivalent(SceneNodes, Load(StreamingPath).nodes.Select(n => n.id).ToArray());
        }

        [Test] public void Part_SharedByTwoNodes_IsModelError()
        {
            CatalogData c = Load(StreamingPath);
            c.nodes.First(n => n.id == "engine").parts = new[] { "Engine_Block", "Battery" };
            Assert.IsTrue(CarPartMap.ModelErrors(c, CarModelMarkII.Has).Any(e => e.Contains("Battery") && e.Contains("двум")));
        }

        [Test] public void UnknownPart_IsModelError_ButCatalogStillAccepted()
        {
            CatalogData c = Load(StreamingPath);
            c.nodes.First(n => n.id == "battery").parts = new[] { "Battery_Old", "Battery_TerminalMinus" };
            Assert.IsTrue(CarPartMap.ModelErrors(c, CarModelMarkII.Has).Any(e => e.Contains("Battery_Old")));
            Assert.IsEmpty(CatalogValidator.Validate(c, SceneNodes), "Имя детали не проверяется валидатором: со старой машиной каталог должен работать");
        }

        [Test] public void MalformedParts_RejectedByValidator()
        {
            CatalogData c = Load(StreamingPath);
            c.nodes[0].parts = new[] { "Battery", "Battery", "bad name" };
            List<string> e = CatalogValidator.Validate(c, SceneNodes);
            Assert.IsTrue(e.Any(x => x.Contains("дважды")));
            Assert.IsTrue(e.Any(x => x.Contains("bad name")));
        }

        [Test] public void ObservationPart_FromOtherNode_RejectedByValidator()
        {
            CatalogData c = Load(StreamingPath);
            c.faults.First(x => x.id == "bad_ground").observations.First(x => x.nodeId == "engine").part = "Battery";
            Assert.IsTrue(CatalogValidator.Validate(c, SceneNodes).Any(x => x.Contains("не входит")));
        }

        [Test] public void CatalogWithoutParts_HasNoFormatErrors()
        {
            // RC1/RC2-каталоги без parts остаются корректными (обратная совместимость).
            CatalogData c = Load(Path.Combine(ProjectRoot, "CatalogExamples", "orders_rc1_compat.json"));
            Assert.IsEmpty(CarPartMap.FormatErrors(c));
        }

        // ---------- Узлы модели и поиск по имени ----------

        [Test] public void MarkIIModel_Has135UniqueNodesWithParents()
        {
            Assert.AreEqual(135, CarModelMarkII.Nodes.Count);
            Assert.AreEqual(135, CarModelMarkII.Nodes.Distinct().Count());
            foreach (string n in CarModelMarkII.Nodes)
            {
                string p = CarModelMarkII.ParentOf(n);
                if (n == CarModelMarkII.Root) Assert.AreEqual("", p);
                else Assert.IsTrue(CarModelMarkII.Has(p), n + " → " + p);
            }
        }

        [Test] public void Hinges_MatchAssemblyNodes()
        {
            var h = CarModelMarkII.Hinges.ToDictionary(x => x.Node);
            Assert.AreEqual(60f, h["Hood"].Angle); Assert.AreEqual(HingeOpen.Up, h["Hood"].Expect);
            Assert.AreEqual(65f, h["Trunk_Lid"].Angle); Assert.AreEqual(HingeOpen.Up, h["Trunk_Lid"].Expect);
            foreach (string d in new[] { "Door_FL", "Door_FR", "Door_RL", "Door_RR" })
            { Assert.AreEqual(65f, h[d].Angle); Assert.IsTrue(h[d].Vertical); Assert.AreEqual(HingeOpen.Outward, h[d].Expect); }
            foreach (HingeSpec s in CarModelMarkII.Hinges) Assert.IsTrue(CarModelMarkII.Has(s.Node), s.Node);
        }

        [Test] public void Collect_FindsMissingAndDuplicates()
        {
            var root = new GameObject("Car");
            try
            {
                var engine = new GameObject("Engine"); engine.transform.SetParent(root.transform);
                var battery = new GameObject("Battery"); battery.transform.SetParent(engine.transform);
                new GameObject("Belt").transform.SetParent(engine.transform);
                new GameObject("Belt").transform.SetParent(root.transform);
                var missing = new List<string>(); var dups = new List<string>();
                Dictionary<string, Transform> map = CarPartMap.Collect(root.transform,
                    new[] { "Car", "Battery", "Belt", "Alternator" }, missing, dups);
                Assert.AreSame(battery.transform, map["Battery"]);
                Assert.AreSame(root.transform, map["Car"]);
                CollectionAssert.AreEqual(new[] { "Alternator" }, missing);
                CollectionAssert.AreEqual(new[] { "Belt" }, dups);
                Assert.IsTrue(map.ContainsKey("Belt"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void Collect_NullRoot_AllMissing()
        {
            var missing = new List<string>();
            Assert.IsEmpty(CarPartMap.Collect(null, new[] { "Battery" }, missing));
            CollectionAssert.AreEqual(new[] { "Battery" }, missing);
        }
    }
}
