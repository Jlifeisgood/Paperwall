using Godot;

// Interface language for the clock block (days, months, weather words). Setting "language": auto | en | ru | uz | tr | es | de | fr
public static class Loc
{
    public static readonly string[] Codes = { "en", "ru", "uz", "tr", "es", "de", "fr" };
    public static string Resolve(string s) { if (s == "auto" || System.Array.IndexOf(Codes, s) < 0) { s = OS.GetLocaleLanguage(); if (System.Array.IndexOf(Codes, s) < 0) s = "en"; } return s; }

    // weekdays start on Sunday (Godot: 0 = Sunday)
    static readonly System.Collections.Generic.Dictionary<string, (string[] days, string[] months, string[] wx, string fmt)> D = new()
    {
        ["en"] = (new[] { "SUNDAY", "MONDAY", "TUESDAY", "WEDNESDAY", "THURSDAY", "FRIDAY", "SATURDAY" }, new[] { "JANUARY", "FEBRUARY", "MARCH", "APRIL", "MAY", "JUNE", "JULY", "AUGUST", "SEPTEMBER", "OCTOBER", "NOVEMBER", "DECEMBER" },
            new[] { "CLEAR", "MOSTLY CLEAR", "PARTLY CLOUDY", "OVERCAST", "FOG", "DRIZZLE", "RAIN", "SNOW", "SHOWERS", "SNOW SHOWERS", "THUNDERSTORM" }, "{m} {d}"),
        ["ru"] = (new[] { "ВОСКРЕСЕНЬЕ", "ПОНЕДЕЛЬНИК", "ВТОРНИК", "СРЕДА", "ЧЕТВЕРГ", "ПЯТНИЦА", "СУББОТА" }, new[] { "ЯНВАРЯ", "ФЕВРАЛЯ", "МАРТА", "АПРЕЛЯ", "МАЯ", "ИЮНЯ", "ИЮЛЯ", "АВГУСТА", "СЕНТЯБРЯ", "ОКТЯБРЯ", "НОЯБРЯ", "ДЕКАБРЯ" },
            new[] { "ЯСНО", "МАЛООБЛАЧНО", "ПЕРЕМЕННАЯ ОБЛАЧНОСТЬ", "ПАСМУРНО", "ТУМАН", "МОРОСЬ", "ДОЖДЬ", "СНЕГ", "ЛИВЕНЬ", "СНЕГОПАД", "ГРОЗА" }, "{d} {m}"),
        ["uz"] = (new[] { "YAKSHANBA", "DUSHANBA", "SESHANBA", "CHORSHANBA", "PAYSHANBA", "JUMA", "SHANBA" }, new[] { "YANVAR", "FEVRAL", "MART", "APREL", "MAY", "IYUN", "IYUL", "AVGUST", "SENTABR", "OKTABR", "NOYABR", "DEKABR" },
            new[] { "OCHIQ", "ASOSAN OCHIQ", "QISMAN BULUTLI", "BULUTLI", "TUMAN", "MAYDA YOMG‘IR", "YOMG‘IR", "QOR", "SEL", "QOR YOG‘ISHI", "MOMAQALDIROQ" }, "{d}-{m}"),
        ["tr"] = (new[] { "PAZAR", "PAZARTESİ", "SALI", "ÇARŞAMBA", "PERŞEMBE", "CUMA", "CUMARTESİ" }, new[] { "OCAK", "ŞUBAT", "MART", "NİSAN", "MAYIS", "HAZİRAN", "TEMMUZ", "AĞUSTOS", "EYLÜL", "EKİM", "KASIM", "ARALIK" },
            new[] { "AÇIK", "ÇOĞUNLUKLA AÇIK", "PARÇALI BULUTLU", "KAPALI", "SİS", "ÇİSE", "YAĞMUR", "KAR", "SAĞANAK", "KAR SAĞANAĞI", "GÖK GÜRÜLTÜLÜ FIRTINA" }, "{d} {m}"),
        ["es"] = (new[] { "DOMINGO", "LUNES", "MARTES", "MIÉRCOLES", "JUEVES", "VIERNES", "SÁBADO" }, new[] { "ENERO", "FEBRERO", "MARZO", "ABRIL", "MAYO", "JUNIO", "JULIO", "AGOSTO", "SEPTIEMBRE", "OCTUBRE", "NOVIEMBRE", "DICIEMBRE" },
            new[] { "DESPEJADO", "CASI DESPEJADO", "PARCIALMENTE NUBLADO", "NUBLADO", "NIEBLA", "LLOVIZNA", "LLUVIA", "NIEVE", "CHUBASCOS", "NEVADAS", "TORMENTA" }, "{d} DE {m}"),
        ["de"] = (new[] { "SONNTAG", "MONTAG", "DIENSTAG", "MITTWOCH", "DONNERSTAG", "FREITAG", "SAMSTAG" }, new[] { "JANUAR", "FEBRUAR", "MÄRZ", "APRIL", "MAI", "JUNI", "JULI", "AUGUST", "SEPTEMBER", "OKTOBER", "NOVEMBER", "DEZEMBER" },
            new[] { "KLAR", "ÜBERWIEGEND KLAR", "TEILWEISE BEWÖLKT", "BEDECKT", "NEBEL", "NIESELREGEN", "REGEN", "SCHNEE", "SCHAUER", "SCHNEESCHAUER", "GEWITTER" }, "{d}. {m}"),
        ["fr"] = (new[] { "DIMANCHE", "LUNDI", "MARDI", "MERCREDI", "JEUDI", "VENDREDI", "SAMEDI" }, new[] { "JANVIER", "FÉVRIER", "MARS", "AVRIL", "MAI", "JUIN", "JUILLET", "AOÛT", "SEPTEMBRE", "OCTOBRE", "NOVEMBRE", "DÉCEMBRE" },
            new[] { "DÉGAGÉ", "PLUTÔT DÉGAGÉ", "PARTIELLEMENT NUAGEUX", "COUVERT", "BROUILLARD", "BRUINE", "PLUIE", "NEIGE", "AVERSES", "AVERSES DE NEIGE", "ORAGE" }, "{d} {m}"),
    };
    // mode names and the few words on the dock
    static readonly string[] ModeIds = { "spotify", "poster", "duo", "stack", "book", "chat", "neon", "karaoke", "vinyl", "terminal", "pulse", "grains", "horizon", "clip" };
    static readonly System.Collections.Generic.Dictionary<string, (string[] modes, string[] words)> M = new()
    {
        ["en"] = (new[] { "Lines", "Poster", "Duotone", "Flight", "Book", "Chat", "Neon", "Karaoke", "Vinyl", "Terminal", "Pulse", "Particles", "Horizon", "Clip" }, new[] { "lyrics", "Lyrics earlier", "Lyrics later" }),
        ["ru"] = (new[] { "Строки", "Постер", "Дуотон", "Полёт", "Книга", "Чат", "Неон", "Караоке", "Винил", "Терминал", "Пульс", "Частицы", "Горизонт", "Клип" }, new[] { "текст", "Текст раньше", "Текст позже" }),
        ["uz"] = (new[] { "Qatorlar", "Plakat", "Duoton", "Parvoz", "Kitob", "Chat", "Neon", "Karaoke", "Vinil", "Terminal", "Puls", "Zarralar", "Ufq", "Klip" }, new[] { "matn", "Matn oldinroq", "Matn keyinroq" }),
        ["tr"] = (new[] { "Satırlar", "Poster", "Duoton", "Uçuş", "Kitap", "Sohbet", "Neon", "Karaoke", "Plak", "Terminal", "Nabız", "Parçacıklar", "Ufuk", "Klip" }, new[] { "söz", "Söz daha erken", "Söz daha geç" }),
        ["es"] = (new[] { "Líneas", "Póster", "Duotono", "Vuelo", "Libro", "Chat", "Neón", "Karaoke", "Vinilo", "Terminal", "Pulso", "Partículas", "Horizonte", "Clip" }, new[] { "letra", "Letra antes", "Letra después" }),
        ["de"] = (new[] { "Zeilen", "Poster", "Duoton", "Flug", "Buch", "Chat", "Neon", "Karaoke", "Vinyl", "Terminal", "Puls", "Partikel", "Horizont", "Clip" }, new[] { "Text", "Text früher", "Text später" }),
        ["fr"] = (new[] { "Lignes", "Affiche", "Duotone", "Vol", "Livre", "Chat", "Néon", "Karaoké", "Vinyle", "Terminal", "Pouls", "Particules", "Horizon", "Clip" }, new[] { "paroles", "Paroles plus tôt", "Paroles plus tard" }),
    };
    public static string Mode(string l, string id) { int i = System.Array.IndexOf(ModeIds, id); return i < 0 ? id : M[l].modes[i]; }
    public static string Word(string l, int i) => M[l].words[i];
    public static string Day(string l, int wd) => D[l].days[wd];
    public static string Date(string l, int d, int m) => D[l].fmt.Replace("{d}", d.ToString()).Replace("{m}", D[l].months[m - 1]);
    public static string Weather(string l, int code)
    {
        int i = code switch { 0 => 0, 1 => 1, 2 => 2, 3 => 3, 45 or 48 => 4, >= 51 and <= 57 => 5, >= 61 and <= 67 => 6, >= 71 and <= 77 => 7, >= 80 and <= 82 => 8, 85 or 86 => 9, >= 95 => 10, _ => -1 };
        return i < 0 ? "" : D[l].wx[i];
    }
}
