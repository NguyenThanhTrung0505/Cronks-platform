using Cronks.Data;
using UnityEngine;

namespace Cronks.Gameplay
{
    /// <summary>
    /// View Layer cho cây trồng. Không chứa logic coin/inventory hay luật game.
    /// </summary>
    public class CropView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visualRenderer;

        private void Reset()
        {
            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        public void RenderState(VirtualPlotStatus status, int stageNo, Sprite sprite = null)
        {
            if (visualRenderer == null)
            {
                visualRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (visualRenderer == null) return;

            if (status == VirtualPlotStatus.Empty)
            {
                visualRenderer.enabled = false;
                return;
            }

            visualRenderer.enabled = true;
            if (sprite != null)
            {
                visualRenderer.sprite = sprite;
            }

            // Phân biệt trực quan các giai đoạn khi dùng 1 sprite mẫu (sẽ thay bộ sprite riêng sau)
            Transform visualTf = visualRenderer.transform;

            if (status == VirtualPlotStatus.Withered)
            {
                visualTf.localScale = Vector3.one * 0.85f;
                visualTf.localRotation = Quaternion.Euler(0f, 0f, 12f); // Dáng rũ nhẹ (GDD §22)
                visualRenderer.color = new Color(0.52f, 0.42f, 0.32f, 1f);
                return;
            }

            visualTf.localRotation = Quaternion.identity;

            if (status == VirtualPlotStatus.Harvestable)
            {
                visualTf.localScale = Vector3.one;
                visualRenderer.color = new Color(1f, 0.98f, 0.72f, 1f); // Sáng vàng nhẹ báo sẵn sàng thu hoạch
                return;
            }

            // Trạng thái Growing: phóng to dần theo stage_no (1..4)
            float scale = stageNo switch
            {
                <= 1 => 0.45f,
                2 => 0.65f,
                3 => 0.85f,
                _ => 1.0f
            };
            visualTf.localScale = Vector3.one * scale;
            visualRenderer.color = Color.white;
        }
    }
}
