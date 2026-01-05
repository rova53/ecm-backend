using BuildingBlocks.Common.Models;

namespace Notification.Service.Models;

public class EmailTemplate : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string TemplatePath { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class NotificationLog : BaseEntity
{
    public string Type { get; set; } = string.Empty; // Email, SMS, Push
    public string Recipient { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty; // Sent, Failed, Pending, Retrying
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }
    public DateTime? SentAt { get; set; }
    public string? EventId { get; set; } // Kafka MessageId pour traçabilité
    public string? OrderNumber { get; set; }
    public string? UserId { get; set; }
}