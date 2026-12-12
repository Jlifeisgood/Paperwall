using System.Globalization;

// Interface language: settings "language" = auto | en | ru | uz | tr | es | de | fr
static class Loc
{
    public static readonly (string code, string native)[] Languages = { ("en", "English"), ("ru", "Русский"), ("uz", "Oʻzbekcha"), ("tr", "Türkçe"), ("es", "Español"), ("de", "Deutsch"), ("fr", "Français") };
    static readonly string[] Keys = { "tip", "wall_on", "style", "artist_style", "artist_style_for", "artist_reset", "hide_ui", "autostart", "open_log", "exit", "language", "language_auto",
        "s_auto", "s_spotify", "s_poster", "s_duo", "s_stack", "s_book", "s_chat", "nudge_early", "nudge_late" };
    static readonly Dictionary<string, string[]> T = new()
    {
        ["en"] = new[] { "Paperwall — live wallpaper", "Wallpaper on", "Lyric style", "Style for this artist", "Style for artist: {0}", "Reset (choose automatically)", "Hide icons and taskbar during a song", "Start with Windows", "Open log folder", "Exit", "Language", "Auto (system)",
            "Auto (by song tempo)", "Spotify-like (scrolling lines)", "Poster (word + emoji)", "Duotone (word on a color)", "Word stack", "Book (highlighter)", "Chat (bubbles)", "Lyrics earlier (-0.25 s)", "Lyrics later (+0.25 s)" },
        ["ru"] = new[] { "Paperwall — живые обои", "Обои включены", "Стиль текста", "Стиль для этого исполнителя", "Стиль для исполнителя: {0}", "Сбросить (выбирать автоматически)", "Прятать значки и панель во время песни", "Запускать при входе в Windows", "Открыть папку с журналом", "Выход", "Язык", "Авто (как в системе)",
            "Авто (по темпу песни)", "Как в Spotify (прокрутка строк)", "Постер (слово + эмодзи)", "Дуотон (слово на цветном фоне)", "Стопка слов", "Книга (маркер по словам)", "Чат (пузыри)", "Текст раньше (−0,25 с)", "Текст позже (+0,25 с)" },
        ["uz"] = new[] { "Paperwall — jonli fon rasmi", "Fon rasmi yoqilgan", "Matn uslubi", "Shu ijrochi uchun uslub", "Ijrochi uchun uslub: {0}", "Tiklash (avtomatik tanlash)", "Qo‘shiq paytida belgilar va panelni yashirish", "Windows bilan birga ishga tushirish", "Jurnal papkasini ochish", "Chiqish", "Til", "Avto (tizim tili)",
            "Avto (qo‘shiq tempiga qarab)", "Spotify kabi (aylanuvchi qatorlar)", "Plakat (so‘z + emoji)", "Duoton (rangli fonda so‘z)", "So‘zlar to‘plami", "Kitob (marker)", "Chat (pufakchalar)", "Matn oldinroq (−0,25 s)", "Matn keyinroq (+0,25 s)" },
        ["tr"] = new[] { "Paperwall — canlı duvar kağıdı", "Duvar kağıdı açık", "Söz stili", "Bu sanatçı için stil", "Sanatçı için stil: {0}", "Sıfırla (otomatik seç)", "Şarkı sırasında simgeleri ve görev çubuğunu gizle", "Windows ile başlat", "Günlük klasörünü aç", "Çıkış", "Dil", "Otomatik (sistem)",
            "Otomatik (şarkı temposuna göre)", "Spotify tarzı (kayan satırlar)", "Poster (kelime + emoji)", "Duoton (renkli zeminde kelime)", "Kelime yığını", "Kitap (fosforlu kalem)", "Sohbet (balonlar)", "Söz daha erken (−0,25 sn)", "Söz daha geç (+0,25 sn)" },
        ["es"] = new[] { "Paperwall — fondo animado", "Fondo activado", "Estilo de letra", "Estilo para este artista", "Estilo para el artista: {0}", "Restablecer (elegir automáticamente)", "Ocultar iconos y barra de tareas durante la canción", "Iniciar con Windows", "Abrir carpeta del registro", "Salir", "Idioma", "Automático (sistema)",
            "Automático (según el tempo)", "Estilo Spotify (líneas desplazables)", "Póster (palabra + emoji)", "Duotono (palabra sobre color)", "Pila de palabras", "Libro (marcador)", "Chat (burbujas)", "Letra antes (−0,25 s)", "Letra después (+0,25 s)" },
        ["de"] = new[] { "Paperwall — Live-Hintergrund", "Hintergrund an", "Textstil", "Stil für diesen Künstler", "Stil für Künstler: {0}", "Zurücksetzen (automatisch wählen)", "Symbole und Taskleiste während des Songs ausblenden", "Mit Windows starten", "Protokollordner öffnen", "Beenden", "Sprache", "Automatisch (System)",
            "Automatisch (nach Tempo)", "Wie Spotify (scrollende Zeilen)", "Poster (Wort + Emoji)", "Duoton (Wort auf Farbfläche)", "Wortstapel", "Buch (Textmarker)", "Chat (Sprechblasen)", "Text früher (−0,25 s)", "Text später (+0,25 s)" },
        ["fr"] = new[] { "Paperwall — fond d’écran animé", "Fond d’écran activé", "Style des paroles", "Style pour cet artiste", "Style pour l’artiste : {0}", "Réinitialiser (choix automatique)", "Masquer icônes et barre des tâches pendant la chanson", "Démarrer avec Windows", "Ouvrir le dossier du journal", "Quitter", "Langue", "Auto (système)",
            "Auto (selon le tempo)", "Style Spotify (lignes défilantes)", "Affiche (mot + emoji)", "Duotone (mot sur fond de couleur)", "Pile de mots", "Livre (surligneur)", "Chat (bulles)", "Paroles plus tôt (−0,25 s)", "Paroles plus tard (+0,25 s)" },
    };
    public static string Current { get { var l = Cfg.Load()["language"]?.GetValue<string>() ?? "auto"; if (l == "auto" || !T.ContainsKey(l)) { l = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; if (!T.ContainsKey(l)) l = "en"; } return l; } }
    public static string Tr(string key) { var a = T[Current]; var i = Array.IndexOf(Keys, key); return i >= 0 && i < a.Length ? a[i] : key; }
}

