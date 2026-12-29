using System.Collections.Generic;
using System.Linq;
using Cronks.Data;
using Cronks.Services;
using UnityEngine;

namespace Cronks.Gameplay
{
    /// <summary>
    /// Khởi tạo service (Mock) và bind dữ liệu vào 24 PlotView trong FarmScene.
    /// Khi ghép API thật (OSD-18/OSD-71), chỉ cần inject implementation khác của IFarmActionService.
    /// </summary>
    public class FarmSceneBinder : MonoBehaviour
    {
        [SerializeField] private Transform farmPlotsContainer;

        public IFarmActionService FarmService { get; private set; }
        private readonly List<PlotView> _plotViews = new List<PlotView>();

        private async void Start()
        {
            if (farmPlotsContainer == null)
            {
                farmPlotsContainer = transform;
            }

            // Lấy toàn bộ PlotView và sắp xếp cố định từ trên xuống dưới, trái sang phải
            _plotViews.Clear();
            _plotViews.AddRange(
                farmPlotsContainer
                    .GetComponentsInChildren<PlotView>(true)
                    .OrderByDescending(p => Mathf.Round(p.transform.position.y * 10f))
                    .ThenBy(p => Mathf.Round(p.transform.position.x * 10f))
            );

            for (int i = 0; i < _plotViews.Count; i++)
            {
                _plotViews[i].SetSlotIndex(i);
            }

            FarmService = new MockFarmActionService(_plotViews.Count);
            List<VirtualPlotDto> plots = await FarmService.GetPlotsAsync();

            for (int i = 0; i < _plotViews.Count && i < plots.Count; i++)
            {
                _plotViews[i].BindData(plots[i]);
            }

            Debug.Log($"[OSD-15 Day 2] Bound {_plotViews.Count} plots. " +
                      $"Slot 0 ID={(_plotViews.Count > 0 ? _plotViews[0].VirtualPlotId : "N/A")}, " +
                      $"Slot 23 ID={(_plotViews.Count > 23 ? _plotViews[23].VirtualPlotId : "N/A")}");
        }
    }
}
