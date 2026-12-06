using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace LynxServe.Services;

public class HardwareIdService
{
    private const string RegistryKeyPath = @"SOFTWARE\LynxServe";
    private const string RegistryValueName = "HardwareId";
    private const string LicenseFileName = ".lynxserve.lic";

    public string GetHardwareId()
    {
        var components = new List<string>();

        // CPU ID
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT ProcessorId FROM Win32_Processor");
            foreach (var obj in searcher.Get())
            {
                components.Add($"CPU:{obj["ProcessorId"]}");
            }
        }
        catch { }

        // Motherboard Serial
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BaseBoard");
            foreach (var obj in searcher.Get())
            {
                components.Add($"MB:{obj["SerialNumber"]}");
            }
        }
        catch { }

        // BIOS Serial
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS");
            foreach (var obj in searcher.Get())
            {
                components.Add($"BIOS:{obj["SerialNumber"]}");
            }
        }
        catch { }

        // Windows Machine GUID (registry)
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            var guid = key?.GetValue("MachineGuid")?.ToString();
            if (!string.IsNullOrEmpty(guid))
            {
                components.Add($"GUID:{guid}");
            }
        }
        catch { }

        // Fallback: Computer name if nothing else works
        if (components.Count == 0)
        {
            components.Add($"NAME:{Environment.MachineName}");
        }

        var combined = string.Join("|", components.OrderBy(c => c));
        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(combined));
        return Convert.ToHexString(hash)[..16]; // 16 Zeichen = 64 Bit
    }

    public bool ValidateOrRegister(string currentHardwareId)
    {
        var storedId = GetStoredHardwareId();
        if (storedId is null)
        {
            // Erste Installation - ID speichern
            StoreHardwareId(currentHardwareId);
            return true;
        }

        return storedId == currentHardwareId;
    }

    private string? GetStoredHardwareId()
    {
        // 1. Registry prüfen
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(RegistryKeyPath);
            var registryId = key?.GetValue(RegistryValueName)?.ToString();
            if (!string.IsNullOrEmpty(registryId))
            {
                return registryId;
            }
        }
        catch { }

        // 2. Versteckte Datei prüfen
        try
        {
            var licensePath = Path.Combine(AppContext.BaseDirectory, LicenseFileName);
            if (File.Exists(licensePath))
            {
                var fileId = File.ReadAllText(licensePath).Trim();
                if (!string.IsNullOrEmpty(fileId))
                {
                    return fileId;
                }
            }
        }
        catch { }

        return null;
    }

    private void StoreHardwareId(string hardwareId)
    {
        // 1. In Registry speichern
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(RegistryKeyPath);
            key?.SetValue(RegistryValueName, hardwareId, Microsoft.Win32.RegistryValueKind.String);
        }
        catch { }

        // 2. In versteckter Datei speichern
        try
        {
            var licensePath = Path.Combine(AppContext.BaseDirectory, LicenseFileName);
            File.WriteAllText(licensePath, hardwareId);
            File.SetAttributes(licensePath, FileAttributes.Hidden | FileAttributes.System);
        }
        catch { }
    }
}
