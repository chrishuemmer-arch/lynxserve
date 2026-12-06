namespace LynxServe.Services;

public sealed class TableStatusNotifier
{
    public event Action? Changed;
    public int? LastReadyOrderUserId { get; private set; }
    public int? LastReadyOrderId { get; private set; }

    public void NotifyChanged() => Changed?.Invoke();

    public void NotifyOrderReady(int userId, int orderId)
    {
        LastReadyOrderUserId = userId;
        LastReadyOrderId = orderId;
        Changed?.Invoke();
    }

    public void ClearReadyNotification()
    {
        LastReadyOrderUserId = null;
        LastReadyOrderId = null;
    }
}
