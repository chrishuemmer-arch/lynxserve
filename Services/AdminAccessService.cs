using Microsoft.JSInterop;

namespace LynxServe.Services;

public sealed class AdminAccessService(AdminPinService adminPinService, AdminSessionRegistry sessions, IJSRuntime js)
{
    public bool IsAuthenticated { get; private set; }

    public async Task<bool> AuthenticateAsync(string pin)
    {
        IsAuthenticated = await adminPinService.VerifyPinAsync(pin);
        if (IsAuthenticated)
        {
            await js.InvokeVoidAsync("lynxServe.setSessionValue", "lynxServe.adminSession", sessions.Create());
        }

        return IsAuthenticated;
    }

    public async Task LoadAsync()
    {
        var token = await js.InvokeAsync<string?>("lynxServe.getSessionValue", "lynxServe.adminSession");
        IsAuthenticated = !string.IsNullOrEmpty(token) && sessions.IsValid(token);
    }

    public async Task SignOutAsync()
    {
        var token = await js.InvokeAsync<string?>("lynxServe.getSessionValue", "lynxServe.adminSession");
        if (!string.IsNullOrEmpty(token))
        {
            sessions.Revoke(token);
        }

        await js.InvokeVoidAsync("lynxServe.setSessionValue", "lynxServe.adminSession", "");
        IsAuthenticated = false;
    }
}
