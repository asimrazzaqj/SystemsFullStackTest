using System.ComponentModel.DataAnnotations;

namespace Domain.Entities;

public class IdempotencyKey
{
    [Key]
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public Guid OrderId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
