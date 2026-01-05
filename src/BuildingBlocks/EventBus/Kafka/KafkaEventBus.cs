using BuildingBlocks.EventBus.Abstractions;
using BuildingBlocks.EventBus.Events;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace BuildingBlocks.EventBus.Kafka;

public class KafkaEventBus : IEventBus
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaEventBus> _logger;

    public KafkaEventBus(string bootstrapServers, ILogger<KafkaEventBus> logger)
    {
        var config = new ProducerConfig
        {
            BootstrapServers = bootstrapServers,
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = 10000
        };

        _producer = new ProducerBuilder<string, string>(config).Build();
        _logger = logger;
    }

    public async Task PublishAsync<TEvent>(TEvent @event, string topic) where TEvent : IntegrationEvent
    {
        try
        {
            var message = JsonConvert.SerializeObject(@event);
            var kafkaMessage = new Message<string, string>
            {
                Key = @event.EventId.ToString(),
                Value = message
            };

            var result = await _producer.ProduceAsync(topic, kafkaMessage);
            _logger.LogInformation($"Event {@event.EventType} published to {topic} - Partition: {result.Partition}, Offset: {result.Offset}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error publishing event {@event.EventType} to {topic}");
            throw;
        }
    }

    public async Task SubscribeAsync<TEvent>(string topic, Func<TEvent, Task> handler) where TEvent : IntegrationEvent
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = _producer.Name,
            GroupId = $"{topic}-consumer-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(topic);

        try
        {
            while (true)
            {
                var consumeResult = consumer.Consume();
                var @event = JsonConvert.DeserializeObject<TEvent>(consumeResult.Message.Value);

                if (@event != null)
                {
                    await handler(@event);
                    consumer.Commit(consumeResult);
                    _logger.LogInformation($"Event processed from {topic} - Offset: {consumeResult.Offset}");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error consuming from {topic}");
            throw;
        }
    }
}
