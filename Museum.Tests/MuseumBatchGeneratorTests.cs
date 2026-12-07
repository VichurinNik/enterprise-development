using Museum.Generator;

namespace Museum.Tests;

public sealed class MuseumBatchGeneratorTests
{
    [Fact]
    public void GenerateCreatesConnectedAndVariedMuseumData()
    {
        var date = new DateTime(2026, 12, 1, 10, 0, 0);
        var batch = new MuseumBatchGenerator().Generate(3, date);

        Assert.NotEqual(Guid.Empty, batch.BatchId);
        Assert.Equal(4, batch.Exhibitions.Length);
        Assert.Equal(3, batch.Excursions.Length);
        Assert.Equal(6, batch.Visitors.Length);
        Assert.Equal(6, batch.Tickets.Length);
        Assert.Equal(6, batch.Tickets.Select(ticket => ticket.VisitorIndex).Distinct().Count());
        Assert.Equal(3, batch.Tickets.Select(ticket => ticket.ExcursionIndex).Distinct().Count());
        Assert.All(batch.Excursions, excursion =>
        {
            Assert.Equal(2, excursion.ExhibitionIndexes.Distinct().Count());
            Assert.True(excursion.Duration > TimeSpan.Zero);
            Assert.All(excursion.ExhibitionIndexes, index =>
            {
                var exhibition = batch.Exhibitions[index];
                Assert.InRange(excursion.Date, exhibition.StartDate, exhibition.EndDate);
            });
        });
        Assert.All(batch.Tickets, ticket =>
        {
            Assert.InRange(ticket.VisitorIndex, 0, batch.Visitors.Length - 1);
            Assert.InRange(ticket.ExcursionIndex, 0, batch.Excursions.Length - 1);
            Assert.True(ticket.Price > 0);
        });
    }

    [Fact]
    public void GenerateRejectsEmptyBatch()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MuseumBatchGenerator().Generate(0, DateTime.Today));
    }
}
