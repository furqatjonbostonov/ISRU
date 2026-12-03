using System;
using MarsOutpost.Core;

namespace MarsOutpost.Data
{
    public static class LocalizationMgr
    {
        public static Language Current { get; private set; } = Language.UZ;
        public static event Action OnLanguageChanged;

        public static void SetLanguage(Language lang)
        {
            if (Current == lang) return;
            Current = lang;
            OnLanguageChanged?.Invoke();
        }

        public static void ToggleLanguage()
        {
            Current = Current == Language.UZ ? Language.EN : Language.UZ;
            OnLanguageChanged?.Invoke();
        }

        public static string Pick(string uz, string en)
        {
            return Current == Language.UZ ? uz : en;
        }
    }
}
