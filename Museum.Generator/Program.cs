using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Museum.Generator;

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddOptions<GeneratorOptions>()
    .BindConfiguration("Generator")
    .Validate(settings => settings.ExcursionsPerBatch is >= 1 and <= MuseumBatchGenerator.MaxExcursionsPerBatch
        && settings.IntervalSeconds > 0 && settings.RetrySeconds > 0
        && (settings.BatchCount is null or > 0), "Недопустимые параметры генератора.")
    .ValidateOnStart();
builder.Services.AddSingleton<MuseumBatchGenerator>();
builder.Services.AddHostedService<MuseumDataPublisher>();

await builder.Build().RunAsync();
