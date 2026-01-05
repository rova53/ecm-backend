using Confluent.Kafka;
using Newtonsoft.Json;
using Order.Service.Services;
using Order.Service.Models;
using Order.Service.Data;
using BuildingBlocks.Infrastructure.Repositories;
using BuildingBlocks.Infrastructure.UnitOfWork;
using Microsoft.EntityFrameworkCore;

namespace Order.Service.Events.Consumers;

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
            GroupId = "order-service-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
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
        var processedMessageRepo = scope.ServiceProvider.GetRequiredService<IRepository<ProcessedMessage>>();
        var orderRepository = scope.ServiceProvider.GetRequiredService<IRepository<Models.Order>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var messageId = GetMessageId(message);

        // Vérifier l'idempotence
        var existing = await processedMessageRepo
            .GetQueryable()
            .FirstOrDefaultAsync(pm => pm.MessageId == messageId);

        if (existing != null)
        {
            _logger.LogInformation("Message {MessageId} already processed. Skipping.", messageId);
            return;
        }

        try
        {
            var paymentEvent = JsonConvert.DeserializeObject<PaymentCompletedEvent>(message.Value);

            if (paymentEvent == null)
            {
                _logger.LogWarning("Failed to deserialize payment-completed event");
                return;
            }

            _logger.LogInformation(
                "Processing payment-completed event. OrderId: {OrderId}, PaymentId: {PaymentId}",
                paymentEvent.OrderId, paymentEvent.PaymentId);

            // Récupérer la commande
            var order = await orderRepository.GetByIdAsync(paymentEvent.OrderId);
            if (order == null)
            {
                _logger.LogWarning("Order {OrderId} not found", paymentEvent.OrderId);
                return;
            }

            // Mettre à jour le statut de paiement
            order.PaymentStatus = PaymentStatus.Completed;
            order.Status = OrderStatus.Confirmed;

            await orderRepository.UpdateAsync(order);

            // Marquer le message comme traité
            var processedMessage = new ProcessedMessage
            {
                MessageId = messageId,
                Topic = "payment-completed",
                ProcessedAt = DateTime.UtcNow
            };

            await processedMessageRepo.AddAsync(processedMessage);
            await unitOfWork.SaveChangesAsync();

            _logger.LogInformation(
                "Payment-completed event processed. Order {OrderId} confirmed.",
                paymentEvent.OrderId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing payment-completed event. MessageId: {MessageId}", messageId);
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

// Event DTO
public class PaymentCompletedEvent
{
    public Guid PaymentId { get; set; }
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime CompletedAt { get; set; }
}