using Museum.Shared.Enums;

namespace Museum.Web.Client;

internal static class ExhibitionThemeText
{
    internal static string GetLabel(ExhibitionTheme theme) => theme switch
    {
        ExhibitionTheme.History => "История",
        ExhibitionTheme.Art => "Искусство",
        ExhibitionTheme.Archaeology => "Археология",
        ExhibitionTheme.Science => "Наука",
        _ => theme.ToString()
    };
}
