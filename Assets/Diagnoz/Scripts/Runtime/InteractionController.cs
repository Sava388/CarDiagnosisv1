using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Diagnoz
{
    public sealed class InteractionController : MonoBehaviour
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private UiInputBlocker uiBlocker;
        [SerializeField] private LayerMask interactiveLayers;
        [SerializeField] private LayerMask occlusionLayers = Physics.DefaultRaycastLayers;
        public DiagnosticNode Selected { get; private set; }
        public event Action<DiagnosticNode> SelectionChanged;
        public void Configure(Camera cam, UiInputBlocker blocker, LayerMask nodes, LayerMask obstacles)
        { sceneCamera = cam; uiBlocker = blocker; interactiveLayers = nodes; occlusionLayers = obstacles; }
        // RC3: узел под курсором (для подсветки) и фильтр выбора (обучение может запретить выбор узла).
        public DiagnosticNode Hovered { get; private set; }
        public Func<DiagnosticNode, bool> SelectFilter;
        public bool KeepSelectionOnEmptyClick;   // во время обучения щелчок мимо узла не сбрасывает выбор
        private void Update()
        {
            Hovered = null;
            Mouse mouse = Mouse.current;
            if (!Application.isFocused || mouse == null || sceneCamera == null || uiBlocker == null || CursorGrab.Held) return;
            Vector2 pos = mouse.position.ReadValue();
            if (pos.x < 0 || pos.y < 0 || pos.x >= Screen.width || pos.y >= Screen.height) return;
            if (uiBlocker.BlocksWorldInput(pos)) return;
            Ray ray = sceneCamera.ScreenPointToRay(pos);
            int mask = interactiveLayers.value | occlusionLayers.value;
            if (Physics.Raycast(ray, out RaycastHit hit, 50f, mask, QueryTriggerInteraction.Ignore) &&
                (interactiveLayers.value & (1 << hit.collider.gameObject.layer)) != 0)
            {
                DiagnosticNode node = hit.collider.GetComponentInParent<DiagnosticNode>();
                if (node != null && node.isActiveAndEnabled) Hovered = node;
            }
            if (!mouse.leftButton.wasPressedThisFrame || mouse.rightButton.isPressed || mouse.middleButton.isPressed) return;
            if (Hovered == null) { if (!KeepSelectionOnEmptyClick) ClearSelection(); return; }
            if (SelectFilter == null || SelectFilter(Hovered)) Select(Hovered);
        }
        private void Select(DiagnosticNode node)
        {
            if (Selected == node) return;
            if (Selected != null) Selected.SetSelected(false);
            Selected = node;
            if (Selected != null) Selected.SetSelected(true);
            SelectionChanged?.Invoke(Selected);
        }
        public void ClearSelection() { Select(null); }
        private void OnDisable() { ClearSelection(); }
    }
}
