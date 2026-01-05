using Confluent.Kafka;
using Newtonsoft.Json;
using Order.Service.Events;

namespace Order.Service.Events.Producers;

public interface IKafkaProducer
{
    Task PublishAsync<T>(string topic, T message, string key) where T : class;
}

public class KafkaProducer : IKafkaProducer
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaProducer> _logger;

    public KafkaProducer(IConfiguration configuration, ILogger<KafkaProducer> logger)
    {
        _logger = logger;

        var config = new ProducerConfig
        {
            BootstrapServers = configuration["Kafka:BootstrapServers"],
            Acks = Acks.All, // Attendre la confirmation de tous les replicas
            EnableIdempotence = true, // Éviter les doublons
            CompressionType = CompressionType.Snappy,
            MaxInFlight = 5,
            MessageSendMaxRetries = 3
        };

        _producer = new ProducerBuilder<string, string>(config).Build();
    }

    public async Task PublishAsync<T>(string topic, T message, string key) where T : class
    {
        try
        {
            var json = JsonConvert.SerializeObject(message);

            var kafkaMessage = new Message<string, string>
            {
                Key = key,
                Value = json,
                Headers = new Headers
                {
                    { "message-type", System.Text.Encoding.UTF8.GetBytes(typeof(T).Name) },
                    { "timestamp", System.Text.Encoding.UTF8.GetBytes(DateTime.UtcNow.ToString("O")) }
                }
            };

            var deliveryResult = await _producer.ProduceAsync(topic, kafkaMessage);

            _logger.LogInformation(
                "Message published to Kafka. Topic: {Topic}, Partition: {Partition}, Offset: {Offset}",
                deliveryResult.Topic, deliveryResult.Partition.Value, deliveryResult.Offset.Value);
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex, "Error publishing message to Kafka topic {Topic}", topic);
            throw;
        }
    }
}