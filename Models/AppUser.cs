namespace LynxServe.Models;

public class AppUser
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PinHash { get; set; } = string.Empty;
    public string BackgroundColor { get; set; } = "#f8f9fa";
    public bool IsActive { get; set; } = true;
}
