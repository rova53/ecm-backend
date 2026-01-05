using BuildingBlocks.Common.Models;

namespace Config.Service.Models;

public class TenantConfiguration : BaseEntity
{
    public string TenantId { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public Dictionary<string, string> Settings { get; set; } = new();
    public bool IsActive { get; set; } = true;
}
