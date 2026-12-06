namespace LynxServe.Services;

public class ToastService
{
    public bool IsVisible { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public string Type { get; private set; } = "success";

    public event Action? Changed;

    public void Show(string message, string type = "success")
    {
        // Normalize type to valid CSS classes
        type = type switch
        {
            "info" => "primary",
            "error" => "danger",
            "warning" => "warning",
            _ => type
        };

        Message = message;
        Type = type;
        IsVisible = true;
        Changed?.Invoke();

        _ = HideAfterDelay();
    }

    public void Hide()
    {
        IsVisible = false;
        Changed?.Invoke();
    }

    private async Task HideAfterDelay()
    {
        await Task.Delay(5000);
        Hide();
    }
}
