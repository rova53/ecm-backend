using BuildingBlocks.EventBus.Events;

namespace BuildingBlocks.EventBus.Abstractions;

public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent @event, string topic) where TEvent : IntegrationEvent;
    Task SubscribeAsync<TEvent>(string topic, Func<TEvent, Task> handler) where TEvent : IntegrationEvent;
}
