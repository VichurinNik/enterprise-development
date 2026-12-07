using Bogus;
using Museum.Contracts.Exhibitions;
using Museum.Contracts.Imports;
using Museum.Contracts.Visitors;
using Museum.Shared.Enums;

namespace Museum.Generator;

/// <summary>Генерирует согласованные данные для импорта в музей.</summary>
public sealed class MuseumBatchGenerator
{
    public const int MaxExcursionsPerBatch = 50;

    public MuseumImportBatch Generate(int excursionCount, DateTime firstDate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(excursionCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(excursionCount, MaxExcursionsPerBatch);

        var faker = new Faker("ru");
        var exhibitions = new ExhibitionCreateUpdateDto[excursionCount + 1];
        var visitors = new VisitorCreateUpdateDto[excursionCount * 2];
        var excursions = new GeneratedExcursion[excursionCount];
        var tickets = new GeneratedTicket[visitors.Length];
        var startDate = firstDate.Date;
        var endDate = startDate.AddDays(excursionCount + 7);

        for (var index = 0; index < exhibitions.Length; index++)
        {
            var theme = faker.PickRandom<ExhibitionTheme>();
            var collection = theme switch
            {
                ExhibitionTheme.History => "История города",
                ExhibitionTheme.Art => "Живопись и графика",
                ExhibitionTheme.Archaeology => "Археологические находки",
                _ => "История науки"
            };
            var name = $"{collection} ({faker.Address.City()})";
            exhibitions[index] = new ExhibitionCreateUpdateDto(
                name, theme, faker.Random.Int(1, 15), startDate, endDate);
        }

        for (var index = 0; index < excursions.Length; index++)
        {
            excursions[index] = new GeneratedExcursion(
                firstDate.AddDays(index).AddMinutes(faker.Random.Int(0, 60)),
                TimeSpan.FromMinutes(faker.Random.Int(35, 90)),
                [index, index + 1]);
        }

        for (var index = 0; index < visitors.Length; index++)
        {
            visitors[index] = new VisitorCreateUpdateDto(
                faker.Name.FullName(),
                $"+7900{faker.Random.Int(0, 9_999_999):D7}",
                DateOnly.FromDateTime(faker.Date.Past(55, startDate.AddYears(-12))));
            var ticketType = index % 2 == 0 ? TicketType.Adult : TicketType.Discounted;
            var price = ticketType == TicketType.Adult ? faker.Random.Int(450, 700) : faker.Random.Int(150, 300);
            tickets[index] = new GeneratedTicket(index / 2, index, ticketType, price);
        }

        return new MuseumImportBatch(Guid.NewGuid(), exhibitions, visitors, excursions, tickets);
    }
}
