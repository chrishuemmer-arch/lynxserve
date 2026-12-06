namespace LynxServe.Services;

public sealed class ProductCatalogNotifier
{
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}
