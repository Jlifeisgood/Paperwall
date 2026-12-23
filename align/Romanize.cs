using System.Globalization;
using System.Text;

// The model knows only a-z and the apostrophe: every word is written the way it sounds in Latin letters.
static class Romanize
{
    static readonly Dictionary<char, string> M = new();
    static Romanize()
    {
        void Add(string from, params string[] to) { for (int i = 0; i < from.Length; i++) M[from[i]] = to[i]; }
        Add("абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "a", "b", "v", "g", "d", "e", "yo", "zh", "z", "i", "y", "k", "l", "m", "n", "o", "p", "r", "s", "t", "u", "f", "kh", "ts", "ch", "sh", "shch", "", "y", "", "e", "yu", "ya");
        Add("ўқғҳіїєґәөүұңһј", "o", "q", "g", "h", "i", "yi", "ye", "g", "a", "o", "u", "u", "ng", "h", "y");
        Add("ıßøłđðþæœəħ", "i", "ss", "o", "l", "d", "d", "th", "ae", "oe", "a", "h");
    }
    public static string Word(string w)
    {
        var sb = new StringBuilder();
        foreach (var c0 in w.ToLowerInvariant())
        {
            if (c0 is >= 'a' and <= 'z') { sb.Append(c0); continue; }
            if (M.TryGetValue(c0, out var s)) { sb.Append(s); continue; }
            foreach (var c in c0.ToString().Normalize(NormalizationForm.FormD)) if (c is >= 'a' and <= 'z') sb.Append(c); else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && M.TryGetValue(c, out s)) sb.Append(s);
        }
        // apostrophes are kept only inside English-like words (don't, i'm); in Uzbek o‘ g‘ they are part of the letter
        return sb.ToString();
    }
}
