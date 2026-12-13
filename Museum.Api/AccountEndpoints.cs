using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Museum.Infrastructure.MySql;
using MySqlConnector;

namespace Museum.Api;

internal static class AccountEndpoints
{
    internal const string StaffRole = "Staff";
    internal record Credentials(string? Email, string? Password);
    internal record AccountStatus(string? Email, bool IsStaff);

    internal static void MapAccounts(this WebApplication app)
    {
        var group = app.MapGroup("/api/account");
        group.MapGet("/me", (ClaimsPrincipal user) => new AccountStatus(user.Identity?.Name, user.IsInRole(StaffRole)));
        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync);
        group.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> RegisterAsync(Credentials input, IConfiguration config,
        MuseumDbContext database, IPasswordHasher<MuseumAccount> hasher, CancellationToken token)
    {
        var email = Normalize(input.Email);
        if (email is null || input.Password is not { Length: >= 10 and <= 128 })
            return Results.BadRequest();

        if (email == Normalize(config["MuseumAccess:StaffEmail"]) ||
            await database.Accounts.AnyAsync(account => account.Email == email, token))
            return Results.Conflict();

        var account = new MuseumAccount { Email = email };
        account.PasswordHash = hasher.HashPassword(account, input.Password);
        database.Accounts.Add(account);
        try { await database.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            return Results.Conflict();
        }
        return Results.NoContent();
    }

    private static async Task<IResult> LoginAsync(Credentials input, HttpContext http, IConfiguration config,
        MuseumDbContext database, IPasswordHasher<MuseumAccount> hasher, CancellationToken token)
    {
        var email = Normalize(input.Email);
        if (email is null || input.Password is not { Length: > 0 and <= 128 })
            return Results.Unauthorized();

        var staff = email == Normalize(config["MuseumAccess:StaffEmail"]);
        if (staff)
        {
            if (config["MuseumAccess:StaffPassword"] is not { Length: >= 10 } secret ||
                !CryptographicOperations.FixedTimeEquals(
                    SHA256.HashData(Encoding.UTF8.GetBytes(input.Password)),
                    SHA256.HashData(Encoding.UTF8.GetBytes(secret))))
                return Results.Unauthorized();
        }
        else
        {
            var account = await database.Accounts.FindAsync([email], token);
            if (account is null || hasher.VerifyHashedPassword(account, account.PasswordHash, input.Password) ==
                PasswordVerificationResult.Failed)
                return Results.Unauthorized();
        }

        List<Claim> claims = [new(ClaimTypes.Name, email)];
        if (staff)
            claims.Add(new Claim(ClaimTypes.Role, StaffRole));
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        return Results.Ok(new AccountStatus(email, staff));
    }

    private static string? Normalize(string? email)
    {
        var value = email?.Trim();
        return value is { Length: > 0 and <= 254 } &&
            System.Net.Mail.MailAddress.TryCreate(value, out var address) && address.Address == value
            ? value.ToLowerInvariant() : null;
    }
}
