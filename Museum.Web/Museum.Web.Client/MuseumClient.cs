using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Museum.Web.Client;

public sealed class MuseumClient(HttpClient http)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<T[]> ListAsync<T>(string resource) =>
        await http.GetFromJsonAsync<T[]>($"api/{resource}", _json) ?? [];

    public Task<T?> GetAsync<T>(string resource, int id) =>
        http.GetFromJsonAsync<T>($"api/{resource}/{id}", _json);

    public async Task SaveAsync<T>(string resource, int? id, T value)
    {
        using var response = id is int key
            ? await http.PutAsJsonAsync($"api/{resource}/{key}", value, _json)
            : await http.PostAsJsonAsync($"api/{resource}", value, _json);
        response.EnsureSuccessStatusCode();
    }
}
