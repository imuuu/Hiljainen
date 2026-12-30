# Hiljainen

A small Windows tray app for keeping game editors and automated playtests quiet.
The interface defaults to Finnish. Start with `--en` for English. This is a **0.1.0-beta.3** preview for x64 Windows with .NET Framework 4.8.

**Starting the app immediately enables three rules** for Unity editors, standalone Unity games and Godot. This includes games you start yourself. All matching processes can be affected.

## Quick start

Download the win-x64 ZIP from Releases, extract it and start Hiljainen.exe. No installation required.
Choose the rules you want. Click **Add app** with the field empty to select an audio source or browse for an executable. You can also paste a path, enter a file name or double-click an audio session. Rules match by file name only. The Activity tab shows recent changes. X hides the app. Use the tray menu to restore audio and quit.

For the English interface shown below, run `.\Hiljainen.exe --en` in PowerShell from the extracted folder.

For English with automatic detection of standalone Unity games initially **off**, open PowerShell in the extracted folder and run

```powershell
.\Hiljainen.exe --en --no-games
```

The two flags work independently. Quit an existing copy first. The flags only affect a new instance.

![English interface with the default rules enabled](hiljainen-en.png)

## Käyttö

1. Sulje aiempi versio valinnalla **Palauta äänet ja lopeta**. Käynnistä Hiljainen.exe.
2. Jätä kytkin päälle niiden ohjelmien kohdalle, jotka haluat mykistää. Paina **Lisää ohjelma** tyhjällä kentällä valitaksesi äänilähteen tai .exe-tiedoston. Voit myös kirjoittaa nimen tai liittää polun. Sääntö koskee kaikkia samannimisiä prosesseja.
3. **Mykistetty** tarkoittaa ohjelman vahvistamaa muutosta. **Jo mykistetty** tarkoittaa, että ääni oli valmiiksi pois. Ilmoitus näkyy neljä sekuntia päänäytöllä. Sen voi kytkeä pois.
4. X piilottaa ikkunan. Avaa se uudelleen ilmoitusalueen turkoosista kuvakkeesta. **Palauta äänet ja lopeta** yrittää palauttaa vielä tavoitettavat omat mykistykset. Valinnat nollautuvat.

## What it does

- Watches Windows Core Audio playback sessions on active output devices. Session notifications trigger a scan, with a fallback scan every 900 ms. It changes the per-session mute flag and checks the result.
- Matches Unity.exe, common Godot executable names including the Godot_v prefix, and custom executable names without regard to case. A custom name applies to every process with that name, regardless of folder.
- For standalone Unity detection on fixed drives it checks the executable folder for UnityPlayer.dll and a corresponding GameName_Data directory. Renamed Godot exports may need a custom rule.
- The tray menu lets you reopen or quit. Closing the window keeps the app running. A second launch requests that the running copy open its window.
- Process names and IDs appear in the UI and popups. Up to 100 events stay in memory. Disable popups before screen sharing if necessary.
- No audio capture, microphone changes, global volume adjustments, telemetry, update service, startup registration or settings files. The app reads process information and checks file existence. Windows itself can remember mixer settings.

## Playing games

The standalone Unity rule also covers games launched manually. Turn it off or start with `--no-games` to skip automatic Unity game detection. Name-based rules still apply. The notification window can be disabled independently.

The app reads playback session process names. For unmatched sessions with standalone detection enabled, it requests [limited process query access](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew) for the executable path and caches the classification per session. It does not inject code, read game memory or write game files. Mute changes use [Windows Core Audio](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-isimpleaudiovolume-setmute). Compatibility with anti-cheat systems has not been tested or certified.

## Limits

A first sound may escape before a session is detected. Shared, inaccessible or exclusive-mode streams may escape control. Detection by name or folder can produce false matches. An enabled rule will reapply mute after a manual unmute.

Restoration tracks session instances changed by this run. A crash, forced exit, disconnected device or ended process may leave a mixer setting muted. Manual changes to the same mute flag cannot always be distinguished. If needed, turn off the rule and unmute the app in the Windows volume mixer while it is playing.

## Build and test

From the repository folder in PowerShell on x64 Windows, run

```powershell
.\build.ps1
.\bin\Hiljainen.exe
```

The build script uses the .NET Framework C# compiler and Windows libraries. No package downloads or administrator privileges are required. The executable is unsigned.

For the checks, close any previous copy of the test program and use a machine with an active default playback device. Run

```powershell
.\build.ps1 -Test
```

The checks play silent PCM, target HiljainenChecks.exe, check mute confirmation and verify that a second observer leaves an existing mute intact. The test expects the test program to start unmuted.

Before a stable release, verify actual Unity and Godot builds, changing outputs during playback, multiple sessions for one app, tray exit, different display scaling and a second Windows installation.

[MIT license](LICENSE)
