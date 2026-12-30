using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Cronks.Gameplay
{
    /// <summary>
    /// GD-01: Bắt sự kiện chạm/click trực tiếp lên ô đất bằng Unity New Input System + Physics2D,
    /// đồng thời chặn xuyên chạm khi bấm vào UI (EventSystem).
    /// </summary>
    public class PlotInputController : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;

        public PlotView SelectedPlot { get; private set; }
        public event Action<PlotView> OnPlotSelected;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }
        }

        private void Update()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame)
            {
                return;
            }

            // Chặn xuyên chạm khi người chơi bấm vào UI Canvas (GDD §04)
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
            }

            Vector2 screenPos = pointer.position.ReadValue();
            Vector3 worldPos = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            Collider2D hit = Physics2D.OverlapPoint(new Vector2(worldPos.x, worldPos.y));

            if (hit == null)
            {
                return;
            }

            PlotView clickedPlot = hit.GetComponentInParent<PlotView>();
            if (clickedPlot == null)
            {
                return;
            }

            SelectPlot(clickedPlot);
        }

        public void SelectPlot(PlotView plot)
        {
            if (SelectedPlot == plot)
            {
                return;
            }

            if (SelectedPlot != null)
            {
                SelectedPlot.SetSelected(false);
            }

            SelectedPlot = plot;

            if (SelectedPlot != null)
            {
                SelectedPlot.SetSelected(true);
                Debug.Log($"[OSD-15 Day 3] Selected Slot #{SelectedPlot.SlotIndex} | ID={SelectedPlot.VirtualPlotId} | Status={SelectedPlot.CurrentData?.status}");
            }

            OnPlotSelected?.Invoke(SelectedPlot);
        }
    }
}
