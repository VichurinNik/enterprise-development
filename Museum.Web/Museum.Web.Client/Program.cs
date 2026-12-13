using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Museum.Web.Client;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddScoped(_ =>
{
    var http = new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) };
    http.DefaultRequestHeaders.Add("X-Museum-Client", "1");
    return http;
});
builder.Services.AddScoped<MuseumClient>();
builder.Services.AddScoped<AccountClient>();
await builder.Build().RunAsync();
