using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cronks.Data;
using Cronks.Services;
using UnityEngine;

namespace Cronks.Gameplay
{
    /// <summary>
    /// Điều phối hành động nông trại (plant/water/harvest/clear), khóa gửi lặp khi request đang chờ
    /// và đồng bộ kết quả từ IFarmActionService xuống các PlotView.
    /// </summary>
    public class FarmGameplayController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private FarmSceneBinder sceneBinder;
        [SerializeField] private PlotInputController inputController;

        [Header("Day 3 Test Harness (Tắt khi có Canvas UI ở Ngày 4)")]
        [SerializeField] private bool showDay3DebugHud = true;

        public bool IsRequestPending { get; private set; }
        public string LastStatusMessage { get; private set; } = "Chạm một ô đất để bắt đầu.";

        private int _carrotSeeds;
        private int _tomatoSeeds;
        private int _carrotProduce;
        private int _tomatoProduce;

        private FarmActionRequestDto _lastRequest;
        private string _lastIdempotencyKey;

        private void Awake()
        {
            if (sceneBinder == null) sceneBinder = GetComponent<FarmSceneBinder>();
            if (inputController == null) inputController = GetComponent<PlotInputController>();
        }

        private void OnEnable()
        {
            if (sceneBinder != null) sceneBinder.OnBound += HandleSceneBound;
            if (inputController != null) inputController.OnPlotSelected += HandlePlotSelected;
        }

        private void OnDisable()
        {
            if (sceneBinder != null) sceneBinder.OnBound -= HandleSceneBound;
            if (inputController != null) inputController.OnPlotSelected -= HandlePlotSelected;
        }

        private async void HandleSceneBound()
        {
            await RefreshInventorySummaryAsync();
            RefreshIotIndicators();
        }

        private void HandlePlotSelected(PlotView plot)
        {
            if (plot == null || plot.CurrentData == null) return;
            var d = plot.CurrentData;
            string mode = string.IsNullOrEmpty(d.physical_plot_id) ? "Thường" : "IoT-Linked";
            LastStatusMessage = $"Đang chọn Slot #{plot.SlotIndex} ({mode}) — {d.status.ToApiString()}";
        }

        public async Task ExecuteSelectedPlotActionAsync(FarmActionType actionType, int? cropId = null)
        {
            if (IsRequestPending)
            {
                LastStatusMessage = "Đang xử lý yêu cầu trước, vui lòng chờ...";
                return;
            }

            if (sceneBinder == null || !sceneBinder.IsBound || inputController == null || inputController.SelectedPlot == null)
            {
                LastStatusMessage = "Hãy chạm chọn một ô đất trước.";
                return;
            }

            var req = new FarmActionRequestDto
            {
                virtual_plot_id = inputController.SelectedPlot.VirtualPlotId,
                action_type = actionType,
                crop_id = cropId
            };
            string key = Guid.NewGuid().ToString();

            _lastRequest = req;
            _lastIdempotencyKey = key;

            await SendActionInternalAsync(req, key);
        }

        public async Task ReplayLastActionSameKeyAsync()
        {
            if (IsRequestPending) return;
            if (_lastRequest == null || string.IsNullOrEmpty(_lastIdempotencyKey))
            {
                LastStatusMessage = "Chưa có hành động nào trước đó để test replay.";
                return;
            }

            await SendActionInternalAsync(_lastRequest, _lastIdempotencyKey);
        }

        private async Task SendActionInternalAsync(FarmActionRequestDto req, string idempotencyKey)
        {
            IsRequestPending = true;
            LastStatusMessage = $"Đang gửi {req.action_type.ToApiString()}...";

            try
            {
                FarmActionResultDto result = await sceneBinder.FarmService.ExecuteActionAsync(req, idempotencyKey);

                if (!result.success)
                {
                    LastStatusMessage = $"[LỖI {result.error_code}] {result.error_message}";
                    Debug.LogWarning($"[OSD-15] Action {req.action_type} failed: {result.error_code} - {result.error_message}");
                    return;
                }

                if (result.updated_plot != null)
                {
                    PlotView view = sceneBinder.FindViewByPlotId(result.updated_plot.virtual_plot_id);
                    if (view != null)
                    {
                        view.BindData(result.updated_plot);
                    }
                }

                await RefreshInventorySummaryAsync();
                RefreshIotIndicators();

                string replayTag = result.is_replayed ? " [REPLAYED - cùng Idempotency-Key]" : string.Empty;
                string yieldTag = result.yield_quantity > 0 ? $" (+{result.yield_quantity} nông sản)" : string.Empty;
                LastStatusMessage = $"OK: {req.action_type.ToApiString()}{yieldTag}{replayTag}";
                Debug.Log($"[OSD-15] {LastStatusMessage} | Plot={req.virtual_plot_id}");
            }
            finally
            {
                IsRequestPending = false;
            }
        }

        private async Task RefreshInventorySummaryAsync()
        {
            if (sceneBinder == null || sceneBinder.FarmService == null) return;
            _carrotSeeds = await sceneBinder.FarmService.GetSeedCountAsync(1);
            _tomatoSeeds = await sceneBinder.FarmService.GetSeedCountAsync(2);
            _carrotProduce = await sceneBinder.FarmService.GetProduceCountAsync(1);
            _tomatoProduce = await sceneBinder.FarmService.GetProduceCountAsync(2);
        }

        private void RefreshIotIndicators()
        {
            if (sceneBinder == null || !(sceneBinder.FarmService is MockFarmActionService mock)) return;

            foreach (var view in sceneBinder.PlotViews)
            {
                view.UpdateIotIndicator(mock.CurrentMockIotAlert, mock.CurrentMockIotAvailability);
            }
        }

        private void RunMockTicks(int ticks)
        {
            if (sceneBinder == null || !(sceneBinder.FarmService is MockFarmActionService mock)) return;
            List<VirtualPlotDto> updated = mock.AdvanceTicks(ticks);
            sceneBinder.ApplyPlotsToViews(updated);
            RefreshIotIndicators();
            LastStatusMessage = $"Đã chạy +{ticks} tick (mô phỏng {ticks} phút).";
        }

        private void SetMockIot(AlertLevel alert, DataAvailability availability, string label)
        {
            if (sceneBinder == null || !(sceneBinder.FarmService is MockFarmActionService mock)) return;
            mock.SetMockIotCondition(alert, availability);
            RefreshIotIndicators();
            LastStatusMessage = $"IoT vườn thật -> {label}";
        }

        private void OnGUI()
        {
            if (!showDay3DebugHud || sceneBinder == null || !sceneBinder.IsBound) return;

            const float width = 330f;
            float x = Screen.width - width - 16f;
            GUILayout.BeginArea(new Rect(x, 16f, width, Screen.height - 32f), "OSD-15 Day 3 — Lifecycle Tester", GUI.skin.window);

            PlotView selected = inputController != null ? inputController.SelectedPlot : null;
            VirtualPlotDto d = selected != null ? selected.CurrentData : null;

            GUILayout.Label($"Kho hạt: Cà rốt={_carrotSeeds} | Cà chua={_tomatoSeeds}");
            GUILayout.Label($"Nông sản: Cà rốt={_carrotProduce} | Cà chua={_tomatoProduce}");
            GUILayout.Space(6);

            if (d == null)
            {
                GUILayout.Label("Chưa chọn ô nào. Click vào 1 ô đất bên trái.");
            }
            else
            {
                bool isLinked = !string.IsNullOrEmpty(d.physical_plot_id);
                GUILayout.Label($"Slot #{selected.SlotIndex} | Chế độ: {(isLinked ? "IoT-Linked" : "Thường")}");
                GUILayout.Label($"Status: {d.status.ToApiString()} | Cây: {(string.IsNullOrEmpty(d.crop_name) ? "-" : d.crop_name)}");
                GUILayout.Label($"Stage: {d.stage_no} | Progress: {d.progress_pct:0.0}% | Delay: {d.delay_minutes}m");
                GUILayout.Label($"Health: {d.health}/100 | Water ảo: {d.water_level}/100");
            }

            GUILayout.Space(8);
            GUI.enabled = !IsRequestPending && d != null;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Plant Cà rốt (Lv1)")) _ = ExecuteSelectedPlotActionAsync(FarmActionType.Plant, 1);
            if (GUILayout.Button("Plant Cà chua (Lv2)")) _ = ExecuteSelectedPlotActionAsync(FarmActionType.Plant, 2);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Water (Tưới)")) _ = ExecuteSelectedPlotActionAsync(FarmActionType.Water);
            if (GUILayout.Button("Harvest (Thu)")) _ = ExecuteSelectedPlotActionAsync(FarmActionType.Harvest);
            if (GUILayout.Button("Clear (Dọn)")) _ = ExecuteSelectedPlotActionAsync(FarmActionType.Clear);
            GUILayout.EndHorizontal();

            GUI.enabled = !IsRequestPending;
            if (GUILayout.Button("Replay Last Key (Test Idempotency)"))
            {
                _ = ReplayLastActionSameKeyAsync();
            }

            GUILayout.Space(10);
            GUILayout.Label("--- Mô phỏng Tick & IoT (Mock) ---");
            if (sceneBinder.FarmService is MockFarmActionService mock)
            {
                GUILayout.Label($"IoT hiện tại: {mock.CurrentMockIotAvailability.ToApiString()} / {mock.CurrentMockIotAlert}");

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+1 Tick")) RunMockTicks(1);
                if (GUILayout.Button("+10 Ticks")) RunMockTicks(10);
                if (GUILayout.Button("+30 Ticks")) RunMockTicks(30);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("IoT OK")) SetMockIot(AlertLevel.None, DataAvailability.Live, "Live OK (+1 HP)");
                if (GUILayout.Button("IoT WARN")) SetMockIot(AlertLevel.Warn, DataAvailability.Live, "Live WARN (-1 HP)");
                if (GUILayout.Button("IoT CRIT")) SetMockIot(AlertLevel.Critical, DataAvailability.Live, "Live CRITICAL (-3 HP + delay)");
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("IoT STALE")) SetMockIot(AlertLevel.None, DataAvailability.Stale, "STALE (GD-06: bỏ qua IoT)");
                if (GUILayout.Button("IoT NO_DATA")) SetMockIot(AlertLevel.None, DataAvailability.NoData, "NO_DATA (GD-06: bỏ qua IoT)");
                GUILayout.EndHorizontal();

                GUI.enabled = !IsRequestPending && d != null && d.status == VirtualPlotStatus.Growing;
                if (GUILayout.Button("Ép GD-03 (Health=1, còn 1m chín)"))
                {
                    if (mock.ForceNearHarvestLowHealthForTest(d.virtual_plot_id))
                    {
                        sceneBinder.ApplyPlotsToViews(mock.GetPlotsSnapshotSync());
                        LastStatusMessage = "Đã set Health=1 & còn 1m chín. Bấm '+1 Tick' để kiểm chứng GD-03!";
                    }
                }
            }

            GUI.enabled = true;
            GUILayout.Space(8);
            GUILayout.Label($"Log: {LastStatusMessage}");
            GUILayout.EndArea();
        }
    }
}
