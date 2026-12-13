using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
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
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "museum-session";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
});
builder.Services.AddScoped<IPasswordHasher<MuseumAccount>, PasswordHasher<MuseumAccount>>();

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

app.UseAuthentication();
var requireStaff = builder.Configuration.GetValue("MuseumAccess:Required", true);
app.Use(async (http, next) =>
{
    var path = http.Request.Path;
    if (path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
    {
        var account = path.StartsWithSegments("/api/account", StringComparison.OrdinalIgnoreCase);
        var read = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
        var publicCatalog = path.StartsWithSegments("/api/exhibitions", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWithSegments("/api/excursions", StringComparison.OrdinalIgnoreCase);
        if (!read && (account || requireStaff) && http.Request.Headers["X-Museum-Client"] != "1")
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (requireStaff && !account && !(read && publicCatalog) && !http.User.IsInRole(AccountEndpoints.StaffRole))
        {
            http.Response.StatusCode = http.User.Identity?.IsAuthenticated == true
                ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
            return;
        }
    }
    await next(http);
});
app.MapAccounts();
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
