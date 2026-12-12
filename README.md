# Paperwall — live wallpaper for Windows 11

![Paperwall — Spotify style](docs/screenshots/spotify.jpg)

**Paperwall** is a lightweight live wallpaper that sits **under your desktop icons** and shows what is playing right now:
a liquid album-cover background rendered on the GPU, neon edges that breathe with the bass, and **synced song lyrics** ([LRCLIB](https://lrclib.net)) in six styles.
It works with any player that reports its track to Windows (Spotify, Yandex Music, browsers, …).

Built as a light replacement for Lively: about 2 % CPU and ~120 MB of RAM while music plays, and the wallpaper fully pauses when a game (or any maximized window) covers the desktop.

> The interface (tray menu, clock, weather words) is localized: English, Russian, Uzbek, Turkish, Spanish, German, French. It follows the system language, or pick one in the tray menu → Language. A Russian README is available: [README.ru.md](README.ru.md).

## Features
- Liquid cover shader, neon edges on the bass, smoke transition between tracks, flash on drops.
- Synced lyrics from LRCLIB with an on-disk cache; words appear on detected vocal onsets; the per-song timing offset adjusts itself.
- Lyric styles: **Spotify (scrolling)**, poster, duotone, word stack, book, chat. **Auto** mode picks a style by the song's tempo, and you can pin a style per artist.
- ⏮ ⏯ ⏭ buttons and a seek bar drawn right on the wallpaper (click and drag).
- Clock, date and weather ([Open-Meteo](https://open-meteo.com)), snow / rain / fog.
- Auto-pause: when the topmost window covers the desktop (a game, a maximized window) the renderer hides and uses almost no CPU.
- During a song, desktop icons and the taskbar can hide when the desktop is empty (move the cursor to the bottom or left edge to bring them back).
- Tray icon: on/off, lyric style, autostart, exit. A watchdog restarts the wallpaper if it crashes.
- Black-and-white covers stay neutral and dark instead of inventing a color.

## Screenshots
Taken in demo mode with an invented track and lyrics (`godot -- --demo --style=<style>`).

| Spotify | Poster | Duotone |
|---|---|---|
| ![spotify](docs/screenshots/spotify.jpg) | ![poster](docs/screenshots/poster.jpg) | ![duo](docs/screenshots/duo.jpg) |

| Word stack | Book | Chat |
|---|---|---|
| ![stack](docs/screenshots/stack.jpg) | ![book](docs/screenshots/book.jpg) | ![chat](docs/screenshots/chat.jpg) |

## Download
Get one of these from [Releases](https://github.com/Jlifeisgood/Paperwall/releases):
- **`Paperwall-Setup-*.exe`** — installer (per-user, no admin rights; optional autostart; clean uninstall).
- **`Paperwall-*-win64.zip`** — portable: unzip and run `Paperwall.exe`.

Nothing else to install (.NET is bundled). The files are unsigned, so Windows SmartScreen may warn you: click "More info" → "Run anyway". If the taskbar or icons ever stay hidden after a crash, run `Paperwall.exe --restore-ui`.
## Requirements
- Windows 11 24H2 or newer: tested (build 26300).
- Windows 10 and Windows 11 before 24H2: a classic `WorkerW` embedding path is implemented but **untested on real machines** — please report results in Issues.
- A GPU with Vulkan (rendering under the icons only works with Vulkan).
- To build from source: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and [Godot 4.7 Mono](https://godotengine.org/download/windows/).

## Run from source
```powershell
.\run.ps1 -Godot "C:\path\to\Godot_v4.7.2-stable_mono_win64.exe"
```
Build a release zip: `.\release.ps1 -Godot <Godot ..._console.exe> -Templates <folder with export templates>`. Pushing a `v*` tag builds and publishes a release automatically via GitHub Actions.

## Settings
`%LOCALAPPDATA%\Pepel\settings.json` (example: `settings.example.json`), reloaded on the fly. Log: `%LOCALAPPDATA%\Pepel\журнал.txt`. Old Russian keys from earlier versions are migrated automatically.

| Key | Meaning |
|---|---|
| `style` | lyric style: `auto`, `spotify`, `poster`, `duo`, `stack`, `book`, `chat` |
| `language` | interface language: `auto` (system), `en`, `ru`, `uz`, `tr`, `es`, `de`, `fr` |
| `city`, `latitude`, `longitude` | city name, latitude, longitude for the weather (weather is hidden without them) |
| `lyrics_offset_sec` | initial lyrics offset in seconds (it then adapts per song) |
| `line_size`, `line_position` | size and vertical position of the readable lyric line |
| `clock`, `clock_during_song` | show the clock; keep it visible while a song plays |
| `weather_effects` | snow / rain / fog from the real weather |
| `seek_bar` | seek bar on the wallpaper |
| `hide_ui_during_song` | hide icons and taskbar during a song |
| `eco_cpu_threshold` | system CPU % above which the wallpaper drops to 15 FPS |
| `artist_styles` | per-artist style overrides |
| `song_offsets` | per-song lyrics timing correction in seconds (set from the tray: Lyrics earlier/later) |
## How it works
Two programs talk over UDP on `127.0.0.1:47800`:
- `bridge/` (C#, .NET 8) reads the track from the Windows media controls (SMTC), listens to the audio (WASAPI loopback + FFT), looks up lyrics, detects windows covering the desktop, catches clicks on the wallpaper buttons (a read-only low-level mouse hook; clicks are not intercepted), draws the tray icon, and launches and supervises the renderer.
- `godot/` (Godot 4, Mono) embeds its window as a child of `Progman` under `SHELLDLL_DefView`, renders with Vulkan, and draws the shader (`shaders/liquid.gdshader`) and the lyric styles (`StyleLayers.cs`, `PosterLayer.cs`).

## Limitations
- The wallpaper is drawn on the **primary monitor only** (other monitors keep the normal wallpaper). Layout uses fractions of the screen; tested at 1920×1080 on one monitor.
- The binaries are not code-signed; SmartScreen or an antivirus may complain because of the mouse hook (it only reads click coordinates for the wallpaper buttons).
- Lyrics come from the open LRCLIB database and may be missing for some songs. "Slowed/reverb" versions are not searched.
- Weather comes from Open-Meteo, free for non-commercial use (CC BY 4.0 data).

## Privacy
- No API keys: only open services without registration are used.
- Two kinds of requests leave your PC: the **artist and title** of the current track go to `lrclib.net` (lyrics), and the **coordinates of your chosen city** go to `api.open-meteo.com` (weather). Nothing else is sent anywhere.
- Everything else stays local: settings, log, lyric cache and cover images live in `%LOCALAPPDATA%\Pepel`. The bridge and the renderer talk only over `127.0.0.1`.
- The log contains the titles of tracks you listen to. It is never uploaded and is capped at 0.5 MB.

## Credits
[Godot Engine](https://godotengine.org) (MIT), [NAudio](https://github.com/naudio/NAudio) (MIT), [LRCLIB](https://lrclib.net), [Open-Meteo](https://open-meteo.com).

Author: **shush** ([Jlifeisgood](https://github.com/Jlifeisgood)). License: MIT.