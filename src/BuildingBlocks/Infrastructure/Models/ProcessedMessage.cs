using BuildingBlocks.Common.Models;

namespace BuildingBlocks.Infrastructure.Models;

/// <summary>
/// Table pour tracking des messages Kafka traités (idempotence)
/// </summary>
public class ProcessedMessage : BaseEntity
{
    public Guid MessageId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public int Partition { get; set; }
    public long Offset { get; set; }
    public string ConsumerGroup { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; }
    public string? ProcessingResult { get; set; }
    public bool IsSuccess { get; set; } = true;
    public int RetryCount { get; set; } = 0;
    public string? ErrorMessage { get; set; }
}
