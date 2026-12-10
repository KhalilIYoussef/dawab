using Dawab.Application.DTOs.Cycles;
using Dawab.Application.DTOs.CycleLogs;

namespace Dawab.Web.ViewModels;

public class CycleDetailsViewModel
{
    public CycleDto Cycle { get; set; } = null!;
    public List<CycleLogDto> Logs { get; set; } = new();
    public bool CanDownloadSaleReceipt { get; set; }
    public bool IsAdmin { get; set; }
    public bool BreederKycVerified { get; set; }
    public bool BreederPhysicalPapersVerified { get; set; }
    public string? BreederFarmName { get; set; }
    public string? BreederPhone { get; set; }
    public int BreederAvailableSpace { get; set; }
    public int BreederSpaceLimit { get; set; }
}
