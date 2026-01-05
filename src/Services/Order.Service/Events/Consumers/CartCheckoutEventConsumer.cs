using Confluent.Kafka;
using Newtonsoft.Json;
using Order.Service.Services;
using Order.Service.DTOs;
using Order.Service.Data;
using Order.Service.Models;
using BuildingBlocks.Infrastructure.Repositories;
using BuildingBlocks.Infrastructure.UnitOfWork;
using Microsoft.EntityFrameworkCore;

namespace Order.Service.Events.Consumers;

public class CartCheckoutEventConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<CartCheckoutEventConsumer> _logger;
    private readonly IConfiguration _configuration;
    private IConsumer<string, string>? _consumer;

    public CartCheckoutEventConsumer(
        IServiceProvider serviceProvider,
        ILogger<CartCheckoutEventConsumer> logger,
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
            EnableAutoCommit = false // Commit manuel après traitement réussi
        };

        _consumer = new ConsumerBuilder<string, string>(config).Build();
        _consumer.Subscribe("cart-checkout");

        _logger.LogInformation("CartCheckoutEventConsumer started. Listening to topic: cart-checkout");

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
                _logger.LogError(ex, "Error processing cart-checkout event");
            }

            await Task.Delay(100, stoppingToken);
        }
    }

    private async Task ProcessMessageAsync(Message<string, string> message)
    {
        using var scope = _serviceProvider.CreateScope();
        var processedMessageRepo = scope.ServiceProvider.GetRequiredService<IRepository<ProcessedMessage>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        // Extraire le MessageId des headers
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
            var cartCheckoutEvent = JsonConvert.DeserializeObject<CartCheckoutEvent>(message.Value);

            if (cartCheckoutEvent == null)
            {
                _logger.LogWarning("Failed to deserialize cart-checkout event");
                return;
            }

            _logger.LogInformation(
                "Processing cart-checkout event. UserId: {UserId}, CartId: {CartId}",
                cartCheckoutEvent.UserId, cartCheckoutEvent.CartId);

            // TODO: Implémenter la création automatique de commande depuis l'événement
            // Pour l'instant, on log juste l'événement

            // Marquer le message comme traité
            var processedMessage = new ProcessedMessage
            {
                MessageId = messageId,
                Topic = "cart-checkout",
                ProcessedAt = DateTime.UtcNow
            };

            await processedMessageRepo.AddAsync(processedMessage);
            await unitOfWork.SaveChangesAsync();

            _logger.LogInformation("Cart-checkout event processed successfully. MessageId: {MessageId}", messageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing cart-checkout event. MessageId: {MessageId}", messageId);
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
public class CartCheckoutEvent
{
    public string CartId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public List<CartItemDto> Items { get; set; } = new();
    public decimal Total { get; set; }
    public DateTime CheckoutAt { get; set; }
}