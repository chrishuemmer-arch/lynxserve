namespace LynxServe.Components;

internal static class AdminPages
{
    public static bool IsAdminPage(string? path) =>
        path is "/statistics" or "/articles" or "/users" or "/journal" or "/settings";
}
