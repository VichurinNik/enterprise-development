using Museum.Infrastructure.MySql;

namespace Museum.Api;

/// <summary>
/// Настраивает подключение к MySQL через Aspire.
/// </summary>
internal static class MuseumDatabaseConfiguration
{
    internal static void AddMuseumDatabase(this WebApplicationBuilder builder)
    {
        builder.AddMySqlDbContext<MuseumDbContext>("museum", settings =>
        {
            // Транзакция охватывает весь запрос. Повтор отдельной команды нарушил бы эту границу.
            settings.DisableRetry = true;
            settings.ServerVersion = "8.4.0-mysql";
        });
    }
}
