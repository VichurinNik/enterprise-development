using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Museum.Infrastructure.MySql;

namespace Museum.IntegrationTests.Fixtures;

public sealed class MuseumApiFixture
{
    public async Task<Session> StartAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));

        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Museum_AppHost>(
            ["Testing:DisableDataVolume=true", "Testing:DisableMessaging=true"], timeout.Token);

        var api = builder.CreateResourceBuilder<ProjectResource>("api");
        var museum = builder.CreateResourceBuilder<MySqlDatabaseResource>("museum");
        builder.AddProject("api-second", api.Resource.GetProjectMetadata().ProjectPath, launchProfileName: "http")
            .WithReference(museum)
            .WaitFor(museum)
            .WithHttpHealthCheck("/health")
            .WithExplicitStart();

        var app = await builder.BuildAsync(timeout.Token);
        try
        {
            await app.StartAsync(timeout.Token);
            await app.ResourceNotifications.WaitForResourceHealthyAsync("api", timeout.Token);
            var databaseConnection = await app.GetConnectionStringAsync("museum", timeout.Token)
                ?? throw new InvalidOperationException("Aspire не передал подключение к тестовой базе.");
            return new Session(app, app.CreateHttpClient("api"), databaseConnection);
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    public sealed class Session(
        DistributedApplication app, HttpClient client, string databaseConnection) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public MuseumDbContext CreateDatabaseContext() => new(
            new DbContextOptionsBuilder<MuseumDbContext>()
                .UseMySql(databaseConnection, new MySqlServerVersion(new Version(8, 4))).Options);

        public async Task<HttpClient> StartSecondApiAsync(CancellationToken cancellationToken)
        {
            var commands = app.Services.GetRequiredService<ResourceCommandService>();
            var result = await commands.ExecuteCommandAsync(
                "api-second", KnownResourceCommands.StartCommand, cancellationToken);
            if (!result.Success)
                throw new InvalidOperationException($"Aspire не запустил второй API: {result.Message}");

            await app.ResourceNotifications.WaitForResourceHealthyAsync("api-second", cancellationToken);
            return app.CreateHttpClient("api-second");
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await app.DisposeAsync();
        }
    }
}
