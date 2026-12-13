using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var mysql = builder.AddMySql("mysql").WithImageTag("8.4");

if (!builder.Configuration.GetValue<bool>("Testing:DisableDataVolume"))
    mysql.WithDataVolume();

var museum = mysql.AddDatabase("museum");

var api = builder.AddProject<Projects.Museum_Api>("api", launchProfileName: "http")
    .WithEnvironment("MuseumAccess__Required",
        builder.Configuration.GetValue("MuseumAccess:Required",
            !builder.Configuration.GetValue<bool>("Testing:DisableDataVolume")).ToString())
    .WithReference(museum)
    .WaitFor(museum)
    .WithHttpHealthCheck("/health")
    .WithUrlForEndpoint("http", url =>
    {
        url.DisplayText = "Scalar";
        url.Url = "/scalar/v1";
    });

if (!builder.Configuration.GetValue<bool>("Testing:DisableMessaging"))
{
    var rabbitMq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();
    api.WithReference(rabbitMq).WaitFor(rabbitMq);
    var generator = builder.AddProject<Projects.Museum_Generator>("generator")
        .WithReference(rabbitMq)
        .WaitFor(rabbitMq)
        .WaitFor(api);

    foreach (var option in builder.Configuration.GetSection("Generator").GetChildren())
        generator.WithEnvironment($"Generator__{option.Key}", option.Value);
}

builder.AddProject<Projects.Museum_Web>("web", launchProfileName: "http")
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
