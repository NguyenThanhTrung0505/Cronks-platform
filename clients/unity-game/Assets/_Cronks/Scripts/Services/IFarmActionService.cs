using System.Collections.Generic;
using System.Threading.Tasks;
using Cronks.Data;

namespace Cronks.Services
{
    public interface IFarmActionService
    {
        Task<List<VirtualPlotDto>> GetPlotsAsync();
        Task<List<CropCatalogItemDto>> GetCropCatalogAsync();
        Task<int> GetPlayerLevelAsync();
        Task<int> GetSeedCountAsync(int cropId);
        Task<int> GetProduceCountAsync(int cropId);

        /// <summary>
        /// Thực hiện hành động nông trại (plant, water, harvest, clear).
        /// idempotencyKey: UUID v4 mới cho mỗi ý định bấm; giữ nguyên khi retry do lỗi mạng.
        /// </summary>
        Task<FarmActionResultDto> ExecuteActionAsync(FarmActionRequestDto request, string idempotencyKey);

        /// <summary>
        /// Lấy chỉ số IoT mới nhất theo physical_plot_id (DEC-20261216-04).
        /// </summary>
        Task<PhysicalPlotInfoDto> GetPhysicalPlotLatestAsync(string physicalPlotId);
    }
}
