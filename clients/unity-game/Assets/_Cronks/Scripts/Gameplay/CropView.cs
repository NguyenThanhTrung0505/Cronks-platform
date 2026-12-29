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

            // Phân biệt màu tạm thời cho trạng thái withered khi chưa có đủ sprite riêng
            visualRenderer.color = status == VirtualPlotStatus.Withered
                ? new Color(0.55f, 0.45f, 0.35f, 1f)
                : Color.white;
        }
    }
}
