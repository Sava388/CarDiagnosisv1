using System;
using System.Collections.Generic;

namespace CarDiagnosis.Core
{
    public static class TutorialTriggers
    {
        public const string Look = "look", Approach = "approach", OpenDiagnostics = "open_diagnostics",
            SelectNode = "select_node", Check = "check", ChooseCause = "choose_cause", Repair = "repair",
            ControlCheck = "control_check", Complete = "complete";
        public static readonly string[] All = { Look, Approach, OpenDiagnostics, SelectNode, Check, ChooseCause, Repair, ControlCheck, Complete };
        // Осмотреться и подойти можно всегда: это перемещение, а не действие заказа.
        public static bool IsFree(string t) => t == Look || t == Approach;
    }

    // RC3. Состояние пошагового обучения на первом заказе. Без Unity и без интерфейса.
    // Ошибочные данные обучения не блокируют игру: обучение просто выключается (Valid = false).
    public sealed class TutorialModel
    {
        private readonly TutorialStepDef[] steps;
        private readonly List<string> errors;

        public string OrderId { get; }
        public bool Present { get; }                 // секция tutorial есть в каталоге
        public bool Valid => steps != null;
        public IReadOnlyList<string> Errors => errors;
        public bool Active { get; private set; }
        public bool DoneThisShift { get; private set; }   // пройдено или пропущено в этой смене
        public bool Skipped { get; private set; }
        public int StepIndex { get; private set; }
        public int StepCount => steps != null ? steps.Length : 0;
        public TutorialStepDef Current => Active ? steps[StepIndex] : null;
        public event Action Changed;

        public TutorialModel(CatalogData catalog, Func<string, string> missingGlyphs = null)
        {
            Present = catalog != null && catalog.tutorial != null && CatalogValidator.Len(catalog.tutorial.steps) > 0;
            errors = Validate(catalog, missingGlyphs);
            if (errors.Count > 0) return;
            steps = catalog.tutorial.steps;
            OrderId = catalog.tutorial.orderId;
        }

        public static List<string> Validate(CatalogData c, Func<string, string> missingGlyphs = null)
        {
            var e = new List<string>();
            if (c == null) { e.Add("обучение: нет каталога."); return e; }
            TutorialDef t = c.tutorial;
            if (t == null || CatalogValidator.Len(t.steps) == 0) { e.Add("обучение: секция tutorial не задана."); return e; }
            OrderDef first = CatalogValidator.Len(c.orders) > 0 ? c.orders[0] : null;
            if (first == null || string.IsNullOrEmpty(t.orderId) || t.orderId != first.id)
                e.Add("обучение: orderId «" + t.orderId + "» должен совпадать с первым заказом каталога.");
            else if (!OrderTypes.IsDiagnosis(first))
                e.Add("обучение: первый заказ должен быть диагностикой.");
            FaultDef fault = first == null ? null : CatalogValidator.Find(c.faults, x => x?.id == first.faultId);
            bool repairSeen = false;
            for (int i = 0; i < t.steps.Length; i++)
            {
                TutorialStepDef s = t.steps[i];
                string at = "обучение, шаг " + (i + 1) + ": ";
                if (s == null) { e.Add(at + "пустой шаг."); continue; }
                if (Array.IndexOf(TutorialTriggers.All, s.trigger) < 0) { e.Add(at + "неизвестный trigger «" + s.trigger + "»."); continue; }
                if (string.IsNullOrWhiteSpace(s.title) || string.IsNullOrWhiteSpace(s.text)) e.Add(at + "нужны title и text.");
                Glyphs(e, at, missingGlyphs, s.title, s.text);
                bool nodeOk = CatalogValidator.Find(c.nodes, x => x?.id == s.node) != null;
                switch (s.trigger)
                {
                    case TutorialTriggers.SelectNode:
                        if (CatalogValidator.Find(c.nodes, x => x?.id == s.param) == null) e.Add(at + "узел «" + s.param + "» не найден.");
                        break;
                    case TutorialTriggers.Check:
                    case TutorialTriggers.ControlCheck:
                        CheckDef k = CatalogValidator.Find(c.checks, x => x?.id == s.param);
                        if (k == null || !nodeOk || !DiagnosisRules.CheckAllowed(k, s.node)) e.Add(at + "проверка «" + s.param + "» на узле «" + s.node + "» недоступна.");
                        if (s.trigger == TutorialTriggers.ControlCheck && !repairSeen) e.Add(at + "контрольная проверка должна идти после ремонта.");
                        break;
                    case TutorialTriggers.Repair:
                        RepairDef r = CatalogValidator.Find(c.repairs, x => x?.id == s.param);
                        if (r == null || !nodeOk || !DiagnosisRules.RepairAllowed(r, s.node)) e.Add(at + "ремонт «" + s.param + "» на узле «" + s.node + "» недоступен.");
                        else if (!DiagnosisRules.IsCorrectRepair(fault, s.param)) e.Add(at + "ремонт «" + s.param + "» не устраняет неисправность первого заказа.");
                        repairSeen = true;
                        break;
                    case TutorialTriggers.ChooseCause:
                        int count = CatalogValidator.Len(s.causes), right = 0;
                        for (int j = 0; j < count; j++)
                        {
                            TutorialCauseDef cause = s.causes[j];
                            if (cause == null || string.IsNullOrWhiteSpace(cause.text)) { e.Add(at + "пустой вариант причины."); continue; }
                            if (cause.correct) right++;
                            Glyphs(e, at, missingGlyphs, cause.text, cause.explain);
                        }
                        if (count < 2 || count > 3 || right != 1) e.Add(at + "нужно 2-3 варианта причины и ровно один верный.");
                        break;
                    case TutorialTriggers.Complete:
                        if (i != t.steps.Length - 1) e.Add(at + "шаг complete должен быть последним.");
                        break;
                }
            }
            return e;
        }

        private static void Glyphs(List<string> e, string at, Func<string, string> missing, params string[] texts)
        {
            if (missing == null) return;
            foreach (string text in texts)
            {
                string m = string.IsNullOrEmpty(text) ? null : missing(text);
                if (!string.IsNullOrEmpty(m)) e.Add(at + "символы вне шрифта: " + m);
            }
        }

        private static bool Matches(TutorialStepDef s, string trigger, string param, string node)
            => s.trigger == trigger && (string.IsNullOrEmpty(s.param) || s.param == param) &&
               (string.IsNullOrEmpty(s.node) || s.node == node);

        // Начало (или повтор) заказа. Запускается только на заказе обучения и только если в этой смене
        // обучение ещё не пройдено и не пропущено. Повтор незаконченного обучения начинается с первого шага.
        public bool StartOrder(string orderId)
        {
            bool run = Valid && !DoneThisShift && orderId == OrderId;
            if (run == Active && !run) return false;
            Active = run; StepIndex = 0;
            Changed?.Invoke();
            return run;
        }

        // Заказ закончился не через шаг complete (например, вышло время) — обучение прерывается без отметки «пройдено».
        public void Interrupt()
        {
            if (!Active) return;
            Active = false;
            Changed?.Invoke();
        }

        // true — действие продвинуло обучение.
        public bool Notify(string trigger, string param = null, string node = null)
        {
            if (!Active || !Matches(steps[StepIndex], trigger, param, node)) return false;
            StepIndex++;
            if (StepIndex >= steps.Length) { Active = false; DoneThisShift = true; }
            Changed?.Invoke();
            return true;
        }

        // Можно ли выполнить действие сейчас: перемещение — всегда; действия заказа — текущий шаг
        // и уже пройденные шаги (например, снова войти в осмотр). Вне обучения — всё.
        public bool Allows(string trigger, string param = null, string node = null)
        {
            if (!Active || TutorialTriggers.IsFree(trigger)) return true;
            for (int i = 0; i <= StepIndex && i < steps.Length; i++)
                if (Matches(steps[i], trigger, param, node)) return true;
            return false;
        }

        public string BlockReason => Active ? "Обучение: сейчас шаг «" + Current.title + "». Можно нажать «Пропустить обучение»." : null;

        // Шаг choose_cause. Возвращает пояснение к выбранному варианту; при верном ответе шаг пройден.
        public string ChooseCause(int index, out bool correct)
        {
            correct = false;
            TutorialStepDef s = Current;
            if (s == null || s.trigger != TutorialTriggers.ChooseCause || s.causes == null || index < 0 || index >= s.causes.Length) return null;
            TutorialCauseDef c = s.causes[index];
            correct = c.correct;
            string explain = c.explain ?? "";
            if (correct) Notify(TutorialTriggers.ChooseCause);
            return explain;
        }

        public void Skip()
        {
            if (!Active) return;
            Active = false; Skipped = true; DoneThisShift = true;
            Changed?.Invoke();
        }

        public void ResetForNewShift()
        {
            Active = false; DoneThisShift = false; Skipped = false; StepIndex = 0;
            Changed?.Invoke();
        }
    }
}
