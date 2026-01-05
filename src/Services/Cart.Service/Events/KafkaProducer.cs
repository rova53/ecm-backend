using Confluent.Kafka;
using Newtonsoft.Json;

namespace Cart.Service.Events;

public interface IKafkaProducer
{
    Task PublishAsync<T>(string topic, string key, T eventData);
}

public class KafkaProducer : IKafkaProducer, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaProducer> _logger;

    public KafkaProducer(IConfiguration configuration, ILogger<KafkaProducer> logger)
    {
        _logger = logger;

        var config = new ProducerConfig
        {
            BootstrapServers = configuration["Kafka:BootstrapServers"],
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = 10000,
            CompressionType = CompressionType.Snappy
        };

        _producer = new ProducerBuilder<string, string>(config).Build();
    }

    public async Task PublishAsync<T>(string topic, string key, T eventData)
    {
        try
        {
            var message = new Message<string, string>
            {
                Key = key,
                Value = JsonConvert.SerializeObject(eventData),
                Timestamp = new Timestamp(DateTime.UtcNow)
            };

            var result = await _producer.ProduceAsync(topic, message);

            _logger.LogInformation(
                $"Event published to Kafka - Topic: {topic}, Key: {key}, Partition: {result.Partition}, Offset: {result.Offset}");
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex, $"Failed to publish event to Kafka topic {topic}");
            throw;
        }
    }

    public void Dispose()
    {
        _producer?.Flush(TimeSpan.FromSeconds(10));
        _producer?.Dispose();
    }
}
