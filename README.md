# NotchDesk

A free, local-first, privacy-first Windows desktop notch app inspired by the feature categories of Vayli — built with an original C# WPF implementation, zero external dependencies, no payments, and no telemetry.

## Download
Download the latest free Windows release (`NotchDesk-v1.0.0-win.zip`):
https://github.com/palanshujayprakash/notch/releases

Extract the ZIP and run `NotchDesk.exe` — no installer or administrator rights required.

## Free & Privacy Guarantees
- **100% free**: No subscription, trial, paid tier, license key, in-app purchase, ads, or paywall.
- **No telemetry**: Usage data never leaves your PC.
- **Local storage**: Settings, notes, clipboard history, calendar events, shortcuts, file shelf references, and screen time are stored locally in `%APPDATA%\NotchDesk\data.json` (and clipboard thumbnails in `%APPDATA%\NotchDesk\clipboard_images\`).
- **Encrypted optional secrets**: Optional analytics/revenue connector API tokens are encrypted at rest with Windows DPAPI (`ProtectedData`, current-user scope) and never written in plaintext or logged.
- **Network features off by default**: Weather, online currency rates, `.ics` calendar sync, website analytics/revenue connectors, AI folder scanning, and LAN phone-to-PC transfer remain disabled until you explicitly enable and trigger them.

## Build & Run
Uses the built-in .NET Framework C# compiler (`csc.exe`) — no Node/npm, Python, or `dotnet` SDK download required.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\build\NotchDesk.exe
```

`build.ps1` compiles `build\NotchDesk.exe` and `build\NotchDesk.Tests.exe`, executes all unit tests, and runs a headless WPF UI smoke test (`NotchDesk.exe --smoke-test`) across all 17 modules.

## Implemented Features (All 17)
1. **Home Dashboard** — Quick view of system status, weather, focus timer, recent clipboard item, notes, and media controls.
2. **Clipboard History** — Searchable copied text, links, and images with pinning, delete/clear, and sensitive-data filtering (skips `ExcludeClipboardContentFromMonitorProcessing` / `CanIncludeInClipboardHistory=0` plus API keys, JWTs, private keys, and password-like strings).
3. **Notes & Checklists** — Quick notes and checklists with automatic local save.
4. **Links & Search** — Saved shortcuts plus web search (opens your default browser to DuckDuckGo, Google, Bing, or Brave).
5. **Weather** — Current conditions and 4-day forecast via Open-Meteo (free, no key) with °C/°F toggle. *Internet disclosure: off by default until enabled and refreshed.*
6. **Unit Converter** — Length, weight, temperature, data (SI & binary), volume, speed, time, and currency. *Internet disclosure: currency rates use Frankfurter API (free, no key) and stay unloaded until enabled and refreshed.*
7. **File Tools** —
   - Drag-and-drop **File Shelf** to park/open/reveal local files.
   - Local **Image Converter / Resizer** (PNG, JPEG, BMP, GIF, TIFF; optional width/height with aspect ratio preservation).
   - Optional **LAN Phone-to-PC Transfer** (`TcpListener`, no admin rights needed). Off by default, 6-digit PIN protected, sanitizes filenames against path traversal, caps uploads at 50 MB, and never uploads to the cloud.
8. **Timers & Focus** — Countdown, stopwatch, Pomodoro (custom focus/short/long breaks + optional auto-transition), tray notification, and optional chime.
9. **Calendar** — Local events & reminders with notifications, plus optional `.ics` URL subscription (*off by default*).
10. **Clock** — Local time (12h/24h toggle) and selectable world clocks using Windows time zones.
11. **Screen Time** — Local per-app foreground usage tracking with optional daily limits and one-click reset.
12. **System Status** — CPU (`GetSystemTimes`), memory (`GlobalMemoryStatusEx`), system drive disk space, Wi-Fi (`netsh wlan` with graceful Ethernet fallback), battery (graceful AC/desktop handling), and master volume/mute (CoreAudio COM).
13. **Message Banner** — Custom short status message (or presets) displayed in the collapsed top notch pill.
14. **AI Coding Usage** — Optional local-only folder scanner (`~/.claude`, `~/.codex`, `~/.gemini`, `~/.cursor`) reporting local log/data counts and sizes. Never asks for API keys or transmits data.
15. **Website Analytics & Revenue** — Optional connectors for Plausible, DataFast, Stripe, and Gumroad. Disabled by default; tokens DPAPI-encrypted; honest empty states until configured.
16. **Music Controls** — Hardware media keys (Play/Pause, Previous, Next, Mute) plus optional Win10+ SMTC track title/artist display.
17. **Visual Extras** — Toggleable edge lighting glow, animated companion indicator, Dark/Light/System themes, monitor selector, always-on-top pin, auto-collapse, and per-module enable/disable toggles.

## Windows Compatibility (Verified vs. Caveats)
| Windows Version | Status | Notes |
|---|---|---|
| **Windows 11** | Verified on build host (`NT 10.0.26300.0`, .NET 4.8.1) | Full support including optional SMTC media metadata and System Dark/Light theme detection. |
| **Windows 10** | Compatible (.NET Framework 4.5–4.8) | Full support including optional SMTC media metadata and System Dark/Light theme detection. Not directly tested on a Win10 machine in this session. |
| **Windows 8 / 8.1** | API-compatible (.NET Framework 4.5+) | Core notch, system stats, CoreAudio volume, clipboard, timers, file tools, and LAN transfer use Win7+ APIs. Track title/artist metadata (SMTC) requires Windows 10+; playback buttons still work. Not directly tested on Win8.x. |
| **Windows 7 SP1** | API-compatible (.NET Framework 4.5+) | Core features supported. Requires .NET Framework 4.5+ installed. SMTC metadata requires Win10+; automatic System Dark/Light theme key does not exist (defaults to Dark, manual toggle works); HTTPS endpoints require TLS 1.2 OS updates (`KB3140245` / EasyFix). Not directly tested on Win7. |

## Known Limitations
- Built with C# 5 / .NET Framework 4.x `csc.exe`, so optional SMTC media metadata uses an async PowerShell WinRT bridge (title/artist/status; album artwork thumbnail extraction is not yet implemented in the bridge).
- LAN transfer uses plain HTTP on your local network protected by a random 6-digit PIN; use only on trusted home/office Wi-Fi.
- Clipboard search and note editing use simple inline controls; we avoid rebuilding the whole view while typing in notes, and keep clipboard search snappy.
- Auto-start with Windows and global keyboard shortcuts are not included yet to keep the app minimal and avoid unsolicited registry writes.
