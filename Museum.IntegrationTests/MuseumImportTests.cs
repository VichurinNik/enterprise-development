using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Museum.Contracts.Imports;
using Museum.IntegrationTests.Fixtures;
using Museum.Shared.Enums;
using RabbitMQ.Client;

namespace Museum.IntegrationTests;

[Collection("Aspire")]
public sealed class MuseumImportTests(MuseumApiFixture fixture) : IClassFixture<MuseumApiFixture>
{
    [Fact]
    public async Task GeneratorSavesLinkedMuseumDataThroughRabbitMq()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        var cancellationToken = timeout.Token;
        await using var session = await fixture.StartImportAsync(cancellationToken);
        await using var database = session.CreateDatabaseContext();

        while (!await database.ImportedBatches.AnyAsync(cancellationToken))
            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);

        var firstBatch = await database.ImportedBatches.SingleAsync(cancellationToken);
        var tickets = await database.Tickets.AsNoTracking().Where(ticket => ticket.Id > 30)
            .Include(ticket => ticket.Visitor)
            .Include(ticket => ticket.Excursion).ThenInclude(excursion => excursion.Exhibitions)
            .ToListAsync(cancellationToken);
        Assert.Equal(4, tickets.Count);
        Assert.Equal(4, tickets.Select(ticket => ticket.VisitorId).Distinct().Count());
        Assert.Equal(2, tickets.Select(ticket => ticket.ExcursionId).Distinct().Count());
        Assert.All(tickets, ticket =>
        {
            Assert.StartsWith("+7900", ticket.Visitor.Phone);
            Assert.Equal(2, ticket.Excursion.Exhibitions.Count);
        });

        await using var connection = await session.OpenRabbitMqConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true),
            cancellationToken);

        var valid = CreateBatch(Guid.NewGuid());
        var invalid = CreateBatch(Guid.NewGuid()) with { Tickets = [new(0, -1, TicketType.Adult, 450)] };
        await PublishAsync(channel, CreateBatch(firstBatch.Id), cancellationToken);
        await PublishAsync(channel, invalid, cancellationToken);
        await PublishAsync(channel, valid, cancellationToken);

        while (!await database.ImportedBatches.AnyAsync(item => item.Id == valid.BatchId, cancellationToken))
            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);

        Assert.Equal(2, await database.ImportedBatches.CountAsync(cancellationToken));
        Assert.Equal(35, await database.Tickets.CountAsync(cancellationToken));
        Assert.Equal(14, await database.Exhibitions.CountAsync(cancellationToken));
        Assert.Equal(15, await database.Visitors.CountAsync(cancellationToken));
        Assert.Equal(13, await database.Excursions.CountAsync(cancellationToken));
        Assert.Equal(25, await database.ExcursionExhibitions.CountAsync(cancellationToken));
    }

    private static MuseumImportBatch CreateBatch(Guid id)
    {
        var date = new DateTime(2026, 12, 1, 10, 0, 0);
        return new MuseumImportBatch(
            id,
            [new("Выставка из интеграционного теста", ExhibitionTheme.History, 1, date.Date, date.AddDays(1))],
            [new("Тестовый посетитель", "+79001112233", new DateOnly(1990, 1, 1))],
            [new(date, TimeSpan.FromMinutes(45), [0])],
            [new(0, 0, TicketType.Adult, 450)]);
    }

    private static Task PublishAsync(IChannel channel, MuseumImportBatch batch, CancellationToken cancellationToken)
    {
        return channel.BasicPublishAsync(string.Empty, MuseumImportQueue.Name, mandatory: true,
            new BasicProperties { MessageId = batch.BatchId.ToString("D") },
            JsonSerializer.SerializeToUtf8Bytes(batch), cancellationToken).AsTask();
    }
}
