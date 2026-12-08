using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Museum.Domain.Repositories;
using Museum.Application.Services;
using Museum.Api;
using Museum.Api.Messaging;
using Museum.Infrastructure.MySql;
using Museum.Infrastructure.MySql.Repositories;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var enumConverter = new JsonStringEnumConverter();
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ApiExceptionFilter>();
    options.Filters.Add<DatabaseTransactionFilter>();
}).AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(enumConverter));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(enumConverter));
builder.Services.AddOpenApi();

builder.AddMuseumDatabase();
builder.Services.AddScoped(typeof(IRepository<>), typeof(MySqlRepository<>));
builder.Services.AddScoped<IExcursionExhibitionRepository, MySqlExcursionExhibitionRepository>();

builder.Services.AddScoped<IVisitorService, VisitorService>();
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddScoped<IExcursionService, ExcursionService>();
builder.Services.AddScoped<IExhibitionService, ExhibitionService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();

if (builder.Configuration.GetConnectionString("rabbitmq") is not null)
{
    builder.Services.AddScoped<MuseumBatchImporter>();
    builder.Services.AddHostedService<MuseumImportConsumer>();
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<MuseumDbContext>();
    await database.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("Museum API Reference")
               .WithTheme(ScalarTheme.Moon);
    });
}

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
