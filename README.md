# Paperwall — live wallpaper for Windows 11

![Paperwall — Clip mode](docs/screenshots/clip.jpg)

**Paperwall** is a lightweight live wallpaper that sits **under your desktop icons** and shows what is playing right now:
a liquid album-cover background rendered on the GPU, soft light along the edges that breathes with the bass, and **synced song lyrics** ([LRCLIB](https://lrclib.net)) in fourteen modes.
It works with any player that reports its track to Windows (Spotify, Yandex Music, browsers, …).

Built as a light replacement for Lively: about 2 % CPU and ~120 MB of RAM while music plays, and the wallpaper fully pauses when a game (or any maximized window) covers the desktop.

> The interface (tray menu, clock, weather words) is localized: English, Russian, Uzbek, Turkish, Spanish, German, French. It follows the system language, or pick one in the tray menu → Language. A Russian README is available: [README.ru.md](README.ru.md). News in Russian: [Telegram channel](https://t.me/paperwall_app).

## Features
- Liquid cover shader, edge glow on the bass, smoke transition between tracks, flash on drops.
- Synced lyrics from LRCLIB with an on-disk cache; when LRCLIB has several synced versions of a song, the timing most of them agree on is used. Words follow the singing pace of the song. If the voice is clearly heard to be off the lyrics, the offset is corrected and remembered for that song; otherwise use the − / + buttons.
- Modes: **clip** (a lyric video made on the fly: every line is set as its own sheet of type, a camera flies between them and lands on the first sung word, the chorus gets its own colours from the cover), **particles** (the cover made of 40 000 grains with depth), **horizon** (a land made of the last seconds of sound), scrolling lines, neon sign, karaoke, vinyl, spectrum ring, terminal, poster, duotone, flight (words from the depth), book, chat. **Auto** deals them like a shuffled deck: a new one for every song and again about once a minute, none repeats until all have been shown (modes that do not suit the tempo are skipped). Without lyrics you get the vinyl or the spectrum ring. You can pin a mode, also per artist.
- A player panel right on the wallpaper: cover, ⏮ ⏯ ⏭, seek bar (click and drag), lyrics timing − / +, next mode.
- Clock, date and weather ([Open-Meteo](https://open-meteo.com)), snow / rain / fog.
- Auto-pause: when the topmost window covers the desktop (a game, a maximized window) the renderer hides and uses almost no CPU.
- During a song, desktop icons and the taskbar can hide when the desktop is empty (move the cursor to the bottom or left edge to bring them back).
- Tray icon: on/off, lyric style, autostart, exit. A watchdog restarts the wallpaper if it crashes.
- Motion with a purpose: at start the picture opens from the play button out of your ordinary Windows wallpaper and on exit closes back into it, a wave runs from the button you press, the title and cover slide when the track changes, the clock digits roll, a pause makes everything quieter. Each one ends and then costs nothing.
- Short, quiet interface sounds, only in answer to your own click (tray menu → Sounds); play and pause are silent. They are left out of the beat detection.
- Black-and-white covers stay neutral and dark instead of inventing a color.

## Screenshots
Taken in demo mode with an invented track and lyrics (`godot -- --demo --style=<style>`).

| Clip: chorus | Clip: verse | Clip: ring |
|---|---|---|
| ![clip](docs/screenshots/clip.jpg) | ![clip](docs/screenshots/clip2.jpg) | ![clip](docs/screenshots/clip3.jpg) |

| Particles | Horizon |
|---|---|
| ![particles](docs/screenshots/grains.jpg) | ![horizon](docs/screenshots/horizon.jpg) |

| Lines | Neon sign | Karaoke |
|---|---|---|
| ![spotify](docs/screenshots/spotify.jpg) | ![neon](docs/screenshots/neon.jpg) | ![karaoke](docs/screenshots/karaoke.jpg) |

| Vinyl | Pulse | Terminal |
|---|---|---|
| ![vinyl](docs/screenshots/vinyl.jpg) | ![pulse](docs/screenshots/pulse.jpg) | ![terminal](docs/screenshots/terminal.jpg) |

| Poster | Duotone | Flight |
|---|---|---|
| ![poster](docs/screenshots/poster.jpg) | ![duo](docs/screenshots/duo.jpg) | ![stack](docs/screenshots/stack.jpg) |

| Book | Chat | No music |
|---|---|---|
| ![book](docs/screenshots/book.jpg) | ![chat](docs/screenshots/chat.jpg) | ![clock](docs/screenshots/clock.jpg) |

## Download
Get one of these from [Releases](https://github.com/Jlifeisgood/Paperwall/releases):
- **`Paperwall-Setup-*.exe`** — animated installer in seven languages (per-user, no admin rights; optional autostart; clean uninstall). `/PLAIN` shows the ordinary wizard, `/VERYSILENT` installs without a window.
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
| `style` | lyric style: `auto`, `spotify`, `poster`, `duo`, `stack`, `book`, `chat`, `neon`, `karaoke`, `vinyl`, `terminal`, `pulse` |
| `mode_change_sec` | in `auto`: change the mode during a song after this many seconds (default 60, 0 = only between songs) |
| `language` | interface language: `auto` (system), `en`, `ru`, `uz`, `tr`, `es`, `de`, `fr` |
| `city`, `latitude`, `longitude` | city name, latitude, longitude for the weather (weather is hidden without them) |
| `lyrics_offset_sec` | lyrics offset in seconds for all songs (default 0; positive = lyrics earlier) |
| `line_size`, `line_position` | size and vertical position of the readable lyric line |
| `clock`, `clock_during_song` | show the clock; keep it visible while a song plays |
| `weather_effects` | snow / rain / fog from the real weather |
| `seek_bar` | seek bar on the wallpaper |
| `sounds`, `sound_volume` | interface sounds on/off (default `true`) and their volume from 0 to 1 (default 0.6) |
| `hide_ui_during_song` | hide icons and taskbar during a song |
| `eco_cpu_threshold` | system CPU % above which the wallpaper drops to 15 FPS |
| `artist_styles` | per-artist style overrides |
| `song_offsets` | per-song lyrics timing correction in seconds (set by the − / + buttons on the wallpaper or from the tray) |
| `debug_log` | `true` also writes the names of the windows that pause the wallpaper to the log (default `false`) |
## How it works
Two programs talk over UDP on `127.0.0.1` (a free port and a random key, new on every start; packets without the key are ignored):
- `bridge/` (C#, .NET 8) reads the track from the Windows media controls (SMTC), listens to the audio (WASAPI loopback + FFT), looks up lyrics, detects windows covering the desktop, catches clicks on the wallpaper buttons (a read-only low-level mouse hook; clicks are not intercepted), draws the tray icon, and launches and supervises the renderer.
- `godot/` (Godot 4, Mono) embeds its window as a child of `Progman` under `SHELLDLL_DefView`, renders with Vulkan, and draws the shader (`shaders/liquid.gdshader`) the player panel (`DockLayer.cs`) and the modes (`StyleLayers.cs`, `PosterLayer.cs`, `NewStyles.cs`; rotation in `Modes.cs`).

- `tools/` makes the sounds and the installer pictures from code (Python with NumPy and Pillow): there are no third-party media files in the project.

## Limitations
- The wallpaper is drawn on the **primary monitor only** (other monitors keep the normal wallpaper). Layout uses fractions of the screen; tested at 1920×1080 on one monitor.
- The binaries are not code-signed; SmartScreen or an antivirus may complain because of the mouse hook (it only reads click coordinates for the wallpaper buttons).
- Lyrics timing is only as good as the LRCLIB file; automatic correction needs a clearly audible voice and rarely triggers on songs with a dense beat.
- Lyrics come from the open LRCLIB database and may be missing for some songs. "Slowed/reverb" versions are not searched.
- Weather comes from Open-Meteo, free for non-commercial use (CC BY 4.0 data).

## Privacy
- No API keys: only open services without registration are used.
- Two kinds of requests leave your PC: the **artist and title** of the current track go to `lrclib.net` (lyrics), and the **coordinates of your chosen city** (rounded to 0.1°, about 10 km) go to `api.open-meteo.com` (weather). Nothing else is sent anywhere.
- Everything else stays local: settings, log, lyric cache and cover images live in `%LOCALAPPDATA%\Pepel`. The bridge and the renderer talk only over `127.0.0.1`.
- The sound of the PC is analysed in memory for the visuals and lyrics timing. It is never sent anywhere. It is not saved either, with one exception: if you add the optional word-timing pack yourself, the song being played is kept in `%LOCALAPPDATA%\Pepel\align-tmp` while its words are being timed and is deleted right after.
- The log contains the titles of tracks you listen to. It is never uploaded and is capped at 0.5 MB.

## Credits
[Godot Engine](https://godotengine.org) (MIT), [NAudio](https://github.com/naudio/NAudio) (MIT), [LRCLIB](https://lrclib.net), [Open-Meteo](https://open-meteo.com).

Author: **shush** ([Jlifeisgood](https://github.com/Jlifeisgood)). License: MIT.