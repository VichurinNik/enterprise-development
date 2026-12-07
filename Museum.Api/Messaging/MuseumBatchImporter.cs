using Microsoft.EntityFrameworkCore;
using Museum.Application.Services;
using Museum.Contracts.Imports;
using Museum.Infrastructure.MySql;

namespace Museum.Api.Messaging;

internal sealed class MuseumBatchImporter(
    MuseumDbContext database,
    IExhibitionService exhibitions,
    IVisitorService visitors,
    IExcursionService excursions,
    ITicketService tickets)
{
    internal async Task<bool> ImportAsync(MuseumImportBatch batch, CancellationToken cancellationToken)
    {
        Validate(batch);
        if (await database.ImportedBatches.AnyAsync(item => item.Id == batch.BatchId, cancellationToken))
            return false;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        database.ImportedBatches.Add(new ImportedBatch { Id = batch.BatchId });
        await database.SaveChangesAsync(cancellationToken);

        var exhibitionIds = new int[batch.Exhibitions.Length];
        for (var index = 0; index < exhibitionIds.Length; index++)
            exhibitionIds[index] = (await exhibitions.CreateAsync(batch.Exhibitions[index], cancellationToken)).Id;

        var visitorIds = new int[batch.Visitors.Length];
        for (var index = 0; index < visitorIds.Length; index++)
            visitorIds[index] = (await visitors.CreateAsync(batch.Visitors[index], cancellationToken)).Id;

        var excursionIds = new int[batch.Excursions.Length];
        for (var index = 0; index < excursionIds.Length; index++)
        {
            var excursion = batch.Excursions[index];
            var selectedExhibitionIds = excursion.ExhibitionIndexes.Select(key => exhibitionIds[key]).ToArray();
            excursionIds[index] = (await excursions.CreateAsync(
                new(excursion.Date, excursion.Duration, selectedExhibitionIds), cancellationToken)).Id;
        }

        foreach (var ticket in batch.Tickets)
            await tickets.CreateAsync(new(excursionIds[ticket.ExcursionIndex], visitorIds[ticket.VisitorIndex],
                ticket.TicketType, ticket.Price), cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static void Validate(MuseumImportBatch batch)
    {
        if (batch.BatchId == Guid.Empty || batch.Exhibitions is not { Length: > 0 }
            || batch.Visitors is not { Length: > 0 } || batch.Excursions is not { Length: > 0 }
            || batch.Tickets is not { Length: > 0 })
            throw new InvalidDataException("Пакет должен содержать идентификатор, выставки, посетителей, экскурсии и билеты.");

        if (batch.Exhibitions.Any(item => item is null || string.IsNullOrWhiteSpace(item.Name)
            || item.Name.Length > 200 || !Enum.IsDefined(item.Theme) || item.HallNumber < 1
            || item.StartDate.Year < 1000 || item.EndDate < item.StartDate))
            throw new InvalidDataException("Пакет содержит некорректную выставку.");

        if (batch.Visitors.Any(item => item is null || string.IsNullOrWhiteSpace(item.FullName)
            || item.FullName.Length > 200 || string.IsNullOrWhiteSpace(item.Phone) || item.Phone.Length > 32
            || item.BirthDate.Year < 1000))
            throw new InvalidDataException("Пакет содержит некорректного посетителя.");

        if (batch.Excursions.Any(item => item is null || item.Duration <= TimeSpan.Zero
            || item.Date.Year < 1000 || item.ExhibitionIndexes is not { Length: > 0 }
            || item.ExhibitionIndexes.Length != item.ExhibitionIndexes.Distinct().Count()
            || item.ExhibitionIndexes.Any(index => index < 0 || index >= batch.Exhibitions.Length)))
            throw new InvalidDataException("Пакет содержит некорректную экскурсию или ссылку на выставку.");

        if (batch.Tickets.Any(item => item is null || !Enum.IsDefined(item.TicketType)
            || item.Price is < 0 or > 9_999_999_999_999_999.99m
            || item.ExcursionIndex < 0 || item.ExcursionIndex >= batch.Excursions.Length
            || item.VisitorIndex < 0 || item.VisitorIndex >= batch.Visitors.Length))
            throw new InvalidDataException("Пакет содержит некорректный билет или ссылку на экскурсию или посетителя.");
    }
}
