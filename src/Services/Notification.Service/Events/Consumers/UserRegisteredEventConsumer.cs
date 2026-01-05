using Confluent.Kafka;
using Newtonsoft.Json;
using Notification.Service.Services;

namespace Notification.Service.Events.Consumers;

public class UserRegisteredEventConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<UserRegisteredEventConsumer> _logger;
    private readonly IConfiguration _configuration;
    private IConsumer<string, string>? _consumer;

    public UserRegisteredEventConsumer(
        IServiceProvider serviceProvider,
        ILogger<UserRegisteredEventConsumer> logger,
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
        _consumer.Subscribe("user-registered");

        _logger.LogInformation("UserRegisteredEventConsumer started. Listening to topic: user-registered");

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
                _logger.LogError(ex, "Error processing user-registered event");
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
            var userEvent = JsonConvert.DeserializeObject<UserRegisteredEvent>(message.Value);

            if (userEvent == null)
            {
                _logger.LogWarning("Failed to deserialize user-registered event");
                return;
            }

            _logger.LogInformation("Processing user-registered event for {Email}", userEvent.Email);

            var data = new Dictionary<string, object>
            {
                { "FirstName", userEvent.FirstName },
                { "LastName", userEvent.LastName },
                { "Email", userEvent.Email },
                { "LoginUrl", "http://localhost:3000/login" },
                { "UserId", userEvent.UserId },
                { "EventId", GetMessageId(message) }
            };

            await emailService.SendTemplatedEmailAsync(userEvent.Email, "WelcomeEmail", data);

            _logger.LogInformation("Welcome email sent to {Email}", userEvent.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending welcome email");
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

public class UserRegisteredEvent
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; }
}