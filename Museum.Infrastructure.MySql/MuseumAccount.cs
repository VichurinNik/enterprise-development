namespace Museum.Infrastructure.MySql;

/// <summary>Учётная запись посетителя сайта музея.</summary>
public sealed class MuseumAccount
{
    /// <summary>Нормализованный адрес электронной почты.</summary>
    public string Email { get; set; } = "";

    /// <summary>Хеш пароля.</summary>
    public string PasswordHash { get; set; } = "";
}
