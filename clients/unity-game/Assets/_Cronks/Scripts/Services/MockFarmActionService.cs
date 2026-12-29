using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cronks.Data;

namespace Cronks.Services
{
    public class MockFarmActionService : IFarmActionService
    {
        public int SimulatedLatencyMs { get; set; } = 150;
        public bool SimulateNetworkError { get; set; } = false;
        public bool SimulateTimeout { get; set; } = false;

        private int _playerLevel = 3;
        private readonly List<CropCatalogItemDto> _catalog = new List<CropCatalogItemDto>();
        private readonly Dictionary<int, int> _seedInventory = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _produceInventory = new Dictionary<int, int>();
        private readonly Dictionary<string, VirtualPlotDto> _plotsById = new Dictionary<string, VirtualPlotDto>();
        private readonly Dictionary<string, PhysicalPlotInfoDto> _physicalPlotsById = new Dictionary<string, PhysicalPlotInfoDto>();
        private readonly Dictionary<string, FarmActionResultDto> _idempotencyCache = new Dictionary<string, FarmActionResultDto>();
        private readonly Random _rng = new Random();

        public MockFarmActionService(int slotCount = 24)
        {
            SeedMockCatalog();
            SeedMockPhysicalPlots();
            SeedMockVirtualPlots(slotCount);
        }

        private void SeedMockCatalog()
        {
            // Tham số mẫu từ Detailed GDD §27 (PROPOSED - chỉ dùng cho Mock)
            _catalog.Add(new CropCatalogItemDto { crop_id = 1, display_name = "Cà rốt", unlock_level = 1, growth_minutes = 30, water_interval_min = 15, yield_min = 2, yield_max = 4 });
            _catalog.Add(new CropCatalogItemDto { crop_id = 2, display_name = "Cà chua", unlock_level = 2, growth_minutes = 60, water_interval_min = 20, yield_min = 3, yield_max = 5 });
            _catalog.Add(new CropCatalogItemDto { crop_id = 3, display_name = "Bắp", unlock_level = 3, growth_minutes = 90, water_interval_min = 30, yield_min = 4, yield_max = 6 });
            _catalog.Add(new CropCatalogItemDto { crop_id = 4, display_name = "Dâu tây", unlock_level = 4, growth_minutes = 120, water_interval_min = 30, yield_min = 4, yield_max = 8 });

            _seedInventory[1] = 10;
            _seedInventory[2] = 5;
            _seedInventory[3] = 3;
            _seedInventory[4] = 2; // Level 3 < unlock_level 4 -> dùng test LEVEL_TOO_LOW
        }

        private void SeedMockPhysicalPlots()
        {
            string nowUtc = DateTime.UtcNow.ToString("o");
            string pPlotId = "11111111-1111-4111-8111-111111111101";

            _physicalPlotsById[pPlotId] = new PhysicalPlotInfoDto
            {
                physical_plot_id = pPlotId,
                plot_name = "Luống Cà rốt #01 (Vườn thật)",
                active_batch_crop_id = 1,
                image_url = null,
                image_updated_at = null,
                readings = new List<SensorReadingDto>
                {
                    new SensorReadingDto { metric = SensorMetric.Temperature, has_value = true, value = 27.5, unit = "C", measured_at = nowUtc, availability = DataAvailability.Live, alert_level = AlertLevel.None },
                    new SensorReadingDto { metric = SensorMetric.SoilMoisture, has_value = true, value = 48.0, unit = "%", measured_at = nowUtc, availability = DataAvailability.Live, alert_level = AlertLevel.None },
                    new SensorReadingDto { metric = SensorMetric.Humidity, has_value = true, value = 70.0, unit = "%", measured_at = nowUtc, availability = DataAvailability.Live, alert_level = AlertLevel.None }
                }
            };
        }

        private void SeedMockVirtualPlots(int slotCount)
        {
            string linkedPhysicalId = _physicalPlotsById.Keys.First();

            for (int i = 0; i < slotCount; i++)
            {
                string plotId = Guid.NewGuid().ToString();
                var plot = new VirtualPlotDto
                {
                    virtual_plot_id = plotId,
                    slot_index = i,
                    status = VirtualPlotStatus.Empty,
                    crop_id = null,
                    crop_name = string.Empty,
                    stage_no = 0,
                    progress_pct = 0f,
                    health = 100,
                    water_level = 0,
                    delay_minutes = 0,
                    // Gắn sẵn 2 ô đầu tiên vào ô thật để tiện test chế độ IoT-linked
                    physical_plot_id = (i < 2) ? linkedPhysicalId : null
                };
                _plotsById[plotId] = plot;
            }
        }

        public async Task<List<VirtualPlotDto>> GetPlotsAsync()
        {
            await SimulateDelayAsync();
            return _plotsById.Values
                .OrderBy(p => p.slot_index)
                .Select(ClonePlot)
                .ToList();
        }

        public async Task<List<CropCatalogItemDto>> GetCropCatalogAsync()
        {
            await SimulateDelayAsync();
            return new List<CropCatalogItemDto>(_catalog);
        }

        public Task<int> GetPlayerLevelAsync() => Task.FromResult(_playerLevel);

        public Task<int> GetSeedCountAsync(int cropId) =>
            Task.FromResult(_seedInventory.TryGetValue(cropId, out int count) ? count : 0);

        public Task<int> GetProduceCountAsync(int cropId) =>
            Task.FromResult(_produceInventory.TryGetValue(cropId, out int count) ? count : 0);

        public async Task<PhysicalPlotInfoDto> GetPhysicalPlotLatestAsync(string physicalPlotId)
        {
            await SimulateDelayAsync();
            if (string.IsNullOrEmpty(physicalPlotId) || !_physicalPlotsById.TryGetValue(physicalPlotId, out var info))
            {
                return null;
            }
            return info;
        }

        public async Task<FarmActionResultDto> ExecuteActionAsync(FarmActionRequestDto request, string idempotencyKey)
        {
            await SimulateDelayAsync();

            if (SimulateTimeout)
            {
                return Fail(CronksErrorCodes.RequestTimeout, "Yêu cầu quá thời gian chờ (giả lập).");
            }

            if (SimulateNetworkError)
            {
                return Fail(CronksErrorCodes.NetworkError, "Mất kết nối máy chủ (giả lập).");
            }

            if (string.IsNullOrWhiteSpace(idempotencyKey))
            {
                return Fail(CronksErrorCodes.ValidationError, "Thiếu Idempotency-Key.");
            }

            // Contract §5.1: Trùng Idempotency-Key trả lại đúng kết quả cũ, không làm lại
            if (_idempotencyCache.TryGetValue(idempotencyKey, out var cached))
            {
                return new FarmActionResultDto
                {
                    success = cached.success,
                    error_code = cached.error_code,
                    error_message = cached.error_message,
                    is_replayed = true,
                    updated_plot = cached.updated_plot != null ? ClonePlot(cached.updated_plot) : null,
                    yield_quantity = cached.yield_quantity,
                    remaining_seed_count = cached.remaining_seed_count,
                    total_produce_count = cached.total_produce_count
                };
            }

            if (request == null || string.IsNullOrEmpty(request.virtual_plot_id) || !_plotsById.TryGetValue(request.virtual_plot_id, out var plot))
            {
                return Fail(CronksErrorCodes.ValidationError, "Không tìm thấy ô đất ảo hợp lệ.");
            }

            FarmActionResultDto result = request.action_type switch
            {
                FarmActionType.Plant => HandlePlant(plot, request.crop_id),
                FarmActionType.Water => HandleWater(plot),
                FarmActionType.Harvest => HandleHarvest(plot),
                FarmActionType.Clear => HandleClear(plot),
                _ => Fail(CronksErrorCodes.ValidationError, "Hành động không được hỗ trợ.")
            };

            if (result.success)
            {
                _idempotencyCache[idempotencyKey] = result;
            }

            return result;
        }

        private FarmActionResultDto HandlePlant(VirtualPlotDto plot, int? cropId)
        {
            if (plot.status != VirtualPlotStatus.Empty)
            {
                return Fail(CronksErrorCodes.PlotNotReady, "Chỉ có thể gieo hạt trên ô đất trống.");
            }

            if (!cropId.HasValue)
            {
                return Fail(CronksErrorCodes.ValidationError, "Chưa chọn giống cây.");
            }

            var crop = _catalog.FirstOrDefault(c => c.crop_id == cropId.Value);
            if (crop == null)
            {
                return Fail(CronksErrorCodes.ValidationError, "Giống cây không tồn tại.");
            }

            if (_playerLevel < crop.unlock_level)
            {
                return Fail(CronksErrorCodes.LevelTooLow, $"Cần cấp {crop.unlock_level} để trồng {crop.display_name}.");
            }

            if (!_seedInventory.TryGetValue(crop.crop_id, out int seedCount) || seedCount < 1)
            {
                return Fail(CronksErrorCodes.NotEnoughItem, "Không đủ hạt giống trong kho.");
            }

            // Nếu ô đang liên kết IoT -> kiểm tra khớp giống với batch thật đang growing
            if (!string.IsNullOrEmpty(plot.physical_plot_id) &&
                _physicalPlotsById.TryGetValue(plot.physical_plot_id, out var pPlot))
            {
                if (!pPlot.active_batch_crop_id.HasValue || pPlot.active_batch_crop_id.Value != crop.crop_id)
                {
                    return Fail(CronksErrorCodes.BatchCropMismatch, "Ô liên kết chỉ được gieo đúng giống của vụ thật đang trồng.");
                }
            }

            DateTime now = DateTime.UtcNow;
            _seedInventory[crop.crop_id] = seedCount - 1;

            plot.status = VirtualPlotStatus.Growing;
            plot.crop_id = crop.crop_id;
            plot.crop_name = crop.display_name;
            plot.stage_no = 1;
            plot.progress_pct = 0f;
            plot.health = 100;
            plot.water_level = 100; // GD-07: Water = 100 khi trồng
            plot.delay_minutes = 0;
            plot.planted_at = now.ToString("o");
            plot.last_watered_at = now.ToString("o");
            plot.harvest_ready_at = now.AddMinutes(crop.growth_minutes).ToString("o");

            return new FarmActionResultDto
            {
                success = true,
                updated_plot = ClonePlot(plot),
                remaining_seed_count = _seedInventory[crop.crop_id]
            };
        }

        private FarmActionResultDto HandleWater(VirtualPlotDto plot)
        {
            // GD-07: Cho phép tưới khi growing và harvestable
            if (plot.status != VirtualPlotStatus.Growing && plot.status != VirtualPlotStatus.Harvestable)
            {
                return Fail(CronksErrorCodes.PlotNotReady, "Chỉ có thể tưới cây đang phát triển hoặc đã đến hạn thu hoạch.");
            }

            plot.water_level = 100;
            plot.last_watered_at = DateTime.UtcNow.ToString("o");

            return new FarmActionResultDto
            {
                success = true,
                updated_plot = ClonePlot(plot)
            };
        }

        private FarmActionResultDto HandleHarvest(VirtualPlotDto plot)
        {
            if (plot.status != VirtualPlotStatus.Harvestable || !plot.crop_id.HasValue)
            {
                return Fail(CronksErrorCodes.PlotNotReady, "Cây chưa sẵn sàng để thu hoạch.");
            }

            var crop = _catalog.FirstOrDefault(c => c.crop_id == plot.crop_id.Value);
            int yield = crop != null ? _rng.Next(crop.yield_min, crop.yield_max + 1) : 1;

            int cid = plot.crop_id.Value;
            _produceInventory[cid] = (_produceInventory.TryGetValue(cid, out int cur) ? cur : 0) + yield;

            // GD-04: Đưa ô về empty nhưng GIỮ NGUYÊN physical_plot_id
            ResetPlotToEmptyKeepingLink(plot);

            return new FarmActionResultDto
            {
                success = true,
                updated_plot = ClonePlot(plot),
                yield_quantity = yield,
                total_produce_count = _produceInventory[cid]
            };
        }

        private FarmActionResultDto HandleClear(VirtualPlotDto plot)
        {
            if (plot.status != VirtualPlotStatus.Withered)
            {
                return Fail(CronksErrorCodes.PlotNotReady, "Chỉ có thể dọn cây đã héo.");
            }

            // GD-04: Đưa ô về empty, không yield, GIỮ NGUYÊN physical_plot_id
            ResetPlotToEmptyKeepingLink(plot);

            return new FarmActionResultDto
            {
                success = true,
                updated_plot = ClonePlot(plot),
                yield_quantity = 0
            };
        }

        private static void ResetPlotToEmptyKeepingLink(VirtualPlotDto plot)
        {
            plot.status = VirtualPlotStatus.Empty;
            plot.crop_id = null;
            plot.crop_name = string.Empty;
            plot.stage_no = 0;
            plot.progress_pct = 0f;
            plot.health = 100;
            plot.water_level = 0;
            plot.delay_minutes = 0;
            plot.planted_at = null;
            plot.last_watered_at = null;
            plot.harvest_ready_at = null;
        }

        private async Task SimulateDelayAsync()
        {
            if (SimulatedLatencyMs > 0)
            {
                await Task.Delay(SimulatedLatencyMs);
            }
        }

        private static FarmActionResultDto Fail(string code, string message) => new FarmActionResultDto
        {
            success = false,
            error_code = code,
            error_message = message
        };

        private static VirtualPlotDto ClonePlot(VirtualPlotDto src) => new VirtualPlotDto
        {
            virtual_plot_id = src.virtual_plot_id,
            slot_index = src.slot_index,
            status = src.status,
            crop_id = src.crop_id,
            crop_name = src.crop_name,
            stage_no = src.stage_no,
            progress_pct = src.progress_pct,
            health = src.health,
            water_level = src.water_level,
            planted_at = src.planted_at,
            last_watered_at = src.last_watered_at,
            harvest_ready_at = src.harvest_ready_at,
            delay_minutes = src.delay_minutes,
            physical_plot_id = src.physical_plot_id
        };
    }
}
