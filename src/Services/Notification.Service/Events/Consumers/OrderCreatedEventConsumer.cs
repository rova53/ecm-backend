using Confluent.Kafka;
using Newtonsoft.Json;
using Notification.Service.Services;

namespace Notification.Service.Events.Consumers;

public class OrderCreatedEventConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OrderCreatedEventConsumer> _logger;
    private readonly IConfiguration _configuration;
    private IConsumer<string, string>? _consumer;

    public OrderCreatedEventConsumer(
        IServiceProvider serviceProvider,
        ILogger<OrderCreatedEventConsumer> logger,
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
        _consumer.Subscribe("order-created");

        _logger.LogInformation("OrderCreatedEventConsumer started. Listening to topic: order-created");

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
                _logger.LogError(ex, "Error processing order-created event");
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
            var orderEvent = JsonConvert.DeserializeObject<OrderCreatedEvent>(message.Value);

            if (orderEvent == null)
            {
                _logger.LogWarning("Failed to deserialize order-created event");
                return;
            }

            _logger.LogInformation("Processing order-created event for order {OrderNumber}", orderEvent.OrderNumber);

            // TODO: Récupérer les détails de la commande et de l'utilisateur
            // Pour l'instant, on envoie un email simplifié

            var data = new Dictionary<string, object>
            {
                { "FirstName", "Client" },
                { "LastName", "" },
                { "OrderNumber", orderEvent.OrderNumber },
                { "OrderDate", orderEvent.CreatedAt.ToString("dd/MM/yyyy HH:mm") },
                { "Items", new List<object>() }, // TODO: Ajouter les vrais items
                { "Subtotal", orderEvent.Total * 0.8m },
                { "ShippingCost", orderEvent.Total * 0.05m },
                { "TaxAmount", orderEvent.Total * 0.15m },
                { "Total", orderEvent.Total },
                { "ShippingAddress", new {
                    FirstName = "Client",
                    LastName = "",
                    Street = "123 Rue Example",
                    City = "Paris",
                    ZipCode = "75001",
                    Country = "France",
                    Phone = "+33123456789"
                }},
                { "OrderTrackingUrl", $"http://localhost:3000/orders/{orderEvent.OrderId}" },
                { "UserId", orderEvent.UserId },
                { "EventId", GetMessageId(message) }
            };

            // TODO: Récupérer l'email de l'utilisateur depuis Identity Service ou Order Service
            var userEmail = "customer@example.com"; // Placeholder

            await emailService.SendTemplatedEmailAsync(userEmail, "OrderConfirmation", data);

            _logger.LogInformation("Order confirmation email sent for order {OrderNumber}", orderEvent.OrderNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending order confirmation email");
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

public class OrderCreatedEvent
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int ItemsCount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}