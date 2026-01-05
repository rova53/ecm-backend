using Confluent.Kafka;
using Newtonsoft.Json;
using Notification.Service.Services;

namespace Notification.Service.Events.Consumers;

public class PaymentCompletedEventConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PaymentCompletedEventConsumer> _logger;
    private readonly IConfiguration _configuration;
    private IConsumer<string, string>? _consumer;

    public PaymentCompletedEventConsumer(
        IServiceProvider serviceProvider,
        ILogger<PaymentCompletedEventConsumer> logger,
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
        _consumer.Subscribe("payment-completed");

        _logger.LogInformation("PaymentCompletedEventConsumer started. Listening to topic: payment-completed");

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
                _logger.LogError(ex, "Error processing payment-completed event");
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
            var paymentEvent = JsonConvert.DeserializeObject<PaymentCompletedEvent>(message.Value);

            if (paymentEvent == null)
            {
                _logger.LogWarning("Failed to deserialize payment-completed event");
                return;
            }

            _logger.LogInformation("Processing payment-completed event for order {OrderNumber}", paymentEvent.OrderNumber);

            // Envoyer un reçu de paiement (peut utiliser le template OrderConfirmation)
            _logger.LogInformation("Payment completed for order {OrderNumber}. Amount: {Amount}€",
                paymentEvent.OrderNumber, paymentEvent.Amount);

            // TODO: Envoyer un email de confirmation de paiement avec reçu PDF
            // Pour l'instant, on log juste l'événement
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing payment completed event");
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

public class PaymentCompletedEvent
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime CompletedAt { get; set; }
}