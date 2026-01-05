using BuildingBlocks.EventBus.IntegrationEvents;
using BuildingBlocks.EventBus.Kafka;
using Confluent.Kafka;
using FluentAssertions;
using Integration.Tests.Fixtures;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace Integration.Tests.Kafka;

/// <summary>
/// Tests d'intégration pour KafkaConsumerBase
/// </summary>
public class KafkaConsumerTests : IClassFixture<KafkaTestFixture>
{
    private readonly KafkaTestFixture _fixture;
    private readonly ILogger<KafkaConsumerTests> _logger;

    public KafkaConsumerTests(KafkaTestFixture fixture)
    {
        _fixture = fixture;
        _logger = _fixture.CreateLogger<KafkaConsumerTests>();
    }

    [Fact]
    public async Task KafkaConsumer_Consume_ProcessesMessage()
    {
        // Arrange
        var topic = "test-consumer-process";
        await _fixture.CreateTopicAsync(topic);

        var testEvent = new OrderCreatedEvent
        {
            OrderId = Guid.NewGuid(),
            OrderNumber = "ORD-TEST-001",
            UserId = "user-123",
            TotalAmount = 150.50m,
            ItemsCount = 3
        };

        // Publier un message
        await _fixture.PublishMessageAsync(
            topic,
            testEvent.OrderId.ToString(),
            JsonConvert.SerializeObject(testEvent));

        // Créer un consumer de test
        var processedEvents = new List<OrderCreatedEvent>();
        var consumer = new TestOrderCreatedConsumer(
            _fixture.BootstrapServers,
            topic,
            _logger,
            processedEvents);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var consumerTask = consumer.StartAsync(cts.Token);

        // Attendre que le message soit traité
        await Task.Delay(TimeSpan.FromSeconds(3));

        // Assert
        processedEvents.Should().HaveCount(1);
        var processedEvent = processedEvents.First();
        processedEvent.OrderId.Should().Be(testEvent.OrderId);
        processedEvent.OrderNumber.Should().Be(testEvent.OrderNumber);
        processedEvent.UserId.Should().Be(testEvent.UserId);
        processedEvent.TotalAmount.Should().Be(testEvent.TotalAmount);

        // Cleanup
        await consumer.StopAsync(CancellationToken.None);
        await _fixture.DeleteTopicAsync(topic);
    }

    [Fact]
    public async Task KafkaConsumer_Idempotence_SkipsDuplicates()
    {
        // Arrange
        var topic = "test-consumer-idempotence";
        await _fixture.CreateTopicAsync(topic);

        var testEvent = new CartCheckoutEvent
        {
            CartId = Guid.NewGuid(),
            UserId = "user-456",
            TotalAmount = 299.99m,
            Items = new List<CartItemDto>
            {
                new CartItemDto
                {
                    ProductId = Guid.NewGuid(),
                    ProductName = "Laptop",
                    Sku = "LAP-001",
                    Quantity = 1,
                    UnitPrice = 299.99m
                }
            }
        };

        var messageKey = testEvent.CartId.ToString();
        var messageValue = JsonConvert.SerializeObject(testEvent);

        // Publier le même message deux fois
        await _fixture.PublishMessageAsync(topic, messageKey, messageValue);
        await _fixture.PublishMessageAsync(topic, messageKey, messageValue);

        // Créer un consumer avec idempotence
        var processedEvents = new List<CartCheckoutEvent>();
        var processedMessageIds = new HashSet<string>();
        var consumer = new TestCartCheckoutConsumer(
            _fixture.BootstrapServers,
            topic,
            _logger,
            processedEvents,
            processedMessageIds);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var consumerTask = consumer.StartAsync(cts.Token);

        // Attendre que les messages soient traités
        await Task.Delay(TimeSpan.FromSeconds(3));

        // Assert
        // Le message devrait être traité une seule fois grâce à l'idempotence
        processedEvents.Should().HaveCount(1);
        processedEvents.First().CartId.Should().Be(testEvent.CartId);

        // Cleanup
        await consumer.StopAsync(CancellationToken.None);
        await _fixture.DeleteTopicAsync(topic);
    }

    [Fact]
    public async Task KafkaConsumer_Retry_RetriesOnFailure()
    {
        // Arrange
        var topic = "test-consumer-retry";
        await _fixture.CreateTopicAsync(topic);

        var testEvent = new PaymentCompletedEvent
        {
            PaymentId = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            TransactionId = "txn_123456",
            Amount = 99.99m,
            Method = "CreditCard"
        };

        await _fixture.PublishMessageAsync(
            topic,
            testEvent.PaymentId.ToString(),
            JsonConvert.SerializeObject(testEvent));

        // Consumer qui échoue les 2 premières fois puis réussit
        var attemptCount = 0;
        var processedEvents = new List<PaymentCompletedEvent>();
        var consumer = new TestPaymentConsumerWithRetry(
            _fixture.BootstrapServers,
            topic,
            _logger,
            processedEvents,
            ref attemptCount,
            failUntilAttempt: 2);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var consumerTask = consumer.StartAsync(cts.Token);

        // Attendre que le message soit traité après retries
        await Task.Delay(TimeSpan.FromSeconds(10));

        // Assert
        // Le consumer devrait avoir réessayé 2 fois avant de réussir
        attemptCount.Should().BeGreaterOrEqualTo(3); // 1 tentative initiale + 2 retries
        processedEvents.Should().HaveCount(1);
        processedEvents.First().PaymentId.Should().Be(testEvent.PaymentId);

        // Cleanup
        await consumer.StopAsync(CancellationToken.None);
        await _fixture.DeleteTopicAsync(topic);
    }

    [Fact]
    public async Task KafkaConsumer_DeadLetter_PublishesToDLTAfterMaxRetries()
    {
        // Arrange
        var topic = "test-consumer-dlt";
        var dltTopic = $"{topic}.DLT";
        await _fixture.CreateTopicAsync(topic);
        await _fixture.CreateTopicAsync(dltTopic);

        var testEvent = new StockUpdatedEvent
        {
            ProductId = Guid.NewGuid(),
            Sku = "PROD-001",
            NewStockQuantity = 50,
            QuantityChanged = -10,
            Operation = "Decrement",
            Source = "Order"
        };

        await _fixture.PublishMessageAsync(
            topic,
            testEvent.ProductId.ToString(),
            JsonConvert.SerializeObject(testEvent));

        // Consumer qui échoue toujours (pour tester le DLT)
        var attemptCount = 0;
        var consumer = new TestStockConsumerAlwaysFails(
            _fixture.BootstrapServers,
            topic,
            _logger,
            ref attemptCount);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var consumerTask = consumer.StartAsync(cts.Token);

        // Attendre que le message soit envoyé au DLT après max retries
        await Task.Delay(TimeSpan.FromSeconds(15));

        // Assert
        // Le consumer devrait avoir tenté 3 fois (max retries = 3)
        attemptCount.Should().BeGreaterOrEqualTo(3);

        // Vérifier que le message est dans le DLT
        var dltMessages = await _fixture.ConsumeAllMessagesAsync(
            dltTopic,
            TimeSpan.FromSeconds(5),
            "test-dlt-verify");

        dltMessages.Should().NotBeEmpty();
        var dltMessage = dltMessages.First();

        // Le message DLT devrait contenir des métadonnées
        var dltContent = JsonConvert.DeserializeObject<Dictionary<string, object>>(dltMessage.Message.Value);
        dltContent.Should().ContainKey("OriginalTopic");
        dltContent.Should().ContainKey("Reason");
        dltContent.Should().ContainKey("RetryCount");

        // Cleanup
        await consumer.StopAsync(CancellationToken.None);
        await _fixture.DeleteTopicAsync(topic);
        await _fixture.DeleteTopicAsync(dltTopic);
    }

    [Fact]
    public async Task KafkaConsumer_MultipleMessages_ProcessesAll()
    {
        // Arrange
        var topic = "test-consumer-multiple";
        await _fixture.CreateTopicAsync(topic);

        var events = Enumerable.Range(1, 5).Select(i => new ProductCreatedEvent
        {
            ProductId = Guid.NewGuid(),
            Name = $"Product {i}",
            Sku = $"SKU-{i:D3}",
            Price = 10m * i,
            StockQuantity = 100 * i
        }).ToList();

        // Publier plusieurs messages
        foreach (var evt in events)
        {
            await _fixture.PublishMessageAsync(
                topic,
                evt.ProductId.ToString(),
                JsonConvert.SerializeObject(evt));
        }

        var processedEvents = new List<ProductCreatedEvent>();
        var consumer = new TestProductCreatedConsumer(
            _fixture.BootstrapServers,
            topic,
            _logger,
            processedEvents);

        // Act
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var consumerTask = consumer.StartAsync(cts.Token);

        // Attendre que tous les messages soient traités
        await Task.Delay(TimeSpan.FromSeconds(5));

        // Assert
        processedEvents.Should().HaveCount(5);
        var productIds = processedEvents.Select(e => e.ProductId).ToList();
        productIds.Should().BeEquivalentTo(events.Select(e => e.ProductId));

        // Cleanup
        await consumer.StopAsync(CancellationToken.None);
        await _fixture.DeleteTopicAsync(topic);
    }
}

#region Test Consumer Implementations

/// <summary>
/// Consumer de test pour OrderCreatedEvent
/// </summary>
internal class TestOrderCreatedConsumer : KafkaConsumerBase<OrderCreatedEvent>
{
    private readonly List<OrderCreatedEvent> _processedEvents;

    public TestOrderCreatedConsumer(
        string bootstrapServers,
        string topic,
        ILogger logger,
        List<OrderCreatedEvent> processedEvents)
        : base(
            KafkaConsumerFactory.CreateConfig(bootstrapServers, "test-order-group"),
            topic,
            logger,
            maxRetries: 3)
    {
        _processedEvents = processedEvents;
    }

    protected override async Task HandleEventAsync(
        OrderCreatedEvent @event,
        ConsumeResult<string, string> result,
        CancellationToken cancellationToken)
    {
        _processedEvents.Add(@event);
        await Task.CompletedTask;
    }

    protected override Task<bool> IsMessageAlreadyProcessedAsync(string messageId)
    {
        return Task.FromResult(false);
    }

    protected override Task MarkMessageAsProcessedAsync(
        string messageId,
        ConsumeResult<string, string> result,
        bool success,
        string? errorMessage = null)
    {
        return Task.CompletedTask;
    }
}

/// <summary>
/// Consumer de test pour CartCheckoutEvent avec idempotence
/// </summary>
internal class TestCartCheckoutConsumer : KafkaConsumerBase<CartCheckoutEvent>
{
    private readonly List<CartCheckoutEvent> _processedEvents;
    private readonly HashSet<string> _processedMessageIds;

    public TestCartCheckoutConsumer(
        string bootstrapServers,
        string topic,
        ILogger logger,
        List<CartCheckoutEvent> processedEvents,
        HashSet<string> processedMessageIds)
        : base(
            KafkaConsumerFactory.CreateConfig(bootstrapServers, "test-cart-group"),
            topic,
            logger,
            maxRetries: 3)
    {
        _processedEvents = processedEvents;
        _processedMessageIds = processedMessageIds;
    }

    protected override async Task HandleEventAsync(
        CartCheckoutEvent @event,
        ConsumeResult<string, string> result,
        CancellationToken cancellationToken)
    {
        _processedEvents.Add(@event);
        await Task.CompletedTask;
    }

    protected override Task<bool> IsMessageAlreadyProcessedAsync(string messageId)
    {
        return Task.FromResult(_processedMessageIds.Contains(messageId));
    }

    protected override Task MarkMessageAsProcessedAsync(
        string messageId,
        ConsumeResult<string, string> result,
        bool success,
        string? errorMessage = null)
    {
        if (success)
        {
            _processedMessageIds.Add(messageId);
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Consumer de test pour PaymentCompletedEvent avec retry
/// </summary>
internal class TestPaymentConsumerWithRetry : KafkaConsumerBase<PaymentCompletedEvent>
{
    private readonly List<PaymentCompletedEvent> _processedEvents;
    private int _attemptCount;
    private readonly int _failUntilAttempt;

    public TestPaymentConsumerWithRetry(
        string bootstrapServers,
        string topic,
        ILogger logger,
        List<PaymentCompletedEvent> processedEvents,
        ref int attemptCount,
        int failUntilAttempt)
        : base(
            KafkaConsumerFactory.CreateConfig(bootstrapServers, "test-payment-group"),
            topic,
            logger,
            maxRetries: 3)
    {
        _processedEvents = processedEvents;
        _attemptCount = attemptCount;
        _failUntilAttempt = failUntilAttempt;
    }

    protected override async Task HandleEventAsync(
        PaymentCompletedEvent @event,
        ConsumeResult<string, string> result,
        CancellationToken cancellationToken)
    {
        _attemptCount++;

        if (_attemptCount <= _failUntilAttempt)
        {
            throw new InvalidOperationException($"Simulated failure on attempt {_attemptCount}");
        }

        _processedEvents.Add(@event);
        await Task.CompletedTask;
    }

    protected override Task<bool> IsMessageAlreadyProcessedAsync(string messageId)
    {
        return Task.FromResult(false);
    }

    protected override Task MarkMessageAsProcessedAsync(
        string messageId,
        ConsumeResult<string, string> result,
        bool success,
        string? errorMessage = null)
    {
        return Task.CompletedTask;
    }
}

/// <summary>
/// Consumer de test pour StockUpdatedEvent qui échoue toujours
/// </summary>
internal class TestStockConsumerAlwaysFails : KafkaConsumerBase<StockUpdatedEvent>
{
    private int _attemptCount;

    public TestStockConsumerAlwaysFails(
        string bootstrapServers,
        string topic,
        ILogger logger,
        ref int attemptCount)
        : base(
            KafkaConsumerFactory.CreateConfig(bootstrapServers, "test-stock-group"),
            topic,
            logger,
            maxRetries: 3)
    {
        _attemptCount = attemptCount;
    }

    protected override Task HandleEventAsync(
        StockUpdatedEvent @event,
        ConsumeResult<string, string> result,
        CancellationToken cancellationToken)
    {
        _attemptCount++;
        throw new InvalidOperationException("Simulated permanent failure");
    }

    protected override Task<bool> IsMessageAlreadyProcessedAsync(string messageId)
    {
        return Task.FromResult(false);
    }

    protected override Task MarkMessageAsProcessedAsync(
        string messageId,
        ConsumeResult<string, string> result,
        bool success,
        string? errorMessage = null)
    {
        return Task.CompletedTask;
    }
}

/// <summary>
/// Consumer de test pour ProductCreatedEvent
/// </summary>
internal class TestProductCreatedConsumer : KafkaConsumerBase<ProductCreatedEvent>
{
    private readonly List<ProductCreatedEvent> _processedEvents;

    public TestProductCreatedConsumer(
        string bootstrapServers,
        string topic,
        ILogger logger,
        List<ProductCreatedEvent> processedEvents)
        : base(
            KafkaConsumerFactory.CreateConfig(bootstrapServers, "test-product-group"),
            topic,
            logger,
            maxRetries: 3)
    {
        _processedEvents = processedEvents;
    }

    protected override async Task HandleEventAsync(
        ProductCreatedEvent @event,
        ConsumeResult<string, string> result,
        CancellationToken cancellationToken)
    {
        _processedEvents.Add(@event);
        await Task.CompletedTask;
    }

    protected override Task<bool> IsMessageAlreadyProcessedAsync(string messageId)
    {
        return Task.FromResult(false);
    }

    protected override Task MarkMessageAsProcessedAsync(
        string messageId,
        ConsumeResult<string, string> result,
        bool success,
        string? errorMessage = null)
    {
        return Task.CompletedTask;
    }
}

#endregion
