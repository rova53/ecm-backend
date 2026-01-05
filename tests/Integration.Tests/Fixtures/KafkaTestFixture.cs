using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Logging;
using Testcontainers.Kafka;

namespace Integration.Tests.Fixtures;

/// <summary>
/// Fixture pour tests Kafka avec Testcontainers
/// Crée un container Kafka temporaire pour les tests d'intégration
/// </summary>
public class KafkaTestFixture : IAsyncLifetime
{
    private readonly KafkaContainer _kafkaContainer;
    private IProducer<string, string>? _producer;
    private ILoggerFactory? _loggerFactory;

    public string BootstrapServers => _kafkaContainer.GetBootstrapAddress();

    public KafkaTestFixture()
    {
        _kafkaContainer = new KafkaBuilder()
            .WithImage("confluentinc/cp-kafka:7.5.0")
            .Build();
    }

    public async Task InitializeAsync()
    {
        // Démarrer le container Kafka
        await _kafkaContainer.StartAsync();

        // Configurer le logger
        _loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
        });

        // Attendre que Kafka soit prêt
        await Task.Delay(TimeSpan.FromSeconds(5));
    }

    public async Task DisposeAsync()
    {
        _producer?.Dispose();
        _loggerFactory?.Dispose();
        await _kafkaContainer.DisposeAsync();
    }

    /// <summary>
    /// Crée un producer Kafka pour les tests
    /// </summary>
    public IProducer<string, string> CreateProducer()
    {
        if (_producer == null)
        {
            var config = new ProducerConfig
            {
                BootstrapServers = BootstrapServers,
                ClientId = "test-producer",
                Acks = Acks.All,
                EnableIdempotence = true,
                MessageTimeoutMs = 10000
            };

            _producer = new ProducerBuilder<string, string>(config).Build();
        }

        return _producer;
    }

    /// <summary>
    /// Crée un consumer Kafka pour les tests
    /// </summary>
    public IConsumer<string, string> CreateConsumer(string groupId = "test-consumer-group")
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = BootstrapServers,
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            SessionTimeoutMs = 6000,
            MaxPollIntervalMs = 300000
        };

        return new ConsumerBuilder<string, string>(config).Build();
    }

    /// <summary>
    /// Crée un logger pour les tests
    /// </summary>
    public ILogger<T> CreateLogger<T>()
    {
        return _loggerFactory!.CreateLogger<T>();
    }

    /// <summary>
    /// Crée un topic Kafka si il n'existe pas
    /// </summary>
    public async Task CreateTopicAsync(string topicName, int numPartitions = 3, short replicationFactor = 1)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = BootstrapServers
        }).Build();

        try
        {
            await adminClient.CreateTopicsAsync(new[]
            {
                new TopicSpecification
                {
                    Name = topicName,
                    NumPartitions = numPartitions,
                    ReplicationFactor = replicationFactor
                }
            });

            // Attendre que le topic soit disponible
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        catch (CreateTopicsException ex) when (ex.Results.Any(r => r.Error.Code == ErrorCode.TopicAlreadyExists))
        {
            // Topic existe déjà, ignorer
        }
    }

    /// <summary>
    /// Supprime un topic Kafka
    /// </summary>
    public async Task DeleteTopicAsync(string topicName)
    {
        using var adminClient = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = BootstrapServers
        }).Build();

        try
        {
            await adminClient.DeleteTopicsAsync(new[] { topicName });
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
        catch
        {
            // Ignorer les erreurs
        }
    }

    /// <summary>
    /// Consomme tous les messages d'un topic (utile pour vérification)
    /// </summary>
    public async Task<List<ConsumeResult<string, string>>> ConsumeAllMessagesAsync(
        string topic,
        TimeSpan timeout,
        string groupId = "test-verification-group")
    {
        var messages = new List<ConsumeResult<string, string>>();
        using var consumer = CreateConsumer(groupId);

        consumer.Subscribe(topic);

        var cts = new CancellationTokenSource(timeout);

        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                var result = consumer.Consume(TimeSpan.FromMilliseconds(100));
                if (result != null)
                {
                    messages.Add(result);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Timeout atteint
        }
        finally
        {
            consumer.Close();
        }

        return messages;
    }

    /// <summary>
    /// Publie un message de test
    /// </summary>
    public async Task<DeliveryResult<string, string>> PublishMessageAsync(
        string topic,
        string key,
        string value)
    {
        var producer = CreateProducer();
        return await producer.ProduceAsync(topic, new Message<string, string>
        {
            Key = key,
            Value = value
        });
    }
}
