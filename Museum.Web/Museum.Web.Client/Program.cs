using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Museum.Web.Client;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<MuseumClient>();
await builder.Build().RunAsync();