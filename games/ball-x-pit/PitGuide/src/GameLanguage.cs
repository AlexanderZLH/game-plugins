using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace PitGuide;

// Read the game's locale on demand. The SteamOS and Proton locales can be
// unrelated to the language selected inside the game.
internal static class GameLanguage
{
    static bool lastIconsOnly;
    static readonly char[] Separators = { ' ', '(', '（', '[', '/', '.' };

    // True selects icons. Unrecognised names and temporary settings such as
    // "Auto" have no vote, so that the code or actual UI can decide instead.
    internal static bool? Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var key = value.Trim().ToLowerInvariant().Replace('-', ' ').Replace('_', ' ');
        if (key.StartsWith("simplified chinese", StringComparison.Ordinal) ||
            key.StartsWith("traditional chinese", StringComparison.Ordinal)) return false;
        int end = key.IndexOfAny(Separators);
        if (end >= 0) key = key[..end];
        return key switch
        {
            "zh" or "zho" or "chi" or "cmn" or "chs" or "cht" or "zhcn" or "zhtw" or
            "cn" or "tw" or "zhs" or "zht" or "hans" or "hant" or
            "zhhans" or "zhhant" or "schinese" or "tchinese" or "chinese" or
            "chinesesimplified" or "chinesetraditional" or "simplifiedchinese" or "traditionalchinese" or
            "中文" or "简体中文" or "繁体中文" or "簡體中文" or "繁體中文" or
            "简体" or "簡體" or "繁体" or "繁體" or "汉语" or "漢語" => false,

            "en" or "eng" or "enus" or "engb" or "english" or "英文" or "英语" or "英語" or
            "ja" or "jp" or "jpn" or "japanese" or "日本語" or "日语" or "日語" or
            "ko" or "kr" or "kor" or "korean" or "koreana" or "한국어" or "韩语" or "韓語" or
            "fr" or "french" or "français" or "de" or "german" or "deutsch" or
            "es" or "spanish" or "español" or "latam" or "it" or "italian" or "italiano" or
            "pt" or "portuguese" or "português" or "brazilian" or "ru" or "russian" or "русский" or
            "pl" or "polish" or "polski" or "th" or "thai" or "ไทย" or "ภาษาไทย" or
            "tr" or "turkish" or "türkçe" or "uk" or "ukrainian" or "українська" => true,
            _ => null
        };
    }

    // Some IL2CPP versions expose the backing fields as properties. Read the
    // name first because several regional variants may share a language code.
    static readonly string[] Members = {
        "CurrentLanguage", "mCurrentLanguage", "m_CurrentLanguage",
        "CurrentLanguageCode", "mCurrentLanguageCode", "m_CurrentLanguageCode"
    };

    // Cache member lookups, never a locale value. Do this at first use when the
    // game's interop assemblies are already loaded.
    static IEnumerable<MemberInfo> FindSettings()
    {
        const string typeName = "I2.Loc.LocalizationManager";
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var localize = typeof(I2.Loc.Localize).Assembly;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Prepend(localize).Distinct())
        {
            Type manager;
            try { manager = assembly.GetType(typeName); }
            catch { continue; }
            if (manager == null) continue;
            foreach (var name in Members)
            {
                MemberInfo member;
                try { member = (MemberInfo)manager.GetProperty(name, flags) ?? manager.GetField(name, flags); }
                catch { continue; }
                if (member != null) yield return member;
            }
            yield break;
        }
    }

    static MemberInfo[] settings;
    static bool? Setting()
    {
        foreach (var member in settings ??= FindSettings().ToArray())
        {
            try
            {
                var value = member is PropertyInfo p ? p.GetValue(null) : ((FieldInfo)member).GetValue(null);
                if (Parse(value?.ToString()) is bool mode) return mode;
            }
            catch { /* Try the next member if this accessor was stripped. */ }
        }
        return null;
    }

    static readonly Regex Tags = new("<[^>]*>");
    static readonly Regex Badges = new(@"\b(?:lvl?|dlc|xp|hp|dps)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static bool? Label(TextMeshProUGUI label)
    {
        if (!GameFonts.Original(label) || !label.gameObject.activeInHierarchy) return null;
        string text = label.text;
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = Badges.Replace(Tags.Replace(text, " "), " ");
        int han = 0, kana = 0, otherAsian = 0, letters = 0, words = 0;
        bool inWord = false;
        foreach (char c in text)
        {
            if (!char.IsLetter(c)) { inWord = false; continue; }
            if (c is >= '\u3400' and <= '\u9fff' or >= '\uf900' and <= '\ufaff') han++;
            else if (c is >= '\u3041' and <= '\u30fa' or >= '\uff66' and <= '\uff9d') kana++;
            else if (c is >= '\uac00' and <= '\ud7a3' or >= '\u0e01' and <= '\u0e5b') otherAsian++;
            else
            {
                letters++;
                if (!inWord) words++;
            }
            inWord = true;
        }
        // Japanese descriptions often combine kanji and kana. A lone title,
        // button prompt or level number is weak evidence for Latin locales.
        if ((kana > 0 && kana + han >= 2) || otherAsian >= 2) return true;
        if (han >= 2) return false;
        if (han == 0 && letters > 0 && words == 1 && Lexicon.Identify(text.Trim(), null) != null) return true;
        if (han == 0 && letters >= 6 && words >= 2 && text.Trim().Any(char.IsWhiteSpace)) return true;
        return null;
    }

    static bool? Interface(TextMeshProUGUI source, Component scope)
    {
        if (Label(source) is bool mode) return mode;
        if (scope == null) return null;
        bool? candidate = null;
        foreach (var label in scope.GetComponentsInChildren<TextMeshProUGUI>(false).AsEnumerable())
        {
            if (label == source || Label(label) is not bool next) continue;
            if (candidate.HasValue && candidate != next) return null;
            candidate = next;
        }
        return candidate;
    }

    static string lastSource;
    internal static bool IconsOnly(TextMeshProUGUI source, Component scope)
    {
        bool? mode = null;
        try { mode = Setting(); }
        catch { /* The I2 manager may be absent in another build. */ }
        string detector = mode.HasValue ? "I2" : "game UI";
        if (!mode.HasValue)
        {
            try { mode = Interface(source, scope); }
            catch { /* A panel may be destroyed during a language change. */ }
        }
        if (mode.HasValue && lastSource != detector)
        {
            lastSource = detector;
            Plugin.LogSink?.LogInfo("Game language source = " + detector);
        }
        return lastIconsOnly = mode ?? lastIconsOnly;
    }
}
