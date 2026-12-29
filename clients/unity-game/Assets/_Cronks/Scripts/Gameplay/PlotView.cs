using Cronks.Data;
using UnityEngine;

namespace Cronks.Gameplay
{
    /// <summary>
    /// View Layer cho từng ô đất. Tách biệt slotIndex (hiển thị) với virtualPlotId (ID nghiệp vụ).
    /// </summary>
    public class PlotView : MonoBehaviour
    {
        [Header("Scene Slot Identity")]
        [SerializeField] private int slotIndex = -1;

        [Header("Visual References")]
        [SerializeField] private SpriteRenderer soilRenderer;
        [SerializeField] private CropView cropView;

        public int SlotIndex => slotIndex;
        public string VirtualPlotId { get; private set; }
        public VirtualPlotDto CurrentData { get; private set; }
        public bool IsSelected { get; private set; }

        private void Reset()
        {
            if (soilRenderer == null)
            {
                soilRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        public void SetSlotIndex(int index)
        {
            slotIndex = index;
        }

        public void BindData(VirtualPlotDto dto)
        {
            CurrentData = dto;
            VirtualPlotId = dto != null ? dto.virtual_plot_id : string.Empty;

            if (cropView != null && dto != null)
            {
                cropView.RenderState(dto.status, dto.stage_no);
            }
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (soilRenderer != null)
            {
                // Highlight nhẹ để phân biệt ô đang chọn (sẽ nâng cấp viền chọn ở Ngày 3)
                soilRenderer.color = selected
                    ? new Color(1f, 0.95f, 0.7f, 1f)
                    : Color.white;
            }
        }
    }
}
