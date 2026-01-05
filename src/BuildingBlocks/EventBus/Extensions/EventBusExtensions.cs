using BuildingBlocks.EventBus.Abstractions;
using BuildingBlocks.EventBus.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.EventBus.Extensions;

public static class EventBusExtensions
{
    public static IServiceCollection AddKafkaEventBus(this IServiceCollection services, string bootstrapServers)
    {
        services.AddSingleton<IEventBus>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<KafkaEventBus>>();
            return new KafkaEventBus(bootstrapServers, logger);
        });

        return services;
    }
}
