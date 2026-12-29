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

        private LineRenderer _selectionBorder;
        private SpriteRenderer _iotBadgeRenderer;
        private static Sprite _whitePixelSprite;

        private void Reset()
        {
            if (soilRenderer == null)
            {
                soilRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (cropView == null)
            {
                cropView = GetComponentInChildren<CropView>(true);
            }
        }

        private void Awake()
        {
            if (cropView == null)
            {
                cropView = GetComponentInChildren<CropView>(true);
            }
            EnsureVisualIndicators();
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

            // Hiển thị dấu hiệu liên kết IoT (GD-04: giữ dấu liên kết kể cả khi ô empty)
            bool isLinked = dto != null && !string.IsNullOrEmpty(dto.physical_plot_id);
            if (_iotBadgeRenderer != null)
            {
                _iotBadgeRenderer.enabled = isLinked;
                if (isLinked)
                {
                    _iotBadgeRenderer.color = new Color(0.2f, 0.65f, 1f, 1f); // Xanh dương mặc định cho ô linked
                }
            }
        }

        public void UpdateIotIndicator(AlertLevel alertLevel, DataAvailability availability)
        {
            if (_iotBadgeRenderer == null) return;

            bool isLinked = CurrentData != null && !string.IsNullOrEmpty(CurrentData.physical_plot_id);
            _iotBadgeRenderer.enabled = isLinked;
            if (!isLinked) return;

            if (availability == DataAvailability.Stale || availability == DataAvailability.NoData)
            {
                _iotBadgeRenderer.color = new Color(0.65f, 0.65f, 0.65f, 1f); // Xám: stale / no_data
            }
            else if (alertLevel == AlertLevel.Critical)
            {
                _iotBadgeRenderer.color = new Color(0.95f, 0.25f, 0.25f, 1f); // Đỏ: critical
            }
            else if (alertLevel == AlertLevel.Warn)
            {
                _iotBadgeRenderer.color = new Color(1f, 0.78f, 0.15f, 1f); // Vàng: warn
            }
            else
            {
                _iotBadgeRenderer.color = new Color(0.2f, 0.65f, 1f, 1f); // Xanh dương: live OK
            }
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            EnsureVisualIndicators();

            if (_selectionBorder != null)
            {
                _selectionBorder.enabled = selected;
            }

            if (soilRenderer != null)
            {
                soilRenderer.color = selected
                    ? new Color(1f, 0.96f, 0.78f, 1f)
                    : Color.white;
            }
        }

        private void EnsureVisualIndicators()
        {
            if (_selectionBorder == null)
            {
                var borderGo = new GameObject("SelectionBorder");
                borderGo.transform.SetParent(transform, false);
                borderGo.transform.localPosition = Vector3.zero;

                _selectionBorder = borderGo.AddComponent<LineRenderer>();
                _selectionBorder.useWorldSpace = false;
                _selectionBorder.loop = true;
                _selectionBorder.positionCount = 4;
                _selectionBorder.startWidth = 0.06f;
                _selectionBorder.endWidth = 0.06f;
                _selectionBorder.sortingOrder = 5;

                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null)
                {
                    _selectionBorder.material = new Material(spriteShader);
                }

                Color highlightColor = new Color(1f, 0.9f, 0.25f, 1f);
                _selectionBorder.startColor = highlightColor;
                _selectionBorder.endColor = highlightColor;

                const float half = 0.52f;
                _selectionBorder.SetPosition(0, new Vector3(-half, -half, 0f));
                _selectionBorder.SetPosition(1, new Vector3(-half, half, 0f));
                _selectionBorder.SetPosition(2, new Vector3(half, half, 0f));
                _selectionBorder.SetPosition(3, new Vector3(half, -half, 0f));
                _selectionBorder.enabled = IsSelected;
            }

            if (_iotBadgeRenderer == null)
            {
                if (_whitePixelSprite == null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    Color[] cols = { Color.white, Color.white, Color.white, Color.white };
                    tex.SetPixels(cols);
                    tex.Apply();
                    _whitePixelSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
                }

                var badgeGo = new GameObject("IotLinkBadge");
                badgeGo.transform.SetParent(transform, false);
                badgeGo.transform.localPosition = new Vector3(0.36f, 0.36f, 0f);
                badgeGo.transform.localScale = new Vector3(0.22f, 0.22f, 1f);

                _iotBadgeRenderer = badgeGo.AddComponent<SpriteRenderer>();
                _iotBadgeRenderer.sprite = _whitePixelSprite;
                _iotBadgeRenderer.sortingOrder = 6;
                _iotBadgeRenderer.enabled = false;
            }
        }
    }
}
