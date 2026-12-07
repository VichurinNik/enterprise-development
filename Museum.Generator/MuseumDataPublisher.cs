using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Museum.Contracts.Imports;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Museum.Generator;

internal sealed class MuseumDataPublisher(
    IConfiguration configuration,
    IOptions<GeneratorOptions> options,
    MuseumBatchGenerator generator,
    IHostApplicationLifetime lifetime,
    ILogger<MuseumDataPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = configuration.GetConnectionString("rabbitmq")
            ?? throw new InvalidOperationException("Для генератора требуется подключение rabbitmq.");
        var factory = new ConnectionFactory { Uri = new Uri(connectionString), AutomaticRecoveryEnabled = false };
        var settings = options.Value;
        var sent = 0;
        MuseumImportBatch? pendingBatch = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                var channelOptions = new CreateChannelOptions(
                    publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
                await using var channel = await connection.CreateChannelAsync(channelOptions, stoppingToken);
                await channel.QueueDeclareAsync(MuseumImportQueue.Name, durable: true, exclusive: false,
                    autoDelete: false, cancellationToken: stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    pendingBatch ??= generator.Generate(settings.ExcursionsPerBatch, DateTime.UtcNow);
                    var properties = new BasicProperties
                    {
                        Persistent = true,
                        ContentType = "application/json",
                        MessageId = pendingBatch.BatchId.ToString("D")
                    };
                    await channel.BasicPublishAsync(string.Empty, MuseumImportQueue.Name, mandatory: true,
                        properties, JsonSerializer.SerializeToUtf8Bytes(pendingBatch), stoppingToken);
                    logger.LogInformation("RabbitMQ подтвердил получение пакета {BatchId}.", pendingBatch.BatchId);
                    pendingBatch = null;
                    sent++;

                    if (sent == settings.BatchCount)
                    {
                        lifetime.StopApplication();
                        return;
                    }

                    await Task.Delay(TimeSpan.FromSeconds(settings.IntervalSeconds), stoppingToken);
                }
            }
            catch (Exception exception) when (exception is IOException or BrokerUnreachableException
                or OperationInterruptedException or TimeoutException or PublishException)
            {
                stoppingToken.ThrowIfCancellationRequested();
                logger.LogWarning(exception, "Отправка в RabbitMQ прервалась. Повтор через {Seconds} с.",
                    settings.RetrySeconds);
                await Task.Delay(TimeSpan.FromSeconds(settings.RetrySeconds), stoppingToken);
            }
        }
    }
}
