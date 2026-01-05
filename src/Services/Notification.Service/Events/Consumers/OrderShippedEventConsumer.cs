using Confluent.Kafka;
using Newtonsoft.Json;
using Notification.Service.Services;

namespace Notification.Service.Events.Consumers;

public class OrderShippedEventConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OrderShippedEventConsumer> _logger;
    private readonly IConfiguration _configuration;
    private IConsumer<string, string>? _consumer;

    public OrderShippedEventConsumer(
        IServiceProvider serviceProvider,
        ILogger<OrderShippedEventConsumer> logger,
        IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _configuration = configuration;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = _configuration["Kafka:BootstrapServers"],
            GroupId = "notification-service-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            MaxPollIntervalMs = 300000
        };

        _consumer = new ConsumerBuilder<string, string>(config).Build();
        _consumer.Subscribe("order-shipped");

        _logger.LogInformation("OrderShippedEventConsumer started. Listening to topic: order-shipped");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var consumeResult = _consumer.Consume(stoppingToken);

                if (consumeResult?.Message?.Value != null)
                {
                    await ProcessMessageAsync(consumeResult.Message);
                    _consumer.Commit(consumeResult);
                }
            }
            catch (ConsumeException ex)
            {
                _logger.LogError(ex, "Error consuming message from Kafka");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing order-shipped event");
            }

            await Task.Delay(100, stoppingToken);
        }
    }

    private async Task ProcessMessageAsync(Message<string, string> message)
    {
        using var scope = _serviceProvider.CreateScope();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

        try
        {
            var shippedEvent = JsonConvert.DeserializeObject<OrderShippedEvent>(message.Value);

            if (shippedEvent == null)
            {
                _logger.LogWarning("Failed to deserialize order-shipped event");
                return;
            }

            _logger.LogInformation("Processing order-shipped event for order {OrderNumber}", shippedEvent.OrderNumber);

            var estimatedDeliveryStart = shippedEvent.ShippedAt.AddDays(2).ToString("dd/MM/yyyy");
            var estimatedDeliveryEnd = shippedEvent.ShippedAt.AddDays(5).ToString("dd/MM/yyyy");

            var data = new Dictionary<string, object>
            {
                { "FirstName", "Client" },
                { "LastName", "" },
                { "OrderNumber", shippedEvent.OrderNumber },
                { "TrackingNumber", shippedEvent.TrackingNumber },
                { "TrackingUrl", $"http://tracking.carrier.com/track?code={shippedEvent.TrackingNumber}" },
                { "ShippedDate", shippedEvent.ShippedAt.ToString("dd/MM/yyyy HH:mm") },
                { "OrderDate", shippedEvent.ShippedAt.AddDays(-1).ToString("dd/MM/yyyy") },
                { "PreparedDate", shippedEvent.ShippedAt.AddHours(-2).ToString("dd/MM/yyyy HH:mm") },
                { "EstimatedDeliveryStart", estimatedDeliveryStart },
                { "EstimatedDeliveryEnd", estimatedDeliveryEnd },
                { "ItemCount", 2 }, // Placeholder
                { "Carrier", "Colissimo" },
                { "ShippingAddress", new {
                    FirstName = "Client",
                    LastName = "",
                    Street = "123 Rue Example",
                    City = "Paris",
                    ZipCode = "75001",
                    Country = "France"
                }},
                { "UserId", shippedEvent.UserId },
                { "EventId", GetMessageId(message) }
            };

            // TODO: Récupérer l'email de l'utilisateur
            var userEmail = "customer@example.com"; // Placeholder

            await emailService.SendTemplatedEmailAsync(userEmail, "OrderShipped", data);

            _logger.LogInformation("Order shipped email sent for order {OrderNumber}", shippedEvent.OrderNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending order shipped email");
            throw;
        }
    }

    private string GetMessageId(Message<string, string> message)
    {
        if (message.Headers != null)
        {
            var messageIdHeader = message.Headers.FirstOrDefault(h => h.Key == "message-id");
            if (messageIdHeader != null)
            {
                return System.Text.Encoding.UTF8.GetString(messageIdHeader.GetValueBytes());
            }
        }
        return Guid.NewGuid().ToString();
    }

    public override void Dispose()
    {
        _consumer?.Close();
        _consumer?.Dispose();
        base.Dispose();
    }
}

public class OrderShippedEvent
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string TrackingNumber { get; set; } = string.Empty;
    public DateTime ShippedAt { get; set; }
}