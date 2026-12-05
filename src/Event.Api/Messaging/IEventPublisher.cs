namespace Event.Api.Messaging;

// Trừu tượng hóa việc phát sự kiện — tách endpoint khỏi chi tiết RabbitMQ.
public interface IEventPublisher
{
    // Phát một message lên exchange với routing key cho trước.
    Task PublishAsync(string routingKey, object message, CancellationToken ct = default);
}
