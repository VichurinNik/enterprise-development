using System.Text.Json;
using Museum.Contracts.Imports;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace Museum.Api.Messaging;

internal sealed class MuseumImportConsumer(
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory,
    ILogger<MuseumImportConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(3);
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        RespectRequiredConstructorParameters = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = configuration.GetConnectionString("rabbitmq")
            ?? throw new InvalidOperationException("Для импорта требуется подключение rabbitmq.");
        var factory = new ConnectionFactory { Uri = new Uri(connectionString), AutomaticRecoveryEnabled = false };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(factory, stoppingToken);
                logger.LogWarning("Канал RabbitMQ закрыт. Подключение будет восстановлено.");
            }
            catch (Exception exception) when (exception is IOException or BrokerUnreachableException
                or OperationInterruptedException or TimeoutException)
            {
                stoppingToken.ThrowIfCancellationRequested();
                logger.LogWarning(exception, "Не удалось подключиться к RabbitMQ. Подключение будет повторено.");
            }

            await Task.Delay(_retryDelay, stoppingToken);
        }
    }

    private async Task ConsumeAsync(ConnectionFactory factory, CancellationToken stoppingToken)
    {
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) =>
        {
            disconnected.TrySetResult();
            return Task.CompletedTask;
        };
        await channel.QueueDeclareAsync(MuseumImportQueue.Name, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) =>
        {
            disconnected.TrySetResult();
            return Task.CompletedTask;
        };
        consumer.ReceivedAsync += (_, delivery) => HandleDeliveryAsync(channel, delivery, stoppingToken);
        await channel.BasicConsumeAsync(MuseumImportQueue.Name, autoAck: false, consumer, stoppingToken);
        await disconnected.Task.WaitAsync(stoppingToken);
    }

    private async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        try
        {
            var batch = JsonSerializer.Deserialize<MuseumImportBatch>(delivery.Body.Span, _jsonOptions)
                ?? throw new InvalidDataException("Получен пустой пакет.");
            await using var scope = scopeFactory.CreateAsyncScope();
            var importer = scope.ServiceProvider.GetRequiredService<MuseumBatchImporter>();
            if (await importer.ImportAsync(batch, cancellationToken))
                logger.LogInformation("Пакет {BatchId} сохранён в MySQL.", batch.BatchId);
            else
                logger.LogInformation("Пакет {BatchId} уже был сохранён.", batch.BatchId);
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or ArgumentException)
        {
            logger.LogWarning(exception, "Некорректный пакет {MessageId} отклонён.", delivery.BasicProperties.MessageId);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, cancellationToken);
            return;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Ошибка сохранения пакета {MessageId}. Пакет будет обработан повторно.",
                delivery.BasicProperties.MessageId);
            await Task.Delay(_retryDelay, cancellationToken);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
            return;
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
    }
}
