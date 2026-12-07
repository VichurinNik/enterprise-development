namespace Museum.Infrastructure.MySql;

/// <summary>Отмечает пакет RabbitMQ, уже сохранённый в MySQL.</summary>
public sealed class ImportedBatch
{
    /// <summary>Идентификатор пакета, присвоенный генератором.</summary>
    public Guid Id { get; init; }
}
