using System;

namespace CarDiagnosis.Core
{
    // Формат файла orders.json (formatVersion = 1). Читается JsonUtility.
    // Упрощённая игровая модель. Не руководство по ремонту автомобиля.
    [Serializable]
    public sealed class CatalogData
    {
        public int formatVersion;
        public CatalogSettings settings;
        public NodeDef[] nodes;
        public CheckDef[] checks;
        public RepairDef[] repairs;
        public ObservationDef[] baseline;   // нормальная картина узлов, если неисправность её не меняет
        public FaultDef[] faults;
        public OrderDef[] orders;           // порядок в массиве = порядок прохождения
        public TireServiceDef tireService;  // нужен только если есть заказ type = "tire_service"
        public TutorialDef tutorial;        // RC3: необязательное обучение на первом заказе (ошибки не блокируют игру)
    }

    // RC3. Пошаговое обучение. Шаги лишь направляют игрока и не меняют правила диагностики.
    [Serializable]
    public sealed class TutorialDef
    {
        public string orderId;              // должен совпадать с первым заказом каталога (диагностика)
        public TutorialStepDef[] steps;
    }

    [Serializable]
    public sealed class TutorialStepDef
    {
        public string trigger;              // look, approach, open_diagnostics, select_node, check, choose_cause, repair, control_check, complete
        public string param;                // id узла (select_node), проверки (check, control_check) или ремонта (repair)
        public string node;                 // узел для check, control_check, repair
        public string title;
        public string text;
        public TutorialCauseDef[] causes;   // только для choose_cause
    }

    [Serializable]
    public sealed class TutorialCauseDef
    {
        public string text;
        public bool correct;
        public string explain;
    }

    [Serializable]
    public sealed class NodeLinkDef
    {
        public string nodeId;
        public string label;                // «+ к генератору»
    }

    // Параметры сезонного шиномонтажа одного колеса. Упрощённая игровая модель, не инструкция.
    [Serializable]
    public sealed class TireServiceDef
    {
        public string wheelName;        // «Переднее левое колесо»
        public string fromTire;         // «летняя»
        public string toTire;           // «зимняя»
        public string imbalanceSide;    // «наружная сторона диска»
        public int removeCost, dismountCost, mountCost, spinCost, weightCost, installCost, controlCost;
        public int imbalanceGrams;      // что покажет первый прогон
        public int[] weightOptions;     // грузы на выбор; верный = imbalanceGrams
        // Mark II, необязательно: детали модели для обслуживаемого колеса.
        public string wheelNode;        // «Wheel_FL» — pivot колеса, точка на машине
        public string tireNode;         // «Tire_FL» — летняя шина
        public string winterTireNode;   // «Tire_FL_Winter» — зимняя (если её нет в модели, Editor-скрипт делает копию)
        public string[] removableNodes; // что снимается вместе с колесом: шина и диск
    }

    [Serializable]
    public sealed class CatalogSettings
    {
        public string gameTitle;
        public string subtitle;
        public string introTitle;
        public string introText;
        public string controlsText;
        public string disclaimer;
        public string finalTitle;
        public string finalText;
    }

    [Serializable]
    public sealed class NodeDef
    {
        public string id;     // совпадает с DiagnosticNode.Id в сцене
        public string name;
        public string hint;             // RC3: необязательная подсказка при выборе узла
        public NodeLinkDef[] links;     // RC3: связанные узлы, подсвечиваются при выборе (ошибочные ссылки игнорируются)
        // Mark II: детали модели (имена узлов из assembly_nodes.md). parts — подсветка и коллайдер для щелчка,
        // highlightParts — только подсветка. Пусто = узел не привязан к деталям (старая машина и каталоги RC1/RC2).
        public string[] parts;
        public string[] highlightParts;
    }

    [Serializable]
    public sealed class CheckDef
    {
        public string id;
        public string label;          // подпись кнопки
        public int cost;              // игровые минуты
        public string windowTitle;
        public string hint;           // доп. строка в окне результата (может быть пустой)
        public string[] nodeIds;      // где доступна; пусто = на любом узле
        public string neutralHeadline;
        public string neutralText;    // {node} заменяется именем узла
        public string processText;    // RC3: подпись короткого процесса перед результатом (необязательно)
    }

    [Serializable]
    public sealed class RepairDef
    {
        public string id;
        public string label;
        public int cost;
        public string resultName;     // для окна завершения: «Замена аккумулятора»
        public string[] nodeIds;      // где доступен; обязательно хотя бы один узел
        public string processText;    // RC3: подпись короткого процесса ремонта (необязательно)
    }

    [Serializable]
    public sealed class ObservationDef
    {
        public string checkId;
        public string nodeId;
        public string headline;       // крупная строка: «10,5 В», «Налёт на клеммах»
        public string text;
        public string fixedHeadline;  // после верного ремонта (если пусто — берётся baseline)
        public string fixedText;
        public string part;           // Mark II, необязательно: деталь узла, которую рамка показывает в осмотре после этой проверки
    }

    [Serializable]
    public sealed class FaultDef
    {
        public string id;
        public string fixedBy;        // id ремонта, который устраняет причину
        public ObservationDef[] observations;
    }

    [Serializable]
    public sealed class OrderDef
    {
        public string id;
        public string title;
        public string complaint;
        public string faultId;          // для диагностики; у шиномонтажа пусто
        public int timeBudget;
        public string type;             // пусто или "diagnosis" — диагностика; "tire_service" — шиномонтаж
        public string goal;             // необязательная цель для окна заказа
    }

    public static class OrderTypes
    {
        public const string Diagnosis = "diagnosis", TireService = "tire_service";
        public static bool IsTire(OrderDef o) => o != null && o.type == TireService;
        public static bool IsDiagnosis(OrderDef o) => o != null && (string.IsNullOrEmpty(o.type) || o.type == Diagnosis);
    }
}
