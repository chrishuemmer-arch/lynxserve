# LynxServe – Projekt-Notizen

## Build & Run (Dev)

```bash
dotnet build
dotnet run --urls http://localhost:5710
```

- App läuft auf Port 5710 (oder `AdminSettings.Port`)
- DB: `%LOCALAPPDATA%\LynxServe\lynxserve.db`
- Backups: `backups\` (täglich, 22:00)
- **Nicht** `dotnet bin/.../LynxServe.dll` direkt starten – Blazor-Assets fehlen dann. Immer `dotnet run` oder die publish-EXE nutzen.
- Vor `dotnet build`/`publish`: laufende App stoppen (`taskkill //F //IM dotnet.exe`), sonst Dateisperre.

## Release-Workflow (wichtig!)

Bei **jeder** Änderung, die der Kunde bekommen soll:

1. **Version bumpen** in `LynxServe.csproj` (`<Version>`, `<AssemblyVersion>`, `<FileVersion>`) und `installer/LynxServe.nsi` (`VIProductVersion`, `VIFileVersion`, `VIAddVersionKey FileVersion/ProductVersion`)
2. **Commit + Push** auf `master`
3. **Self-contained Publish:**
   ```bash
   dotnet publish -c Release -r win-x64 --self-contained true -o installer/publish
   ```
4. **Installer bauen:**
   ```bash
   "/c/Program Files (x86)/NSIS/makensis.exe" installer/LynxServe.nsi
   ```
5. **GitHub Release** mit Tag `v<Version>` erstellen + `installer/LynxServe-Setup.exe` als Asset hochladen (API oder Browser)
6. **USB-Stick** `N:\LynxServe\` aktualisieren (falls eingesteckt)

Der Auto-Update der Kunden findet neue Releases automatisch (Prüfung alle 30 Min + beim Start). Ohne neuen GitHub-Release sehen Kunden nichts.

## Lizenz-System

- RSA-2048, Format `LXS-{Ablaufdatum|PERM}.{Signatur}` (alt: `LXS-{Signatur}` = ungültig)
- Privater Schlüssel: `%APPDATA%\LynxServe\license-private-key.pem` (NUR Dev-PC, nie ausliefern!)
- `Lizenz generieren.bat` – interaktiv, `--no-build` (funktioniert während App läuft)
- `Lizenz widerrufen.bat` – `--revoke-license --key <KEY>` → `revoked-licenses.txt` (wirkt erst nach Update)
- Web-Aktivierung: `/license` (deutsche UI), Redirect-Gate für alle Routen
- Lizenz in HKCU `SOFTWARE\LynxServe` + `%LOCALAPPDATA%\LynxServe\lynxserve.lic`

## Auto-Update

- `UpdateCheckService` (BackgroundService): GitHub Releases Check alle 30 Min + Start, Auto-Download nach `%LOCALAPPDATA%\LynxServe\updates\`
- Update-Button: schwebende Banner (UpdateChecker.razor) + Einstellungen > Update-Card
- `/update/install` Endpoint startet Installer; NSIS `.onInit` killt `LynxServe.exe` vor der Installation

## Codesignatur

Der Installer ist **nicht signiert** → Windows SmartScreen zeigt Warnung. Für Kunden akzeptabel, bei Bedarf Zertifikat kaufen.

## Kunden-Hardware-IDs (bekannt)

- Dev-PC: `FA294B7AE94B5050`
- Test-Laptop: `007130FB91C625AB`
