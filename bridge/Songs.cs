using System.Text.RegularExpressions;
using Windows.Media.Control;

// Which player the wallpaper follows, and what counts as a song. Windows reports any page or program that makes a sound as "media": a chat with a voice button,
// a clip on Instagram. Such a page has no artist, and its title is the title of the window: it must not get to the wallpaper, the log or the lyrics search.
static class Songs
{
    static readonly Regex Players = new(@"zunemusic|zunevideo|media\.?player|vlc|foobar|aimp|winamp|musicbee|spotify|yandex\.(desktop\.)?music|яндекс.музык|yandexmusic|itunes|applemusic|tidal|deezer|qobuz|mediamonkey|potplayer|mpc-|mpv|kmplayer|dopamine|vkmusic|soundcloud", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    public static bool Real(string? app, string? artist, string? title) => !string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(title) && Players.IsMatch(app ?? "");
    public static bool Player(string? app) => Players.IsMatch(app ?? "");

    public static volatile GlobalSystemMediaTransportControlsSession? Now;   // what the screen shows and the buttons control
    static bool Plays(GlobalSystemMediaTransportControlsSession s) => s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    // Windows names one session "current", and a page may take that place. A song that plays wins, then a song on pause, the current one first.
    // blank: a music player is there but has not named its song yet
    public static async Task<(GlobalSystemMediaTransportControlsSession? s, GlobalSystemMediaTransportControlsSessionMediaProperties? p, bool blank)> Pick(GlobalSystemMediaTransportControlsSessionManager mgr)
    {
        var cur = mgr.GetCurrentSession(); GlobalSystemMediaTransportControlsSession? rest = null; GlobalSystemMediaTransportControlsSessionMediaProperties? restP = null; bool blank = false;
        if (cur != null)
        {
            var p = await cur.TryGetMediaPropertiesAsync(); bool real = Real(cur.SourceAppUserModelId, p.Artist, p.Title);
            if (real && Plays(cur)) return (cur, p, false); if (real) { rest = cur; restP = p; } else blank = string.IsNullOrWhiteSpace(p.Title);
        }
        foreach (var s in mgr.GetSessions())
        {
            try
            {
                if (cur != null && s.SourceAppUserModelId == cur.SourceAppUserModelId) continue; bool plays = Plays(s); if (!plays && rest != null) continue;
                var p = await s.TryGetMediaPropertiesAsync(); if (!Real(s.SourceAppUserModelId, p.Artist, p.Title)) continue;
                if (plays) return (s, p, false); rest = s; restP = p;
            }
            catch { }   // the player has just been closed
        }
        return (rest, restP, blank);
    }
}

// Length of the song. For the first seconds a player may still report the length of the previous one: a wrong length finds wrong lyrics.
class SongEnd
{
    readonly double old; readonly long changed; public SongEnd(double oldEnd, long changedAt) { old = oldEnd; changed = changedAt; }
    // 0: not known yet
    public double Read(double end, long updatedAt, long now) => end <= 0 ? 0 : old <= 0 || Math.Abs(end - old) > 0.05 ? end : now - changed > 2500 && updatedAt > changed - 1500 ? end : 0;
}
