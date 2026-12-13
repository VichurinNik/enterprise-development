using System.Net;
using System.Net.Http.Json;

namespace Museum.Web.Client;

public sealed class AccountClient(HttpClient http)
{
    public record Status(string? Email, bool IsStaff);

    public async Task<Status?> GetAsync() => await http.GetFromJsonAsync<Status>("api/account/me");

    public async Task<HttpStatusCode> SubmitAsync(string action, string email, string password)
    {
        using var response = await http.PostAsJsonAsync($"api/account/{action}", new { email, password });
        return response.StatusCode;
    }

    public async Task SignOutAsync()
    {
        using var response = await http.PostAsync("api/account/logout", null);
        response.EnsureSuccessStatusCode();
    }
}
