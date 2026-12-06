namespace Dawab.Domain.Entities;

public class CycleAnimalRegistration : BaseEntity
{
    public Guid CycleId { get; set; }
    public Cycle Cycle { get; set; } = null!;
    public string RegistrationNumber { get; set; } = string.Empty;
}
