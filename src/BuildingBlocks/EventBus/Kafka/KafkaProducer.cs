using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace BuildingBlocks.EventBus.Kafka;

/// <summary>
/// Configuration Kafka Producer avec best practices
/// </summary>
public interface IKafkaProducer : IDisposable
{
    Task<DeliveryResult<string, string>> ProduceAsync(string topic, string key, object value);
    Task<DeliveryResult<string, string>> ProduceAsync(string topic, string key, string value);
}

public class KafkaProducer : IKafkaProducer
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaProducer> _logger;
    private bool _disposed;

    public KafkaProducer(ProducerConfig config, ILogger<KafkaProducer> logger)
    {
        _producer = new ProducerBuilder<string, string>(config)
            .SetErrorHandler((_, error) =>
            {
                logger.LogError($"Kafka Producer Error: {error.Reason}");
            })
            .SetLogHandler((_, logMessage) =>
            {
                logger.LogDebug($"Kafka Producer Log: {logMessage.Message}");
            })
            .Build();

        _logger = logger;
    }

    public async Task<DeliveryResult<string, string>> ProduceAsync(string topic, string key, object value)
    {
        var json = JsonConvert.SerializeObject(value);
        return await ProduceAsync(topic, key, json);
    }

    public async Task<DeliveryResult<string, string>> ProduceAsync(string topic, string key, string value)
    {
        try
        {
            var message = new Message<string, string>
            {
                Key = key,
                Value = value,
                Timestamp = new Timestamp(DateTime.UtcNow)
            };

            var result = await _producer.ProduceAsync(topic, message);

            _logger.LogInformation(
                "Message produced to {Topic} [Partition: {Partition}, Offset: {Offset}]",
                topic, result.Partition.Value, result.Offset.Value);

            return result;
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex, "Failed to produce message to {Topic}", topic);
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _producer?.Flush(TimeSpan.FromSeconds(10));
        _producer?.Dispose();
        _disposed = true;
    }
}

/// <summary>
/// Factory pour créer KafkaProducer avec configuration par défaut
/// </summary>
public static class KafkaProducerFactory
{
    public static ProducerConfig CreateConfig(string bootstrapServers, string clientId)
    {
        return new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            ClientId = clientId,
            Acks = Acks.All, // Attendre la réplication complète
            EnableIdempotence = true, // Exactly-once semantics
            MaxInFlight = 5, // Nombre max de requêtes en parallèle
            MessageTimeoutMs = 10000, // 10 secondes
            RequestTimeoutMs = 5000,
            CompressionType = CompressionType.Snappy, // Compression des messages
            RetryBackoffMs = 100,
            MessageSendMaxRetries = 3,
            // Batching pour performance
            LingerMs = 10, // Attendre 10ms avant d'envoyer
            BatchSize = 16384, // 16 KB
            // Durabilité
            EnableDeliveryReports = true
        };
    }
}
