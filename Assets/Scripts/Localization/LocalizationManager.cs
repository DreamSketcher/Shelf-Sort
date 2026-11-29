using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace CozyShelf.Localization
{
    /// <summary>
    /// Two-language localization (RU/EN, ТЗ: «Двуязычный (RU/EN переключатель)»).
    /// Tables live in Resources/Localization/ru.json and en.json as flat
    /// key→string maps.
    /// </summary>
    public static class Loc
    {
        private static Dictionary<string, string> _table;
        private static string _lang;

        public static event Action LanguageChanged;

        public static string Lang
        {
            get
            {
                if (string.IsNullOrEmpty(_lang)) Apply(Save.SaveSystem.Data.lang);
                return _lang;
            }
        }

        public static void SetLanguage(string lang)
        {
            if (lang != "ru" && lang != "en") lang = "ru";
            if (Lang == lang && _table != null) return;
            Save.SaveSystem.Data.lang = lang;
            Save.SaveSystem.Save();
            Apply(lang);
            LanguageChanged?.Invoke();
        }

        private static void Apply(string lang)
        {
            _lang = lang;
            _table = new Dictionary<string, string>();
            TextAsset asset = Resources.Load<TextAsset>("Localization/" + lang);
            if (asset != null) ParseFlatJson(asset.text, _table);
        }

        public static string T(string key)
        {
            if (_table == null) Apply(Save.SaveSystem.Data.lang);
            if (_table != null && _table.TryGetValue(key, out string value)) return value;
            return key;
        }

        /// <summary>Format with {0} style placeholders.</summary>
        public static string TF(string key, params object[] args)
        {
            string raw = T(key);
            try { return string.Format(raw, args); }
            catch { return raw; }
        }

        private static readonly Regex PairRegex = new Regex(
            "\"((?:\\\\.|[^\"\\\\])*)\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"",
            RegexOptions.Compiled);

        private static void ParseFlatJson(string json, Dictionary<string, string> target)
        {
            foreach (Match m in PairRegex.Matches(json))
            {
                string k = Unescape(m.Groups[1].Value);
                string v = Unescape(m.Groups[2].Value);
                target[k] = v;
            }
        }

        private static string Unescape(string s)
        {
            return s.Replace("\\n", "\n").Replace("\\t", "\t")
                    .Replace("\\\"", "\"").Replace("\\\\", "\\");
        }
    }

    /// <summary>Binds a UnityEngine.UI.Text to a localization key.</summary>
    public sealed class LocalizedText : MonoBehaviour
    {
        public string key;
        private Text _text;

        private void Awake()
        {
            _text = GetComponent<Text>();
        }

        private void OnEnable()
        {
            Apply();
            Loc.LanguageChanged += Apply;
        }

        private void OnDisable()
        {
            Loc.LanguageChanged -= Apply;
        }

        private void Apply()
        {
            if (_text == null) _text = GetComponent<Text>();
            if (_text != null && !string.IsNullOrEmpty(key)) _text.text = Loc.T(key);
        }

        public void SetKey(string newKey)
        {
            key = newKey;
            Apply();
        }
    }
}
