using System;
using UnityEngine;

/// <summary>Persistent language selection; unsupported locales fall back to English.</summary>
public static class DrillLanguage
{
    private const string Key = "Drill.Language";
    private static bool initialized, english;
    public static event Action Changed;
    public static bool IsEnglish { get { Ensure(); return english; } }

    private static void Ensure()
    {
        if (initialized) return;
        initialized = true;
        string selected = PlayerPrefs.GetString(Key, "");
        english = selected == "en" || (selected != "ru" && Application.systemLanguage != SystemLanguage.Russian);
    }

    public static void UsePlatformLocale(string locale)
    {
        Ensure();
        if (PlayerPrefs.HasKey(Key)) return;
        bool next = string.IsNullOrWhiteSpace(locale) || !locale.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
        if (next == english) return;
        english = next;
        Changed?.Invoke();
    }

    public static void SetEnglish(bool value)
    {
        Ensure();
        PlayerPrefs.SetString(Key, value ? "en" : "ru");
        PlayerPrefs.Save();
        if (english == value) return;
        english = value;
        Changed?.Invoke();
    }

    public static string Choose(string ru, string en) => IsEnglish ? en : ru;
}
