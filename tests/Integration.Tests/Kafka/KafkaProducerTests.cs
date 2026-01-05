using BuildingBlocks.EventBus.IntegrationEvents;
using BuildingBlocks.EventBus.Kafka;
using FluentAssertions;
using Integration.Tests.Fixtures;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace Integration.Tests.Kafka;

/// <summary>
/// Tests d'intégration pour KafkaProducer
/// </summary>
public class KafkaProducerTests : IClassFixture<KafkaTestFixture>
{
    private readonly KafkaTestFixture _fixture;
    private readonly ILogger<KafkaProducerTests> _logger;

    public KafkaProducerTests(KafkaTestFixture fixture)
    {
        _fixture = fixture;
        _logger = _fixture.CreateLogger<KafkaProducerTests>();
    }

    [Fact]
    public async Task KafkaProducer_Publish_Success()
    {
        // Arrange
        var topic = "test-producer-success";
        await _fixture.CreateTopicAsync(topic);

        var producerConfig = KafkaProducerFactory.CreateConfig(
            _fixture.BootstrapServers,
            "test-producer");

        var producer = new KafkaProducer(producerConfig, _logger);

        var testEvent = new UserRegisteredEvent
        {
            UserId = "test-user-123",
            Email = "test@example.com",
            FirstName = "John",
            LastName = "Doe"
        };

        // Act
        var result = await producer.ProduceAsync(topic, testEvent.UserId, testEvent);

        // Assert
        result.Should().NotBeNull();
        result.Status.Should().Be(Confluent.Kafka.PersistenceStatus.Persisted);
        result.Topic.Should().Be(topic);
        result.Partition.Value.Should().BeGreaterOrEqualTo(0);
        result.Offset.Value.Should().BeGreaterOrEqualTo(0);

        _logger.LogInformation(
            "Message published to topic {Topic}, Partition {Partition}, Offset {Offset}",
            result.Topic,
            result.Partition,
            result.Offset);

        // Vérifier que le message peut être consommé
        var consumer = _fixture.CreateConsumer("test-producer-verify-group");
        consumer.Subscribe(topic);

        var consumeResult = consumer.Consume(TimeSpan.FromSeconds(10));

        consumeResult.Should().NotBeNull();
        consumeResult!.Message.Key.Should().Be(testEvent.UserId);

        var deserializedEvent = JsonConvert.DeserializeObject<UserRegisteredEvent>(consumeResult.Message.Value);
        deserializedEvent.Should().NotBeNull();
        deserializedEvent!.UserId.Should().Be(testEvent.UserId);
        deserializedEvent.Email.Should().Be(testEvent.Email);
        deserializedEvent.FirstName.Should().Be(testEvent.FirstName);
        deserializedEvent.LastName.Should().Be(testEvent.LastName);

        consumer.Close();
        producer.Dispose();

        // Cleanup
        await _fixture.DeleteTopicAsync(topic);
    }

    [Fact]
    public async Task KafkaProducer_PublishMultiple_AllMessagesDelivered()
    {
        // Arrange
        var topic = "test-producer-multiple";
        await _fixture.CreateTopicAsync(topic);

        var producerConfig = KafkaProducerFactory.CreateConfig(
            _fixture.BootstrapServers,
            "test-producer-multiple");

        var producer = new KafkaProducer(producerConfig, _logger);

        var events = Enumerable.Range(1, 10).Select(i => new UserRegisteredEvent
        {
            UserId = $"user-{i}",
            Email = $"user{i}@example.com",
            FirstName = $"User{i}",
            LastName = "Test"
        }).ToList();

        // Act
        var tasks = events.Select(e => producer.ProduceAsync(topic, e.UserId, e));
        var results = await Task.WhenAll(tasks);

        // Assert
        results.Should().HaveCount(10);
        results.Should().OnlyContain(r => r.Status == Confluent.Kafka.PersistenceStatus.Persisted);

        // Vérifier que tous les messages ont été publiés
        var messages = await _fixture.ConsumeAllMessagesAsync(
            topic,
            TimeSpan.FromSeconds(10),
            "test-producer-multiple-verify");

        messages.Should().HaveCount(10);

        var userIds = messages.Select(m => m.Message.Key).ToList();
        userIds.Should().Contain(events.Select(e => e.UserId));

        producer.Dispose();

        // Cleanup
        await _fixture.DeleteTopicAsync(topic);
    }

    [Fact]
    public async Task KafkaProducer_PublishToNonExistentTopic_CreatesTopicAutomatically()
    {
        // Arrange
        var topic = "test-auto-create-topic";
        var producerConfig = KafkaProducerFactory.CreateConfig(
            _fixture.BootstrapServers,
            "test-producer-auto");

        var producer = new KafkaProducer(producerConfig, _logger);

        var testEvent = new ProductCreatedEvent
        {
            ProductId = Guid.NewGuid(),
            Name = "Test Product",
            Sku = "TEST-001",
            Price = 99.99m,
            StockQuantity = 100
        };

        // Act
        var result = await producer.ProduceAsync(topic, testEvent.ProductId.ToString(), testEvent);

        // Assert
        result.Should().NotBeNull();
        result.Status.Should().Be(Confluent.Kafka.PersistenceStatus.Persisted);

        producer.Dispose();

        // Cleanup
        await _fixture.DeleteTopicAsync(topic);
    }

    [Fact]
    public async Task KafkaProducer_PublishWithNullKey_UsesNullKey()
    {
        // Arrange
        var topic = "test-null-key";
        await _fixture.CreateTopicAsync(topic);

        var producerConfig = KafkaProducerFactory.CreateConfig(
            _fixture.BootstrapServers,
            "test-producer-null-key");

        var producer = new KafkaProducer(producerConfig, _logger);

        var testEvent = new UserLoggedInEvent
        {
            UserId = "user-123",
            LoginTime = DateTime.UtcNow,
            IpAddress = "192.168.1.1"
        };

        // Act
        var result = await producer.ProduceAsync(topic, null!, testEvent);

        // Assert
        result.Should().NotBeNull();
        result.Status.Should().Be(Confluent.Kafka.PersistenceStatus.Persisted);

        producer.Dispose();

        // Cleanup
        await _fixture.DeleteTopicAsync(topic);
    }
}
