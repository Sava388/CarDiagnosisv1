using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace CarDiagnosis.Core.Tests
{
    // RC3. EditMode-тесты состояния обучения (TutorialModel). Интерфейс не участвует.
    public sealed class TutorialTests
    {
        private static readonly string[] SceneNodes = { "battery", "alternator", "engine", "brakes" };
        private static string StreamingPath => Path.Combine(Application.dataPath, "StreamingAssets", "CarDiagnosis", "orders.json");
        private static string FallbackPath => Path.Combine(Application.dataPath, "Diagnoz", "Resources", "CarDiagnosis", "DefaultCatalog.json");
        private static string TireFirstPath => Path.Combine(Application.dataPath, "..", "CatalogExamples", "orders_tire_first.json");

        private static CatalogData Parse(string path)
        {
            var errors = new List<string>();
            CatalogData c = CatalogLoader.Parse(File.ReadAllText(path), Path.GetFileName(path), errors);
            Assert.IsEmpty(errors);
            return c;
        }

        private static CatalogData Base() => Parse(StreamingPath);

        private static TutorialModel Started(CatalogData c)
        {
            var t = new TutorialModel(c);
            Assert.IsTrue(t.Valid, string.Join("\n", t.Errors));
            Assert.IsTrue(t.StartOrder(c.orders[0].id));
            return t;
        }

        // Выполняет текущий шаг «как игрок» (для choose_cause — верный вариант).
        private static void Pass(TutorialModel t)
        {
            TutorialStepDef s = t.Current;
            if (s.trigger == TutorialTriggers.ChooseCause)
            {
                int right = System.Array.FindIndex(s.causes, x => x.correct);
                t.ChooseCause(right, out bool ok);
                Assert.IsTrue(ok);
                return;
            }
            Assert.IsTrue(t.Notify(s.trigger, s.param, s.node), "шаг " + (t.StepIndex + 1) + " не принят");
        }

        [Test]
        public void BothCatalogs_TutorialValid_OnFirstOrder()
        {
            foreach (string path in new[] { StreamingPath, FallbackPath })
            {
                CatalogData c = Parse(path);
                var t = new TutorialModel(c);
                Assert.IsTrue(t.Present && t.Valid, path + ": " + string.Join("\n", t.Errors));
                Assert.AreEqual(c.orders[0].id, t.OrderId);
                Assert.AreEqual(10, t.StepCount);
                Assert.AreEqual(TutorialTriggers.Look, c.tutorial.steps[0].trigger);
                Assert.AreEqual(TutorialTriggers.Complete, c.tutorial.steps[t.StepCount - 1].trigger);
            }
        }

        [Test]
        public void Steps_AdvanceOnlyInOrder()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            Assert.AreEqual(0, t.StepIndex);
            Assert.IsFalse(t.Notify(TutorialTriggers.OpenDiagnostics), "шаг 3 раньше шага 1");
            Assert.IsFalse(t.Notify(TutorialTriggers.Check, "multimeter", "battery"));
            Assert.AreEqual(0, t.StepIndex);
            for (int i = 0; i < c.tutorial.steps.Length; i++)
            {
                Assert.AreEqual(i, t.StepIndex);
                Assert.AreEqual(c.tutorial.steps[i].trigger, t.Current.trigger);
                Pass(t);
            }
            Assert.IsFalse(t.Active);
            Assert.IsTrue(t.DoneThisShift);
            Assert.IsFalse(t.Skipped);
        }

        [Test]
        public void Allows_BlocksFutureAndWrongActions_AllowsMovementAndPastSteps()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            Assert.IsTrue(t.Allows(TutorialTriggers.Look));
            Assert.IsTrue(t.Allows(TutorialTriggers.Approach));
            Assert.IsFalse(t.Allows(TutorialTriggers.OpenDiagnostics));
            Assert.IsNotNull(t.BlockReason);
            while (t.Current.trigger != TutorialTriggers.ChooseCause) Pass(t);
            Assert.IsTrue(t.Allows(TutorialTriggers.OpenDiagnostics), "снова войти в осмотр можно");
            Assert.IsTrue(t.Allows(TutorialTriggers.SelectNode, "battery"));
            Assert.IsFalse(t.Allows(TutorialTriggers.SelectNode, "alternator"));
            Assert.IsTrue(t.Allows(TutorialTriggers.Check, "multimeter", "battery"));
            Assert.IsFalse(t.Allows(TutorialTriggers.Repair, "replace_battery", "battery"), "ремонт только после выбора причины");
            Assert.IsFalse(t.Allows(TutorialTriggers.Repair, "clean_terminals", "battery"), "неверный ремонт заблокирован");
            Assert.IsFalse(t.Allows(TutorialTriggers.Complete));
        }

        [Test]
        public void ChooseCause_WrongKeepsStep_RightAdvances()
        {
            TutorialModel t = Started(Base());
            while (t.Current.trigger != TutorialTriggers.ChooseCause) Pass(t);
            int step = t.StepIndex;
            int wrong = System.Array.FindIndex(t.Current.causes, x => !x.correct);
            string explain = t.ChooseCause(wrong, out bool ok);
            Assert.IsFalse(ok);
            Assert.IsFalse(string.IsNullOrEmpty(explain));
            Assert.AreEqual(step, t.StepIndex);
            Assert.IsNull(t.ChooseCause(99, out ok));
            Pass(t);
            Assert.AreEqual(step + 1, t.StepIndex);
        }

        [Test]
        public void Skip_EndsTutorial_AndAllowsEverything()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            Pass(t);
            t.Skip();
            Assert.IsFalse(t.Active);
            Assert.IsTrue(t.Skipped && t.DoneThisShift);
            Assert.IsTrue(t.Allows(TutorialTriggers.Repair, "clean_terminals", "battery"));
            Assert.IsFalse(t.StartOrder(c.orders[0].id), "после пропуска в этой смене не запускается");
        }

        [Test]
        public void Done_NotRestartedOnRetry_SameShift()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            while (t.Active) Pass(t);
            Assert.IsFalse(t.StartOrder(c.orders[0].id));
            Assert.IsFalse(t.Active);
        }

        [Test]
        public void RetryMidTutorial_RestartsFromFirstStep()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            Pass(t); Pass(t); Pass(t);
            t.Interrupt();                       // например, вышло время
            Assert.IsFalse(t.Active);
            Assert.IsFalse(t.DoneThisShift);
            Assert.IsTrue(t.StartOrder(c.orders[0].id));
            Assert.AreEqual(0, t.StepIndex);
        }

        [Test]
        public void NewShift_ResetsState()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            t.Skip();
            t.ResetForNewShift();
            Assert.IsFalse(t.DoneThisShift || t.Skipped || t.Active);
            Assert.IsTrue(t.StartOrder(c.orders[0].id));
            Assert.AreEqual(0, t.StepIndex);
        }

        [Test]
        public void OnlyFirstOrder_StartsTutorial()
        {
            CatalogData c = Base();
            var t = new TutorialModel(c);
            for (int i = 1; i < c.orders.Length; i++) Assert.IsFalse(t.StartOrder(c.orders[i].id), c.orders[i].id);
            Assert.IsFalse(t.Active);
            Assert.IsTrue(t.Allows(TutorialTriggers.Repair, "clean_terminals", "battery"));
        }

        // Обучение ведёт к успеху по настоящим правилам и укладывается во время заказа.
        [Test]
        public void TutorialPath_SucceedsWithRealRules()
        {
            CatalogData c = Base();
            TutorialModel t = Started(c);
            var f = new OrderFlow(c);
            f.Begin();
            string selected = null;
            while (t.Active)
            {
                TutorialStepDef s = t.Current;
                switch (s.trigger)
                {
                    case TutorialTriggers.SelectNode: selected = s.param; break;
                    case TutorialTriggers.Check:
                    case TutorialTriggers.ControlCheck:
                        Assert.AreEqual(s.node, selected);
                        Assert.IsNotNull(f.TryCheck(s.param, selected)); break;
                    case TutorialTriggers.Repair: Assert.IsTrue(f.TryRepair(s.param, selected)); break;
                    case TutorialTriggers.Complete: Assert.IsTrue(f.CanComplete); break;
                }
                Pass(t);
            }
            Assert.IsTrue(f.TryComplete());
            Assert.AreEqual(OrderOutcome.Success, f.State.Outcome);
        }

        private static CatalogData Broken(System.Action<CatalogData> mutate)
        {
            CatalogData c = Base();
            mutate(c);
            return c;
        }

        // Ошибочные данные обучения выключают только обучение: каталог принимается, игра не блокируется.
        [Test]
        public void InvalidTutorialData_DisablesTutorial_NotGame()
        {
            var cases = new Dictionary<string, System.Action<CatalogData>>
            {
                { "неизвестный trigger", c => c.tutorial.steps[0].trigger = "jump" },
                { "чужой заказ", c => c.tutorial.orderId = "order_02_intermittent" },
                { "неверный ремонт", c => FindStep(c, TutorialTriggers.Repair).param = "clean_terminals" },
                { "узел не существует", c => FindStep(c, TutorialTriggers.SelectNode).param = "turbo" },
                { "нет верной причины", c => { foreach (var x in FindStep(c, TutorialTriggers.ChooseCause).causes) x.correct = false; } },
                { "complete не последний", c => c.tutorial.steps[0].trigger = TutorialTriggers.Complete },
                { "пустой текст", c => c.tutorial.steps[1].text = "" },
                { "нет шагов", c => c.tutorial.steps = new TutorialStepDef[0] },
            };
            foreach (var kv in cases)
            {
                CatalogData c = Broken(kv.Value);
                var t = new TutorialModel(c);
                Assert.IsFalse(t.Valid, kv.Key);
                Assert.IsNotEmpty(t.Errors, kv.Key);
                Assert.IsFalse(t.StartOrder(c.orders[0].id), kv.Key);
                Assert.IsTrue(t.Allows(TutorialTriggers.Repair, "clean_terminals", "battery"), kv.Key);
                Assert.IsFalse(t.Notify(TutorialTriggers.Look), kv.Key);
                CatalogLoadResult load = CatalogLoader.Load(JsonUtility.ToJson(c), "orders.json", null, SceneNodes);
                Assert.AreEqual(CatalogSource.Primary, load.Source, kv.Key + ": " + string.Join("\n", load.PrimaryErrors));
            }
        }

        [Test]
        public void MissingTutorial_GameStillLoads()
        {
            CatalogData c = Parse(TireFirstPath);   // первый заказ — шиномонтаж, обучения нет
            var t = new TutorialModel(c);
            Assert.IsFalse(t.Valid);
            Assert.IsFalse(t.StartOrder(c.orders[0].id));
            Assert.AreEqual(CatalogSource.Primary, CatalogLoader.Load(File.ReadAllText(TireFirstPath), "orders.json", null, SceneNodes).Source);
            Assert.DoesNotThrow(() => new TutorialModel(null));
        }

        private static TutorialStepDef FindStep(CatalogData c, string trigger)
            => System.Array.Find(c.tutorial.steps, s => s.trigger == trigger);
    }
}
