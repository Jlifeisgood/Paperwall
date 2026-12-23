Paperwall — live wallpaper for Windows 11 24H2+ (x64).

Download `Paperwall-Setup-*.exe` (installer) or `Paperwall-*-win64.zip` (portable: unzip and run `Paperwall.exe`). Nothing else to install (.NET is bundled). A tray icon appears.

**New: motion and sound**
- The installer is one animated screen: choose, press, watch it fill, launch. Seven languages, Uzbek included. It works from the keyboard too; with a high-contrast theme the ordinary wizard is shown.
- The wallpaper opens from the play button out of your ordinary Windows wallpaper, greets you once after installing, sends a wave from the button you press, slides the title and cover when the track changes, rolls the clock digits, and grows quieter on pause. On exit it closes back into the button instead of vanishing.
- Short quiet sounds for your own clicks. Turn them off in the tray menu → Sounds.

**Security: please update from 0.4.0**
- In 0.4.0 and earlier any program running on your PC could send the wallpaper a file path to open, a network path included. Now the two parts of Paperwall talk with a random key on a random port, and the wallpaper opens only its own cover and lyrics files.
- Lyrics, covers and weather from outside are limited in size and checked before use.
- The log no longer contains the names of your windows. City coordinates are rounded to about 10 km before the weather request.

**Lighter**
- About a quarter less CPU on average for the wallpaper: 2.0–2.7 % instead of 2.4–3.9 % on a four-core i3-8100T, depending on the mode.

**Fixes**
- Updating over a running copy no longer fails because a file is still in use.

The files are unsigned, so Windows SmartScreen may warn you ("More info" → "Run anyway").
Interface: English, Russian, Uzbek, Turkish, Spanish, German, French (tray menu → Language).

Author: shush.
