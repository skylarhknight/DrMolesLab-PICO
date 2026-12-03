using System;
using System.Collections.Generic;
using DrMole.Content;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DrMole.Presentation
{
    // Interface language (start screen language button, remembered by LabSettings). Labels keep their English
    // text; TextMeshPro translates it each time it lays a label out (ITextPreprocessor), so a language change
    // re-renders every label in place, and code, saves and tests only ever see English. Chinese glyphs come from a
    // bundled Noto Sans SC subset, added at runtime as a global fallback font.
    public static class LabText
    {
        public const string English = "en";
        public const string ChineseSimplified = "zh-Hans";
        public static readonly string[] Languages = { English, ChineseSimplified };
        public const string FontResource = "DrMoleFonts/NotoSansSC-Regular";
        const string FontName = "Noto Sans SC SDF (runtime)";

        static readonly List<TMP_Text> Labels = new List<TMP_Text>();
        static readonly Preprocessor Shared = new Preprocessor();
        static readonly Dictionary<string, Translator> Loaded = new Dictionary<string, Translator>();
        static Translator _translator;
        static TMP_FontAsset _chineseFont;
        static string _fontProblem;
        static int _pruneAt = 1024;
        static bool _prewarmed;
        static bool _quitHooked;

        public static string Current { get; private set; } = English;

        // Raised after the language changes and every label has been marked for re-layout.
        public static event Action Changed;

        // Why the last requested language could not be used (null when it could).
        public static string Problem { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Labels.Clear();
            _pruneAt = 1024;
            Loaded.Clear();
            _translator = null;
            Current = English;
            Problem = null;
            Changed = null;
            RemoveFallback();
            _chineseFont = null;
            _fontProblem = null;
            _prewarmed = false;
            _speechFont = null;
            _speechFontFailed = false;
        }

        // The language for a saved setting: an explicit choice, else the headset's system language.
        public static string Resolve(string setting, SystemLanguage system)
        {
            if (Array.IndexOf(Languages, setting) >= 0) return setting;
            return system == SystemLanguage.ChineseSimplified || system == SystemLanguage.Chinese ? ChineseSimplified : English;
        }

        // Every lab label goes through here (Shapes.Label). Labels that show typed text skip translation.
        public static void Attach(TMP_Text label, bool translate = true)
        {
            if (label == null) return;
            label.textPreprocessor = translate ? Shared : null;
            if (!translate) return;
            if (Labels.Count >= _pruneAt)
            {
                Labels.RemoveAll(l => l == null);
                _pruneAt = Math.Max(1024, Labels.Count * 2);
            }
            Labels.Add(label);
        }

        // Switches the interface language. An unavailable language (missing table or font) leaves English on and
        // sets Problem; the lab never fails to start because of a translation.
        public static void Use(string language)
        {
            // The language button names Chinese in Chinese, so the font is there in every language.
            bool font = EnsureChineseFont();
            if (language == Current && Problem == null) return;
            Problem = null;
            if (language == English || Array.IndexOf(Languages, language) < 0)
            {
                Switch(English, null);
                return;
            }
            try
            {
                if (!font) throw new ContentException(_fontProblem);
                if (!Loaded.TryGetValue(language, out var translator))
                {
                    translator = new Translator(language, TranslationTable.LoadBundled(language));
                    if (Debug.isDebugBuild)
                        translator.Missing += text => Debug.Log($"[DrMole] Untranslated ({language}): {text}");
                    Loaded[language] = translator;
                }
                if (!_prewarmed)
                {
                    Prewarm(translator);
                    _prewarmed = true;
                }
                Switch(language, translator);
            }
            catch (ContentException e)
            {
                Problem = e.Message;
                Debug.LogError("[DrMole] Language " + language + " is unavailable: " + e.Message);
                Switch(English, null);
            }
        }

        static void Switch(string language, Translator translator)
        {
            bool changed = language != Current;
            Current = language;
            _translator = translator;
            if (!changed) return;
            Labels.RemoveAll(l => l == null);
            foreach (var label in Labels) label.havePropertiesChanged = true;
            Changed?.Invoke();
        }

        // Explicit translation, for text mixed with typed text in a label that skips translation.
        public static string T(string english) => _translator == null ? english : _translator.Translate(english);

        // Dr. Mole's speech face: rounded Fredoka Medium (OFL), built at runtime like the Chinese font. Glyphs it lacks
        // (arrows, sub/superscripts) fall back to the default Latin atlas, then the global Chinese fallback.
        // Null when the font cannot be prepared; callers keep the default font.
        public const string SpeechFontResource = "DrMoleFonts/Fredoka-Medium";
        static TMP_FontAsset _speechFont;
        static bool _speechFontFailed;

        public static TMP_FontAsset SpeechFont
        {
            get
            {
                if (_speechFont != null || _speechFontFailed) return _speechFont;
                var font = Resources.Load<Font>(SpeechFontResource);
                _speechFont = font != null
                    ? TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, true)
                    : null;
                if (_speechFont == null)
                {
                    _speechFontFailed = true;
                    Debug.LogError($"[DrMole] Speech font '{SpeechFontResource}' could not be prepared; using the default font.");
                    return null;
                }
                _speechFont.name = "Fredoka SDF (runtime)";
                if (TMP_Settings.defaultFontAsset != null)
                    _speechFont.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
                return _speechFont;
            }
        }

        // A label's size for this text as it is shown. TextMeshPro's GetPreferredValues(text, ...) skips the
        // preprocessor, so layouts that size a card or bubble to its text measure through here.
        public static Vector2 PreferredSize(TMP_Text label, string text, float width, float height) =>
            label.GetPreferredValues(label.textPreprocessor != null ? label.textPreprocessor.PreprocessText(text) : text, width, height);

        static bool EnsureChineseFont()
        {
            if (_fontProblem != null) return false;
            if (_chineseFont == null)
            {
                var font = Resources.Load<Font>(FontResource);
                if (font == null)
                {
                    _fontProblem = $"Missing font resource '{FontResource}'.";
                    Debug.LogError("[DrMole] " + _fontProblem);
                    return false;
                }
                // Dynamic atlas: 48-point sampling fits the tables' ~830 characters in one 2048 texture (one
                // extra draw call per label that mixes scripts); further characters open another atlas.
                _chineseFont = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 2048, 2048,
                    AtlasPopulationMode.Dynamic, true);
                if (_chineseFont == null)
                {
                    _fontProblem = "The Chinese font could not be prepared.";
                    Debug.LogError("[DrMole] " + _fontProblem);
                    return false;
                }
                _chineseFont.name = FontName;
                _prewarmed = false;
                // An earlier Editor domain's font may still be listed under the same name.
                RemoveFallback();
            }
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks == null) TMP_Settings.fallbackFontAssets = fallbacks = new List<TMP_FontAsset>();
            if (!fallbacks.Contains(_chineseFont)) fallbacks.Add(_chineseFont);
            if (!_quitHooked)
            {
                // Keep the editor's TMP Settings asset free of a runtime-only font.
                UnityEngine.Application.quitting += RemoveFallback;
                _quitHooked = true;
            }
            return true;
        }

        // Rasterizes the table's characters up front (about 70 ms in the Editor for ~810 characters, one 2048 atlas),
        // so a label appearing mid-interaction never stalls a frame. TextMeshPro's batch call skips the few
        // supplementary-plane element characters; those are added when first shown.
        static void Prewarm(Translator translator)
        {
            var codes = new HashSet<uint>();
            foreach (var text in translator.AllTranslations())
                for (int i = 0; i < text.Length; i++)
                {
                    if (!Translator.IsWide(text[i])) continue;
                    if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        codes.Add((uint)char.ConvertToUtf32(text[i], text[i + 1]));
                        i++;
                    }
                    else if (!char.IsSurrogate(text[i])) codes.Add(text[i]);
                }
            var all = new uint[codes.Count];
            codes.CopyTo(all);
            _chineseFont.TryAddCharacters(all);
        }

        static void RemoveFallback()
        {
            var fallbacks = TMP_Settings.instance != null ? TMP_Settings.fallbackFontAssets : null;
            if (fallbacks == null) return;
            fallbacks.RemoveAll(f => f == null || f.name == FontName);
        }

        sealed class Preprocessor : ITextPreprocessor
        {
            public string PreprocessText(string text) => _translator == null ? text : _translator.Translate(text);
        }
    }
}
