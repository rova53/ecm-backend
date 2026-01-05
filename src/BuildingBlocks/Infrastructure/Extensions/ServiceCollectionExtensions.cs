using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Extensions.Http;
using Refit;

namespace BuildingBlocks.Infrastructure.Extensions;

public static class HttpClientExtensions
{
    /// <summary>
    /// Configure HTTP Client avec Polly pour retry et circuit breaker
    /// </summary>
    public static IHttpClientBuilder AddHttpClientWithResilience(
        this IServiceCollection services,
        string name,
        string baseAddress)
    {
        return services.AddHttpClient(name, client =>
        {
            client.BaseAddress = new Uri(baseAddress);
            client.Timeout = TimeSpan.FromSeconds(30);
        })
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy());
    }

    /// <summary>
    /// Configure Refit Client avec Polly
    /// </summary>
    public static IHttpClientBuilder AddRefitClientWithResilience<TInterface>(
        this IServiceCollection services,
        string baseAddress)
        where TInterface : class
    {
        return services.AddRefitClient<TInterface>()
            .ConfigureHttpClient(client =>
            {
                client.BaseAddress = new Uri(baseAddress);
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            .AddPolicyHandler(GetRetryPolicy())
            .AddPolicyHandler(GetCircuitBreakerPolicy());
    }

    /// <summary>
    /// Retry policy avec exponential backoff
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError() // 5xx, 408, network errors
            .OrResult(msg => msg.StatusCode == System.Net.HttpStatusCode.NotFound)
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (outcome, timespan, retryAttempt, context) =>
                {
                    // Log retry
                    Console.WriteLine($"Retry {retryAttempt} after {timespan.TotalSeconds}s due to: {outcome.Result?.StatusCode}");
                });
    }

    /// <summary>
    /// Circuit breaker policy
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy()
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (outcome, duration) =>
                {
                    Console.WriteLine($"Circuit breaker opened for {duration.TotalSeconds}s");
                },
                onReset: () =>
                {
                    Console.WriteLine("Circuit breaker reset");
                });
    }
}

/// <summary>
/// Extension methods pour configuration Kafka
/// </summary>
public static class KafkaExtensions
{
    /// <summary>
    /// Enregistrer Kafka Producer avec configuration par défaut
    /// </summary>
    public static IServiceCollection AddKafkaProducer(
        this IServiceCollection services,
        string bootstrapServers,
        string clientId)
    {
        services.AddSingleton<BuildingBlocks.EventBus.Kafka.IKafkaProducer>(sp =>
        {
            var config = BuildingBlocks.EventBus.Kafka.KafkaProducerFactory.CreateConfig(bootstrapServers, clientId);
            var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<BuildingBlocks.EventBus.Kafka.KafkaProducer>>();
            return new BuildingBlocks.EventBus.Kafka.KafkaProducer(config, logger);
        });

        return services;
    }

    /// <summary>
    /// Configuration Kafka Topics constants
    /// </summary>
    public static class KafkaTopics
    {
        // Identity Service
        public const string UserRegistered = "user-registered";
        public const string UserUpdated = "user-updated";
        public const string UserDeleted = "user-deleted";

        // Cart Service
        public const string CartCreated = "cart-created";
        public const string CartUpdated = "cart-updated";
        public const string CartCheckout = "cart-checkout";
        public const string CartAbandoned = "cart-abandoned";

        // Order Service
        public const string OrderCreated = "order-created";
        public const string OrderConfirmed = "order-confirmed";
        public const string OrderShipped = "order-shipped";
        public const string OrderDelivered = "order-delivered";
        public const string OrderCancelled = "order-cancelled";

        // Payment Service
        public const string PaymentInitiated = "payment-initiated";
        public const string PaymentCompleted = "payment-completed";
        public const string PaymentFailed = "payment-failed";
        public const string PaymentRefunded = "payment-refunded";

        // Catalog Service
        public const string ProductCreated = "product-created";
        public const string ProductUpdated = "product-updated";
        public const string ProductDeleted = "product-deleted";
        public const string StockUpdated = "stock-updated";
        public const string PriceUpdated = "price-updated";

        // Notification Service
        public const string NotificationSent = "notification-sent";
        public const string NotificationFailed = "notification-failed";
    }
}
