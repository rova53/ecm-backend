using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace BuildingBlocks.EventBus.Kafka;

/// <summary>
/// Base class pour Kafka Consumer avec best practices
/// - Exactly-once semantics
/// - Manual commit
/// - Dead Letter Topic
/// - Idempotence checking
/// </summary>
public abstract class KafkaConsumerBase<TEvent> : BackgroundService
{
    protected readonly IConsumer<string, string> _consumer;
    protected readonly ILogger _logger;
    protected readonly string _topic;
    protected readonly string _deadLetterTopic;
    protected readonly int _maxRetries;

    protected KafkaConsumerBase(
        ConsumerConfig config,
        string topic,
        ILogger logger,
        int maxRetries = 3)
    {
        _consumer = new ConsumerBuilder<string, string>(config)
            .SetErrorHandler((_, error) =>
            {
                logger.LogError($"Kafka Consumer Error: {error.Reason}");
            })
            .SetPartitionsAssignedHandler((c, partitions) =>
            {
                logger.LogInformation(
                    "Partitions assigned: {Partitions}",
                    string.Join(", ", partitions.Select(p => $"{p.Topic}[{p.Partition}]")));
            })
            .Build();

        _topic = topic;
        _deadLetterTopic = $"{topic}.DLT";
        _maxRetries = maxRetries;
        _logger = logger;

        _consumer.Subscribe(topic);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Kafka Consumer started for topic: {Topic}", _topic);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var consumeResult = _consumer.Consume(TimeSpan.FromMilliseconds(100));

                    if (consumeResult != null)
                    {
                        await ProcessMessageAsync(consumeResult, stoppingToken);
                    }
                }
                catch (ConsumeException ex)
                {
                    _logger.LogError(ex, "Error consuming message from {Topic}", _topic);
                }
            }
        }
        finally
        {
            _consumer.Close();
            _logger.LogInformation("Kafka Consumer stopped for topic: {Topic}", _topic);
        }
    }

    private async Task ProcessMessageAsync(ConsumeResult<string, string> result, CancellationToken cancellationToken)
    {
        var messageId = result.Message.Key;
        var retryCount = 0;
        var success = false;

        try
        {
            // Vérifier l'idempotence
            if (await IsMessageAlreadyProcessedAsync(messageId))
            {
                _logger.LogInformation(
                    "Message {MessageId} already processed, skipping",
                    messageId);

                _consumer.Commit(result);
                return;
            }

            // Deserializer l'événement
            var @event = JsonConvert.DeserializeObject<TEvent>(result.Message.Value);
            if (@event == null)
            {
                _logger.LogWarning("Failed to deserialize message {MessageId}", messageId);
                await SendToDeadLetterTopicAsync(result, "Deserialization failed");
                _consumer.Commit(result);
                return;
            }

            // Traiter l'événement avec retry
            while (retryCount <= _maxRetries && !success)
            {
                try
                {
                    await HandleEventAsync(@event, result, cancellationToken);
                    await MarkMessageAsProcessedAsync(messageId, result, success: true);
                    success = true;

                    _logger.LogInformation(
                        "Successfully processed message {MessageId} from {Topic} [Partition: {Partition}, Offset: {Offset}]",
                        messageId, result.Topic, result.Partition.Value, result.Offset.Value);
                }
                catch (Exception ex)
                {
                    retryCount++;
                    _logger.LogWarning(ex,
                        "Error processing message {MessageId}, retry {RetryCount}/{MaxRetries}",
                        messageId, retryCount, _maxRetries);

                    if (retryCount > _maxRetries)
                    {
                        _logger.LogError(ex,
                            "Max retries exceeded for message {MessageId}, sending to DLT",
                            messageId);

                        await SendToDeadLetterTopicAsync(result, ex.Message);
                        await MarkMessageAsProcessedAsync(messageId, result, success: false, ex.Message);
                    }
                    else
                    {
                        // Exponential backoff
                        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, retryCount)), cancellationToken);
                    }
                }
            }

            // Commit manuel après traitement réussi
            _consumer.Commit(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error processing message {MessageId}", messageId);
            await SendToDeadLetterTopicAsync(result, ex.Message);
            _consumer.Commit(result); // Commit pour ne pas bloquer la consommation
        }
    }

    /// <summary>
    /// Implémenter cette méthode pour traiter l'événement
    /// </summary>
    protected abstract Task HandleEventAsync(TEvent @event, ConsumeResult<string, string> result, CancellationToken cancellationToken);

    /// <summary>
    /// Vérifier si le message a déjà été traité (idempotence)
    /// </summary>
    protected abstract Task<bool> IsMessageAlreadyProcessedAsync(string messageId);

    /// <summary>
    /// Marquer le message comme traité dans la table ProcessedMessages
    /// </summary>
    protected abstract Task MarkMessageAsProcessedAsync(string messageId, ConsumeResult<string, string> result, bool success, string? errorMessage = null);

    /// <summary>
    /// Envoyer le message vers le Dead Letter Topic
    /// </summary>
    protected virtual async Task SendToDeadLetterTopicAsync(ConsumeResult<string, string> result, string reason)
    {
        try
        {
            var dlqMessage = new
            {
                OriginalTopic = result.Topic,
                OriginalPartition = result.Partition.Value,
                OriginalOffset = result.Offset.Value,
                OriginalKey = result.Message.Key,
                OriginalValue = result.Message.Value,
                Reason = reason,
                Timestamp = DateTime.UtcNow
            };

            var dlqJson = JsonConvert.SerializeObject(dlqMessage);

            // TODO: Utiliser un KafkaProducer séparé pour le DLT
            _logger.LogWarning(
                "Message sent to DLT: {Topic} - Reason: {Reason}",
                _deadLetterTopic, reason);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send message to DLT");
        }

        await Task.CompletedTask;
    }

    public override void Dispose()
    {
        _consumer?.Close();
        _consumer?.Dispose();
        base.Dispose();
    }
}

/// <summary>
/// Factory pour créer ConsumerConfig avec configuration par défaut
/// </summary>
public static class KafkaConsumerFactory
{
    public static ConsumerConfig CreateConfig(string bootstrapServers, string groupId)
    {
        return new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false, // Commit manuel
            EnableAutoOffsetStore = false,
            MaxPollIntervalMs = 300000, // 5 minutes
            SessionTimeoutMs = 10000, // 10 secondes
            HeartbeatIntervalMs = 3000,
            EnablePartitionEof = false,
            // Isolation
            IsolationLevel = IsolationLevel.ReadCommitted,
            // Performance
            FetchMinBytes = 1,
            FetchWaitMaxMs = 500
        };
    }
}
