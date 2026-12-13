using Museum.Web.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveWebAssemblyComponents();
builder.Services.AddHttpForwarder();

var apiAddress = builder.Configuration["services:api:http:0"]
    ?? builder.Configuration["MuseumApi:BaseUrl"];

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.UseWebAssemblyDebugging();
else
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

app.UseAntiforgery();
app.MapStaticAssets();
if (apiAddress is not null)
    app.MapForwarder("/api/{**path}", apiAddress);

app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Museum.Web.Client._Imports).Assembly);

app.Run();
