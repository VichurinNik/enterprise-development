using Museum.Contracts.Exhibitions;
using Museum.Contracts.Visitors;
using Museum.Shared.Enums;

namespace Museum.Contracts.Imports;

/// <summary>Пакет связанных музейных данных. Индексы в связях начинаются с нуля.</summary>
/// <param name="BatchId">Идентификатор пакета, который сохраняется при повторной отправке.</param>
/// <param name="Exhibitions">Выставки, на которые ссылаются экскурсии пакета.</param>
/// <param name="Visitors">Посетители, на которых ссылаются билеты пакета.</param>
/// <param name="Excursions">Экскурсии, на которые ссылаются билеты пакета.</param>
/// <param name="Tickets">Билеты на экскурсии для посетителей пакета.</param>
public sealed record MuseumImportBatch(
    Guid BatchId,
    ExhibitionCreateUpdateDto[] Exhibitions,
    VisitorCreateUpdateDto[] Visitors,
    GeneratedExcursion[] Excursions,
    GeneratedTicket[] Tickets);

/// <summary>Экскурсия со ссылками на выставки из того же пакета.</summary>
/// <param name="Date">Дата и время начала экскурсии.</param>
/// <param name="Duration">Продолжительность экскурсии.</param>
/// <param name="ExhibitionIndexes">Индексы выбранных выставок в массиве <see cref="MuseumImportBatch.Exhibitions"/>.</param>
public sealed record GeneratedExcursion(DateTime Date, TimeSpan Duration, int[] ExhibitionIndexes);

/// <summary>Билет со ссылками на экскурсию и посетителя из того же пакета.</summary>
/// <param name="ExcursionIndex">Индекс экскурсии в массиве <see cref="MuseumImportBatch.Excursions"/>.</param>
/// <param name="VisitorIndex">Индекс посетителя в массиве <see cref="MuseumImportBatch.Visitors"/>.</param>
/// <param name="TicketType">Категория билета.</param>
/// <param name="Price">Стоимость билета.</param>
public sealed record GeneratedTicket(int ExcursionIndex, int VisitorIndex, TicketType TicketType, decimal Price);

/// <summary>Общая очередь генератора и API.</summary>
public static class MuseumImportQueue
{
    /// <summary>Имя очереди пакетов импорта.</summary>
    public const string Name = "museum.import.v1";
}
