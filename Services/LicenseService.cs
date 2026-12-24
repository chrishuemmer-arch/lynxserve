using System.Security.Cryptography;
using System.Text;

namespace LynxServe.Services;

public class LicenseService
{
    private const string RegistryKeyPath = @"SOFTWARE\LynxServe";
    private const string RegistryLicenseValue = "LicenseKey";
    private const string RegistryHardwareValue = "HardwareId";
    private const string LicenseFileName = "lynxserve.lic";

    // Embedded public key for license verification
    private const string PublicKeyPem = @"-----BEGIN RSA PUBLIC KEY-----
MIIBCgKCAQEA0gsvy7epYm197ifivFjEJciCQxLiC3w8UbQDYIrN7Bi3pvKTrmLp
QjomX1MOziqdaHBrmyVw/V7O9D9qB9m04O0A7Y7BrqlW0p7nhk313IZbSdDSsrTG
146BaUsy23uw9dItazNOPB06WUV1QVFRE2EEfx+scsV0db9gn0asyaPFqSJ3Hdt2
K3aIURHT2K6/9YzKbHZ+RZVJfV/SZ8ZpiBxY2GuV6RzUzck1bLsGT6DW5orC2goD
JlPEnBGqH3I95tNpVhZrzEIeP2l9rLJCOFNTNjU2myzi/SLIjQn2Lc2Uwm3ekCcy
5w2Q+Nzb3uok6HNoQjD6S2THBNR1QrZo9QIDAQAB
-----END RSA PUBLIC KEY-----";

    public bool IsLicensed { get; private set; }
    public string? LicenseKey { get; private set; }
    public string? HardwareId { get; private set; }

    public bool ValidateOrRegister(string licenseKey, string hardwareId)
    {
        // Validate license key format and signature
        if (!IsValidLicenseKey(licenseKey, hardwareId))
        {
            #if DEBUG
            Console.WriteLine("[LicenseService] Invalid license key format or signature");
            #endif
            return false;
        }

        var storedLicense = GetStoredLicense();
        var storedHardware = GetStoredHardwareId();

        #if DEBUG
        Console.WriteLine($"[LicenseService] StoredLicense: {(storedLicense ?? "null")}");
        Console.WriteLine($"[LicenseService] StoredHardware: {(storedHardware ?? "null")}");
        Console.WriteLine($"[LicenseService] CurrentHardware: {hardwareId}");
        #endif

        if (storedLicense is null)
        {
            // First run - store license and hardware
            StoreLicense(licenseKey, hardwareId);
            LicenseKey = licenseKey;
            HardwareId = hardwareId;
            IsLicensed = true;
            return true;
        }

        // Check if license matches
        if (storedLicense != licenseKey)
        {
            #if DEBUG
            Console.WriteLine("[LicenseService] License mismatch");
            #endif
            return false;
        }

        // Check if hardware matches
        if (storedHardware != hardwareId)
        {
            #if DEBUG
            Console.WriteLine("[LicenseService] Hardware mismatch");
            #endif
            return false;
        }

        LicenseKey = licenseKey;
        HardwareId = hardwareId;
        IsLicensed = true;
        return true;
    }

    public bool CheckExistingLicense(string hardwareId)
    {
        var storedLicense = GetStoredLicense();
        var storedHardware = GetStoredHardwareId();

        if (storedLicense is null || storedHardware is null)
        {
            return false;
        }

        if (storedHardware != hardwareId)
        {
            return false;
        }

        // Verify license signature is still valid for this hardware
        if (!IsValidLicenseKey(storedLicense, hardwareId))
        {
            return false;
        }

        LicenseKey = storedLicense;
        HardwareId = storedHardware;
        IsLicensed = true;
        return true;
    }

    public static bool IsValidLicenseKey(string key, string hardwareId)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(hardwareId))
            return false;

        // Format: LXS-{base64url signature}
        if (!key.StartsWith("LXS-"))
            return false;

        var signaturePart = key.Substring(4);
        if (string.IsNullOrWhiteSpace(signaturePart))
            return false;

        try
        {
            // Decode base64url signature
            var signatureBytes = DecodeBase64Url(signaturePart);

            // Verify signature with public key
            using var rsa = RSA.Create();
            rsa.ImportFromPem(PublicKeyPem);

            var dataBytes = Encoding.UTF8.GetBytes(hardwareId);
            var isValid = rsa.VerifyData(dataBytes, signatureBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            
            #if DEBUG
            Console.WriteLine($"[LicenseService] IsValidLicenseKey: {isValid}");
            Console.WriteLine($"[LicenseService] HardwareId: {hardwareId}");
            Console.WriteLine($"[LicenseService] Signature length: {signatureBytes.Length}");
            #endif
            
            return isValid;
        }
        catch (Exception ex)
        {
            #if DEBUG
            Console.WriteLine($"[LicenseService] Error: {ex.Message}");
            #endif
            return false;
        }
    }

    public static string GenerateLicenseKey(string hardwareId, string privateKeyPem)
    {
        if (string.IsNullOrWhiteSpace(hardwareId) || string.IsNullOrWhiteSpace(privateKeyPem))
            throw new ArgumentException("Hardware ID and private key are required");

        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);

        var dataBytes = Encoding.UTF8.GetBytes(hardwareId);
        var signature = rsa.SignData(dataBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        var signatureBase64 = Convert.ToBase64String(signature);
        var signatureBase64Url = signatureBase64.Replace('+', '-').Replace('/', '_').TrimEnd('=');

        return $"LXS-{signatureBase64Url}";
    }

    private static byte[] DecodeBase64Url(string base64Url)
    {
        var base64 = base64Url.Replace('-', '+').Replace('_', '/');
        switch (base64.Length % 4)
        {
            case 2: base64 += "=="; break;
            case 3: base64 += "="; break;
        }
        return Convert.FromBase64String(base64);
    }

    private string? GetStoredLicense()
    {
        // 1. Registry prüfen (HKCU - no admin needed)
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            var license = key?.GetValue(RegistryLicenseValue)?.ToString();
            if (!string.IsNullOrEmpty(license))
            {
                return license;
            }
        }
        catch { }

        // 2. Datei in AppData prüfen
        try
        {
            var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LynxServe");
            var licensePath = Path.Combine(appDataPath, LicenseFileName);
            if (File.Exists(licensePath))
            {
                var content = File.ReadAllText(licensePath).Trim();
                var parts = content.Split('|');
                if (parts.Length >= 2)
                {
                    return parts[0]; // License key
                }
            }
        }
        catch { }

        return null;
    }

    private string? GetStoredHardwareId()
    {
        // 1. Registry prüfen (HKCU - no admin needed)
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            var hardwareId = key?.GetValue(RegistryHardwareValue)?.ToString();
            if (!string.IsNullOrEmpty(hardwareId))
            {
                return hardwareId;
            }
        }
        catch { }

        // 2. Datei in AppData prüfen
        try
        {
            var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LynxServe");
            var licensePath = Path.Combine(appDataPath, LicenseFileName);
            if (File.Exists(licensePath))
            {
                var content = File.ReadAllText(licensePath).Trim();
                var parts = content.Split('|');
                if (parts.Length >= 2)
                {
                    return parts[1]; // Hardware ID
                }
            }
        }
        catch { }

        return null;
    }

    private void StoreLicense(string licenseKey, string hardwareId)
    {
        // 1. In Registry speichern (HKCU - no admin needed)
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            key?.SetValue(RegistryLicenseValue, licenseKey, Microsoft.Win32.RegistryValueKind.String);
            key?.SetValue(RegistryHardwareValue, hardwareId, Microsoft.Win32.RegistryValueKind.String);
        }
        catch { }

        // 2. In Datei in AppData speichern
        try
        {
            var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LynxServe");
            Directory.CreateDirectory(appDataPath);
            var licensePath = Path.Combine(appDataPath, LicenseFileName);
            File.WriteAllText(licensePath, $"{licenseKey}|{hardwareId}");
            File.SetAttributes(licensePath, FileAttributes.Hidden | FileAttributes.System);
        }
        catch { }
    }
}
