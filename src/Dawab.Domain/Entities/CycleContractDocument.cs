namespace Dawab.Domain.Entities;

public class CycleContractDocument : BaseEntity
{
    public Guid CycleId { get; set; }
    public Cycle Cycle { get; set; } = null!;
    public int PageNumber { get; set; }
    public string FileUrl { get; set; } = string.Empty;
}
