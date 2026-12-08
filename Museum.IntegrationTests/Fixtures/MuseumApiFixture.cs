using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Museum.Infrastructure.MySql;
using RabbitMQ.Client;

namespace Museum.IntegrationTests.Fixtures;

public sealed class MuseumApiFixture
{
    public Task<Session> StartAsync(CancellationToken cancellationToken) =>
        StartAsync(enableImports: false, cancellationToken);

    public Task<Session> StartImportAsync(CancellationToken cancellationToken) =>
        StartAsync(enableImports: true, cancellationToken);

    private static async Task<Session> StartAsync(bool enableImports, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(enableImports ? 4 : 3));

        string[] arguments = enableImports
            ? ["Testing:DisableDataVolume=true", "Generator:BatchCount=1", "Generator:ExcursionsPerBatch=2"]
            : ["Testing:DisableDataVolume=true", "Testing:DisableMessaging=true"];
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Museum_AppHost>(
            arguments, timeout.Token);

        if (enableImports)
        {
            Assert.Contains(builder.Resources, resource => resource.Name == "rabbitmq");
            Assert.Contains(builder.Resources, resource => resource.Name == "generator");
        }
        else
        {
            var api = builder.CreateResourceBuilder<ProjectResource>("api");
            var museum = builder.CreateResourceBuilder<MySqlDatabaseResource>("museum");
            builder.AddProject("api-second", api.Resource.GetProjectMetadata().ProjectPath, launchProfileName: "http")
                .WithReference(museum)
                .WaitFor(museum)
                .WithHttpHealthCheck("/health")
                .WithExplicitStart();
        }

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

        public async Task<IConnection> OpenRabbitMqConnectionAsync(CancellationToken cancellationToken)
        {
            var brokerAddress = await app.GetConnectionStringAsync("rabbitmq", cancellationToken)
                ?? throw new InvalidOperationException("Aspire не передал подключение к тестовому RabbitMQ.");
            var factory = new ConnectionFactory { Uri = new Uri(brokerAddress) };
            return await factory.CreateConnectionAsync(cancellationToken);
        }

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
