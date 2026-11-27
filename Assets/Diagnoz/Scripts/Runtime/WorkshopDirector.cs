using CarDiagnosis.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Diagnoz
{
    // Режимы управления: ходьба и осмотр узлов (орбита). RC3: курсор всегда виден (кроме поворота обзора),
    // взаимодействие — ЛКМ по подсвеченной точке под курсором; E — дубль, Esc — выход из осмотра или меню.
    public sealed class WorkshopDirector : MonoBehaviour
    {
        public enum Mode { Walk, Inspect }
        [SerializeField] private BatteryOrderSession session;
        [SerializeField] private BatteryOrderUI ui;
        [SerializeField] private PlayerController player;
        [SerializeField] private OrbitCamera orbit;
        [SerializeField] private InteractionController interaction;
        [SerializeField] private UiInputBlocker blocker;
        [SerializeField] private float reach = 2.4f;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        public Mode Current { get; private set; } = Mode.Walk;
        public WorkshopInteractable Focus { get; private set; }

        public void Configure(BatteryOrderSession s, BatteryOrderUI u, PlayerController p, OrbitCamera o,
            InteractionController i, UiInputBlocker b)
        { session = s; ui = u; player = p; orbit = o; interaction = i; blocker = b; }

        private WorkshopInteractable[] points = new WorkshopInteractable[0];
        private VehicleRig rig;   // Mark II: капот/двери; со старой машиной null

        private void Start()
        {
            points = FindObjectsByType<WorkshopInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            rig = FindFirstObjectByType<VehicleRig>();
            ApplyMode(Mode.Walk);
        }

        private void Update()
        {
            OrderFlow flow = session != null ? session.Flow : null;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool modal = blocker.ModalOpen;
            if (keys != null && keys.escapeKey.wasPressedThisFrame && flow != null)
            {
                if (modal) ui.OnEscape();
                else if (Current == Mode.Inspect) ExitInspect();
                else if (flow.Phase == FlowPhase.Order) ui.ShowPause();
                modal = blocker.ModalOpen;
            }
            bool walking = flow != null && Current == Mode.Walk && !modal && flow.Phase == FlowPhase.Order;
            // RC3: курсор свободен; мир реагирует на мышь, только если курсор не над интерфейсом.
            Vector2 pos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            bool onScreen = mouse != null && pos.x >= 0 && pos.y >= 0 && pos.x < Screen.width && pos.y < Screen.height;
            bool pointerFree = onScreen && !blocker.BlocksWorldInput(pos);
            player.SetControl(walking, pointerFree);
            bool looking = (walking && player.Looking) || (Current == Mode.Inspect && !modal && orbit.Dragging);
            CursorGrab.Set(looking);
            Focus = walking && pointerFree && !player.Looking ? FindFocus(pos) : null;
            ui.SetFocus(Focus);
            if (walking) ui.ReportWalk(player.LookTravel, NearPoint(WorkshopPoint.InspectCar));
            bool click = (mouse != null && mouse.leftButton.wasPressedThisFrame && pointerFree) ||
                         (keys != null && keys.eKey.wasPressedThisFrame);
            if (walking && Focus != null && click) ui.Interact(Focus);
        }

        // Точка под курсором в пределах досягаемости.
        private WorkshopInteractable FindFocus(Vector2 screen)
        {
            Camera cam = player.ViewCamera;
            if (cam == null) return null;
            Ray ray = cam.ScreenPointToRay(screen);
            int count = Physics.RaycastNonAlloc(ray, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, 0, count, HitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                WorkshopInteractable item = hits[i].collider.GetComponent<WorkshopInteractable>();
                if (item != null) return item;
                if (!hits[i].collider.isTrigger) return null;   // стена или кузов закрывают точку
            }
            return null;
        }

        // Для подсветки и обучения: границы точки взаимодействия и «игрок рядом».
        public bool PointBounds(WorkshopPoint point, out Bounds bounds)
        {
            foreach (WorkshopInteractable p in points)
            {
                if (p == null || p.Point != point) continue;
                Collider c = p.GetComponent<Collider>();
                if (c == null) continue;
                bounds = c.bounds; return true;
            }
            bounds = default; return false;
        }

        public bool NearPoint(WorkshopPoint point)
        {
            Camera cam = player.ViewCamera;
            if (cam == null || !PointBounds(point, out Bounds b)) return false;
            return Vector3.Distance(b.ClosestPoint(cam.transform.position), cam.transform.position) <= reach;
        }

        public Camera ActiveCamera => player.ViewCamera;

        private sealed class HitComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitComparer Instance = new HitComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        public void EnterInspect() { blocker.BlockClosingClick(); ApplyMode(Mode.Inspect); }   // тот же щелчок не выбирает узел
        public void ExitInspect() { ApplyMode(Mode.Walk); }

        public void ResetForNewShift()
        {
            ApplyMode(Mode.Walk);
            if (rig != null) rig.CloseAll(true);
            player.ResetToSpawn();
        }

        private void ApplyMode(Mode mode)
        {
            Current = mode;
            bool inspect = mode == Mode.Inspect;
            if (inspect) orbit.ResetView();
            if (rig != null) rig.SetHoodOpen(inspect);   // Mark II: капот открыт только в осмотре
            orbit.enabled = inspect;
            player.CameraAttached = !inspect;
            if (!inspect) interaction.ClearSelection();
            interaction.enabled = inspect;
            ui.SetInspectMode(inspect);
        }

        private void OnApplicationFocus(bool focused) { if (!focused) CursorGrab.Release(); }
        private void OnDisable() { CursorGrab.Release(); }
    }
}
