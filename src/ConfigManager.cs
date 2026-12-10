using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace RSTGameTranslation
{
    public class ConfigManager
    {
        private static ConfigManager? _instance;
        private readonly string _configFilePath;
        public readonly string _profileFolderPath;
        private readonly string _geminiConfigFilePath;
        private readonly string _groqConfigFilePath;
        private readonly string _ollamaConfigFilePath;
        private readonly string _lmstudioConfigFilePath;
        private readonly string _chatgptConfigFilePath;
        private readonly string _mistralConfigFilePath;
        private readonly string _customApiConfigFilePath;
        private readonly string _googleTranslateConfigFilePath;
        public readonly string _audioProcessingModelFolderPath;
        public readonly string _funAsrModelFolderPath;
        public readonly string _supertonicModelFolderPath;
        private readonly Dictionary<string, string> _configValues;
        private string _currentTranslationService = "Gemini"; // Default to Gemini

        // Parsed ignore phrases. Read by the OCR thread and replaced by the UI thread, so it is an
        // immutable snapshot swapped in one assignment; null means "parse again from config".
        private volatile IgnorePhraseSet? _ignorePhraseSet;

        private const string SHOW_ICON_SIGNAL = "show_icon_signal";
        public const string GEMINI_API_KEYS = "gemini_api_keys";
        public const string CUSTOM_API_KEYS = "custom_api_keys";
        public const string GROQ_API_KEYS = "groq_api_keys";
        public const string CHATGPT_API_KEYS = "chatgpt_api_keys";
        public const string MISTRAL_API_KEYS = "mistral_api_keys";
        public const string GOOGLE_TRANSLATE_API_KEYS = "google_translate_api_keys";
        public const string MICROSOFT_API_KEYS = "microsoft_api_keys";
        public const string MICROSOFT_API_KEY = "microsoft_api_key";
        public const string MICROSOFT_LEGACY_SIGNATURE_KEY = "microsoft_legacy_signature_key";
        public const string MICROSOFT_LEGACY_SIGNATURE_MODE = "microsoft_legacy_signature_mode";
        public const string ELEVENLABS_API_KEYS = "elevenlabs_api_keys";
        public const string GOOGLE_TTS_API_KEYS = "google_tts_api_keys";
        public const string OPENAI_REALTIME_API_KEYS = "openai_realtime_api_keys";
        public const string SHOW_QUICK_START = "show_quick_start";
        public const string ONBOARDING_TIPS_SHOWN = "onboarding_tips_shown";

        // HotKey manager
        public const string HOTKEY_START_STOP = "hotkey_start_stop";
        public const string HOTKEY_OVERLAY = "hotkey_overlay";
        public const string HOTKEY_SETTING = "hotkey_setting";
        public const string HOTKEY_LOG = "hotkey_log";
        public const string HOTKEY_SELECT_AREA = "hotkey_select_area";
        public const string HOTKEY_CLEAR_AREAS = "hotkey_clear_areas";
        public const string HOTKEY_CLEAR_SELECTED_AREA = "Clear Selected Area";
        public const string HOTKEY_SHOW_AREA = "Show Area";
        public const string HOTKEY_AREA_1 = "hotkey_area_1";
        public const string HOTKEY_AREA_2 = "hotkey_area_2";
        public const string HOTKEY_AREA_3 = "hotkey_area_3";
        public const string HOTKEY_AREA_4 = "hotkey_area_4";
        public const string HOTKEY_AREA_5 = "hotkey_area_5";
        public const string HOTKEY_CHATBOX = "hotkey_chatbox";
        public const string HOTKEY_AUDIO_SERVICE = "hotkey_audio_service";
        public const string HOTKEY_SWAP_LANGUAGES = "hotkey_swap_languages";
        public const string HOTKEY_RETRY_TRANSLATION = "hotkey_retry_translation";
        public const string HOTKEY_TOGGLE_EXCLUDE_REGIONS = "hotkey_toggle_exclude_regions";

        // Config keys
        public const string GEMINI_API_KEY = "gemini_api_key";
        public const string GEMINI_MODEL = "gemini_model";
        public const string CUSTOM_API_KEY = "custom_api_key";
        public const string CUSTOM_API_URL = "custom_api_url";
        public const string CUSTOM_API_MODEL = "custom_api_model";
        public const string MISTRAL_API_KEY = "mistral_api_key";
        public const string MISTRAL_MODEL = "mistral_model";
        public const string GROQ_API_KEY = "groq_api_key";
        public const string GROQ_MODEL = "groq_model";
        public const string TRANSLATION_SERVICE = "translation_service";
        public const string OCR_METHOD = "ocr_method";
        public const string OLLAMA_URL = "ollama_url";
        public const string OLLAMA_PORT = "ollama_port";
        public const string OLLAMA_MODEL = "ollama_model";
        public const string OLLAMA_TEMPERATURE = "ollama_temperature";
        public const string OLLAMA_TOP_P = "ollama_top_p";
        public const string OLLAMA_TOP_K = "ollama_top_k";
        public const string LM_STUDIO_URL = "lm_studio_url";
        public const string LM_STUDIO_PORT = "lm_studio_port";
        public const string LM_STUDIO_MODEL = "lm_studio_model";
        public const string CHATGPT_API_KEY = "chatgpt_api_key";
        public const string CHATGPT_MODEL = "chatgpt_model";
        public const string AUDIO_PROCESSING_MODEL = "audio_processing_model";
        public const string WHISPER_RUNTIME = "whisper_runtime"; // cpu, cuda, vulkan
        public const string FORCE_CURSOR_VISIBLE = "force_cursor_visible";
        public const string AUTO_SIZE_TEXT_BLOCKS = "auto_size_text_blocks";
        public const string DARK_MODE = "dark_mode";
        public const string GOOGLE_TRANSLATE_API_KEY = "google_translate_api_key";
        // Google Translate settings
        public const string GOOGLE_TRANSLATE_USE_CLOUD_API = "google_translate_use_cloud_api";

        // Translation context keys
        public const string MAX_CONTEXT_PIECES = "max_context_pieces";
        public const string MIN_CONTEXT_SIZE = "min_context_size";
        public const string GAME_INFO = "game_info";

        // Force update
        public const string FORCE_UPDATE_PROMPT = "force_update_prompt";

        // Font Settings for Source and Target Languages
        public const string LANGUAGE_FONT_FAMILY = "language_font_family";
        public const string LANGUAGE_FONT_OVERRIDE = "language_font_override";
        public const string LANGUAGE_FONT_SIZE_MIN = "language_font_size_min";
        public const string LANGUAGE_FONT_SIZE_MAX = "language_font_size_max";

        // OCR configuration keys
        public const string MIN_TEXT_FRAGMENT_SIZE = "min_text_fragment_size";
        public const string BLOCK_DETECTION_SCALE = "block_detection_scale";
        public const string BLOCK_DETECTION_SETTLE_TIME = "block_detection_settle_time";
        public const string LINE_SPACING_FACTOR = "line_spacing_factor";
        public const string KEEP_TRANSLATED_TEXT_UNTIL_REPLACED = "keep_translated_text_until_replaced";
        public const string LEAVE_TRANSLATION_ONSCREEN = "leave_translation_onscreen";
        public const string MIN_LETTER_CONFIDENCE = "min_letter_confidence";
        public const string MIN_LINE_CONFIDENCE = "min_line_confidence";
        public const string AUTO_TRANSLATE_ENABLED = "auto_translate_enabled";
        public const string SHOW_TRANSLATION_ENABLED = "show_translation_enabled";
        public const string IGNORE_PHRASES = "ignore_phrases";
        public const string AUTO_OCR = "auto_ocr";
        public const string MANGA_MODE = "manga_mode";
        public const string HDR_SUPPORT = "hdr_support";
        public const string TEXT_COLOR_FILTER_ENABLED = "text_color_filter_enabled";
        public const string TEXT_COLOR_FILTER_COLOR = "text_color_filter_color";
        public const string TEXT_COLOR_FILTER_TOLERANCE = "text_color_filter_tolerance";

        // Text-to-Speech configuration keys
        public const string TTS_ENABLED = "tts_enabled";
        public const string TTS_SERVICE = "tts_service";
        public const string ELEVENLABS_API_KEY = "elevenlabs_api_key";
        public const string ELEVENLABS_VOICE = "elevenlabs_voice";
        public const string ELEVENLABS_MODEL = "elevenlabs_model";
        public const string GOOGLE_TTS_API_KEY = "google_tts_api_key";
        public const string GOOGLE_TTS_VOICE = "google_tts_voice";
        public const string WINDOWS_TTS_VOICE = "windows_tts_voice";
        public const string SUPERTONIC_MODEL_DIR = "supertonic_model_dir";
        public const string SUPERTONIC_VOICE_STYLE = "supertonic_voice_style";
        public const string SUPERTONIC_TOTAL_STEPS = "supertonic_total_steps";
        public const string SUPERTONIC_SPEED = "supertonic_speed";
        public const string EXCLUDE_CHARACTER_NAME = "exclude_character_name";

        // Exclude regions configuration keys
        public const string EXCLUDE_REGIONS = "exclude_regions";
        public const string SHOW_EXCLUDE_REGIONS = "show_exclude_regions";

        // ChatBox configuration keys
        public const string CHATBOX_FONT_FAMILY = "chatbox_font_family";
        public const string CHATBOX_FONT_SIZE = "chatbox_font_size";
        public const string CHATBOX_FONT_COLOR = "chatbox_font_color";
        public const string CHATBOX_ORIGINAL_TEXT_COLOR = "chatbox_original_text_color";
        public const string CHATBOX_TRANSLATED_TEXT_COLOR = "chatbox_translated_text_color";
        public const string CHATBOX_TEXT_OUTLINE_COLOR = "chatbox_text_outline_color";
        public const string CHATBOX_BACKGROUND_COLOR = "chatbox_background_color";
        public const string CHATBOX_BACKGROUND_OPACITY = "chatbox_background_opacity";
        public const string CHATBOX_WINDOW_OPACITY = "chatbox_window_opacity";
        public const string CHATBOX_LINES_OF_HISTORY = "chatbox_lines_of_history";
        public const string CHATBOX_OPACITY = "chatbox_opacity";
        public const string CHATBOX_MIN_TEXT_SIZE = "chatbox_min_text_size";
        public const string CHATBOX_TEXT_ALIGNMENT = "chatbox_text_alignment";
        public const string CHATBOX_RECREATE_ON_SHOW = "chatbox_recreate_on_show";
        public const string CHATBOX_POSITION_LEFT = "chatbox_position_left";
        public const string CHATBOX_POSITION_TOP = "chatbox_position_top";
        public const string CHATBOX_POSITION_WIDTH = "chatbox_position_width";
        public const string CHATBOX_POSITION_HEIGHT = "chatbox_position_height";
        public const string CHATBOX_PHYSICAL_RECT = "chatbox_physical_rect";
        public const string CHATBOX_DISPLAY_MODE = "chatbox_display_mode";
        public const string SOURCE_LANGUAGE = "source_language";
        public const string TARGET_LANGUAGE = "target_language";
        public const string AUDIO_PROCESSING_PROVIDER = "audio_processing_provider";
        public const string FUNASR_MODEL = "funasr_model";
        public const string FUNASR_LANGUAGE = "funasr_language";
        public const string FUNASR_MODEL_PRECISION = "funasr_model_precision";
        public const string OPENAI_REALTIME_API_KEY = "openai_realtime_api_key";
        public const string AUDIO_SERVICE_AUTO_TRANSLATE = "audio_service_auto_translate";
        public const string SILENT_THRESHOLD = "silent_threshold";
        public const string SILENCE_DURATION_MS = "Silence_Duration_Ms";
        public const string MAX_BUFFER_SAMPLES = "MaxBufferSamples";
        public const string AUDIO_VAD_MODE = "audio_vad_mode";
        public const string SILERO_VAD_THRESHOLD = "silero_vad_threshold";
        public const string WHISPER_REDUCED_AUDIO_CTX = "whisper_reduced_audio_ctx";
        public const string AUDIO_CAPTURE_MODE = "audio_capture_mode";
        public const string GOOGLE_FREE_FALLBACK_SERVICE = "google_free_fallback_service";
        public const string WINDOWS_TTS_SPEECH_RATE = "windows_tts_speech_rate";
        public const string TTS_AUTO_SPEEDUP = "tts_auto_speedup";
        public const string TTS_VOLUME = "tts_volume";
        public const int TTS_MIN_VOLUME = 0;
        public const int TTS_MAX_VOLUME = 200;
        // One-time migration markers
        private const string MIGRATED_AUDIO_DEFAULTS_1000MS_5S = "migrated_audio_defaults_1000ms_5s";
        public const string WHISPER_THREAD_COUNT = "whisper_thread_count";
        public const string AUTO_CLEAR_CHAT_HISTORY = "auto_clear_chat_history";
        public const string AUTO_CLEAR_CHAT_TIMEOUT = "auto_clear_chat_timeout";

        public const string TEXTSIMILAR_THRESHOLD = "textsimilar_threshold";

        // Language interface
        public const string LANGUAGE_INTERFACE = "language_interface";

        // Clipboard Auto-Translate configuration keys
        public const string CLIPBOARD_AUTO_TRANSLATE_ENABLED = "clipboard_auto_translate_enabled";
        public const string CLIPBOARD_AUTO_TRANSLATE_COPY_RESULT = "clipboard_auto_translate_copy_result";
        public const string CLIPBOARD_AUTO_TRANSLATE_DEBOUNCE_MS = "clipboard_auto_translate_debounce_ms";
        public const string CLIPBOARD_AUTO_TRANSLATE_MAX_CHARS = "clipboard_auto_translate_max_chars";

        // Constants for overlay settings
        public const string OVERLAY_BACKGROUND_COLOR = "OverlayBackgroundColor";
        public const string OVERLAY_TEXT_COLOR = "OverlayTextColor";
        public const string IS_AUTO_SET_OVERLAY_BACKGROUND = "IsAutoSetOverlayBackground";
        public const string AUTO_MERGE_OVERLAPPING_TEXT = "AutoMergeOverlappingText";

        // Constants for screen selection
        private const string SELECTED_SCREEN_INDEX = "SelectedScreenIndex";

        // Constants for translation areas
        private const string TRANSLATION_AREAS = "translation_areas";

        // Multi selection area
        public const string MULTI_SELECTION_AREA = "MultiSelectionArea";
        // With multi area on: "parallel" translates every area at once, "switch" translates one area
        // at a time and the Area 1..5 hotkeys switch between them
        public const string MULTI_AREA_MODE = "MultiAreaMode";
        public const string MULTI_AREA_MODE_PARALLEL = "parallel";
        public const string MULTI_AREA_MODE_SWITCH = "switch";
        public const string WINDOW_SELECTOR_AT_STARTUP = "window_selector_at_startup";
        public const string MINIMIZE_ON_SELECT_AREA = "minimize_on_select_area";
        public const string HIDE_STALE_TRANSLATION = "hide_stale_translation";
        public const string CLOSE_BUTTON_ACTION = "close_button_action";
        public const string AUTOSTART_MINIMIZED = "autostart_minimized";
        public const string TRANSLATE_AFTER_SELECT_AREA = "translate_after_select_area";

        // Hot key enable
        public const string HOT_KEY_ENABLE = "HotKeyEnable";
        public const string GAMEPAD_HOT_KEY_ENABLE = "GamepadHotKeyEnable";
        public const string LLM_PREFER_SPEED = "llm_prefer_speed";
        public const string TRANSLATION_CACHE_ENABLED = "translation_cache_enabled";
        public const string TRANSLATION_PREFETCH = "translation_prefetch";

        // Default prompts
        public const string defaultGeminiPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";

        public const string defaultMistralPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";

        public const string defaultChatGptPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";

        public const string defaultOllamaPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";

        public const string defaultLMStudioPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";

        public const string defaultGroqPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";
        public const string defaultCustomApiPrompt = "You are an expert video game localizer. Translate the source_language text in the JSON below into target_language.\n" +
                    "The text comes from OCR of a game screenshot and may contain errors (merged or split words, wrong characters, stray symbols).\n\n" +
                    "Input fields:\n" +
                    "- `text_blocks`: the text to translate. Each block has an `id` and a `text`.\n" +
                    "- `previous_context`: earlier lines from the same game. Reference only.\n" +
                    "- `game_info`: description of the game. Reference only.\n\n" +
                    "Steps:\n" +
                    "1. Silently fix obvious OCR errors, using `previous_context` and `game_info` to infer meaning, names and terminology.\n" +
                    "2. Translate into natural target_language that fits the game's tone. Match formality and pronouns to the speakers' relationship. Keep names and terms consistent with `previous_context`. Leave numbers, button prompts (A, LB, etc.) and stat labels (HP, MP) unchanged unless a standard translation exists.\n\n" +
                    "Separator rule (most important):\n" +
                    "- A `text` may contain the separator ##|||##, which splits independent pieces of on-screen text.\n" +
                    "- Output exactly the same number of ##|||## separators, in the same order. Translate each piece on its own. Never move, merge, split or drop pieces across separators. If a piece is unreadable, output it unchanged.\n\n" +
                    "Output:\n" +
                    "- Return only a JSON object, with no markdown fences and no commentary:\n" +
                    "{\"text_blocks\":[{\"id\":\"<same id>\",\"text\":\"<translation>\"}]}\n" +
                    "- One output block per input block, with the same `id`s. Do not include `previous_context`, `game_info` or the original text.\n" +
                    "- If a piece is a list of menu options or dialogue choices, put each option on its own line using \\n.\n\n" +
                    "Here is the input JSON:";

        // Singleton instance
        public static ConfigManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ConfigManager();
                }
                return _instance;
            }
        }

        // Constructor
        private ConfigManager()
        {
            _configValues = new Dictionary<string, string>();

            // Set config file paths to be in the application's directory
            string appDirectory = AppDomain.CurrentDomain.BaseDirectory;
            _configFilePath = Path.Combine(appDirectory, "config.txt");
            _audioProcessingModelFolderPath = Path.Combine(appDirectory, "AudioModel");
            _funAsrModelFolderPath = Path.Combine(appDirectory, "AudioModel", "FunASR");
            _supertonicModelFolderPath = Path.Combine(appDirectory, "Supertonic");
            _profileFolderPath = Path.Combine(appDirectory, "Profiles");
            _geminiConfigFilePath = Path.Combine(appDirectory, "gemini_config.txt");
            _customApiConfigFilePath = Path.Combine(appDirectory, "custom_api_config.txt");
            _groqConfigFilePath = Path.Combine(appDirectory, "groq_config.txt");
            _ollamaConfigFilePath = Path.Combine(appDirectory, "ollama_config.txt");
            _lmstudioConfigFilePath = Path.Combine(appDirectory, "lmstudio_config.txt");
            _chatgptConfigFilePath = Path.Combine(appDirectory, "chatgpt_config.txt");
            _mistralConfigFilePath = Path.Combine(appDirectory, "mistral_config.txt");
            _googleTranslateConfigFilePath = Path.Combine(appDirectory, "google_translate_config.txt");

            // Ensure the FunASR model folder exists so the settings UI can enumerate it
            try { Directory.CreateDirectory(_funAsrModelFolderPath); } catch { }

            // Console.WriteLine($"Config file path: {_configFilePath}");
            // Console.WriteLine($"Profile folder path: {_profileFolderPath}");
            // Console.WriteLine($"AudioProcessingModels folder path: {_audioProcessingModelFolderPath}");
            // Console.WriteLine($"Gemini config file path: {_geminiConfigFilePath}");
            // Console.WriteLine($"Custom API config file path: {_customApiConfigFilePath}");
            // Console.WriteLine($"Groq config file path: {_groqConfigFilePath}");
            // Console.WriteLine($"Ollama config file path: {_ollamaConfigFilePath}");
            // Console.WriteLine($"LMStudio config file path: {_lmstudioConfigFilePath}");
            // Console.WriteLine($"ChatGPT config file path: {_chatgptConfigFilePath}");
            // Console.WriteLine($"Mistral config file path: {_mistralConfigFilePath}");
            // Console.WriteLine($"Google Translate config file path: {_googleTranslateConfigFilePath}");

            // Load main config values
            LoadConfig();

            // Load translation service from config
            if (_configValues.TryGetValue(TRANSLATION_SERVICE, out string? service))
            {
                _currentTranslationService = service;
            }
            else
            {
                // Set default and save it
                _currentTranslationService = "Gemini";
                _configValues[TRANSLATION_SERVICE] = _currentTranslationService;
                SaveConfig();
            }

            // Remove the old "llm_prompt_multi" entry if it exists, as it's now stored in separate files
            if (_configValues.ContainsKey("llm_prompt_multi"))
            {
                Console.WriteLine("Removing unused 'llm_prompt_multi' entry from config");
                _configValues.Remove("llm_prompt_multi");
                SaveConfig();
            }

            if (_configValues.Remove("send_data_to_server"))
            {
                Console.WriteLine("Removing deprecated 'send_data_to_server' entry from config");
                SaveConfig();
            }

            // Windows OCR integration fed the removed Python OCR server
            if (_configValues.Remove("windows_ocr_integration"))
            {
                Console.WriteLine("Removing deprecated 'windows_ocr_integration' entry from config");
                SaveConfig();
            }

            // Audio defaults changed: the pause before an utterance is cut is now 1000 ms (was 500,
            // then 300 — too short, it split sentences at every breath) and the longest segment is
            // 5 s (was 3, which the recognizer silently raised to 10). Configs still holding an old
            // default are moved over once; values the user changed are left alone.
            if (!_configValues.ContainsKey(MIGRATED_AUDIO_DEFAULTS_1000MS_5S))
            {
                if (_configValues.TryGetValue(SILENCE_DURATION_MS, out string? pause) &&
                    (pause.Trim() == "300" || pause.Trim() == "500"))
                {
                    _configValues[SILENCE_DURATION_MS] = "1000";
                    Console.WriteLine($"Migrated Silence_Duration_Ms from the old default {pause.Trim()} to 1000");
                }
                if (_configValues.TryGetValue(MAX_BUFFER_SAMPLES, out string? maxBuffer) && maxBuffer.Trim() == "3")
                {
                    _configValues[MAX_BUFFER_SAMPLES] = "5";
                    Console.WriteLine("Migrated MaxBufferSamples from the old default 3 to 5");
                }
                _configValues[MIGRATED_AUDIO_DEFAULTS_1000MS_5S] = "true";
                SaveConfig();
            }

            // Google has shut down these Gemini models; a saved one would make every translation fail
            if (_configValues.TryGetValue(GEMINI_MODEL, out string? geminiModel) && IsRetiredGeminiModel(geminiModel))
            {
                _configValues[GEMINI_MODEL] = DEFAULT_GEMINI_MODEL;
                Console.WriteLine($"Migrated retired Gemini model '{geminiModel}' to '{DEFAULT_GEMINI_MODEL}'");
                SaveConfig();
            }

            // Create service-specific config files if they don't exist
            EnsureServiceConfigFilesExist();
        }

        // Get a boolean configuration value
        public bool GetBoolValue(string key, bool defaultValue = false)
        {
            string value = GetValue(key, defaultValue.ToString().ToLower());
            return value.ToLower() == "true";
        }

        // Load configuration from file
        private void LoadConfig(string filePath = "Default")
        {
            if (filePath == "Default")
            {
                filePath = _configFilePath;
            }
            try
            {
                // Create default config if it doesn't exist
                if (!File.Exists(filePath))
                {
                    Console.WriteLine("Configuration file not found. Creating default configuration.");
                    CreateDefaultConfig();
                }
                else
                {
                    // Read all content from the config file
                    string content = File.ReadAllText(filePath);

                    // First, process multiline values with tags
                    ProcessMultilineValues(content);

                    // Then process regular single-line values
                    ProcessSingleLineValues(content);
                }

                // A profile may carry its own ignore phrases
                _ignorePhraseSet = null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading config: {ex.Message}");
                MessageBox.Show($"Error loading configuration: {ex.Message}", "Configuration Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            // Debug output: dump all loaded config values
            // Console.WriteLine("=== All Loaded Config Values ===");
            // foreach (var entry in _configValues)
            // {
            //     Console.WriteLine($"  {entry.Key} = {(entry.Key.Contains("api_key") ? "***" : entry.Value)}");
            // }
            // Console.WriteLine("===============================");
        }

        public bool GetGoogleTranslateUseCloudApi()
        {
            return GetBoolValue(GOOGLE_TRANSLATE_USE_CLOUD_API, false);
        }

        public void SetGoogleTranslateUseCloudApi(bool useCloudApi)
        {
            _configValues[GOOGLE_TRANSLATE_USE_CLOUD_API] = useCloudApi.ToString();
            SaveConfig();
            Console.WriteLine($"Google Translate Cloud API usage set to: {useCloudApi}");
        }

        // Create default configuration
        private void CreateDefaultConfig()
        {
            // Set default values based on current config.txt
            _configValues[GEMINI_API_KEY] = "<your API key here>";
            _configValues[AUTO_SIZE_TEXT_BLOCKS] = "true";
            _configValues[CHATBOX_FONT_FAMILY] = "Segoe UI";
            _configValues[CHATBOX_FONT_SIZE] = (15).ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_FONT_COLOR] = "#FFFFFFFF";
            _configValues[CHATBOX_BACKGROUND_COLOR] = "#FF000000";
            _configValues[CHATBOX_LINES_OF_HISTORY] = (20).ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_OPACITY] = (0).ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_ORIGINAL_TEXT_COLOR] = "#FFFAFAD2";
            _configValues[CHATBOX_TRANSLATED_TEXT_COLOR] = "#FFFFFFFF";
            _configValues[CHATBOX_TEXT_OUTLINE_COLOR] = "#FF000000";
            _configValues[CHATBOX_BACKGROUND_OPACITY] = (0.35).ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_WINDOW_OPACITY] = "1";
            _configValues[CHATBOX_MIN_TEXT_SIZE] = "2";
            _configValues[CHATBOX_TEXT_ALIGNMENT] = "Left";
            _configValues[TRANSLATION_SERVICE] = "Google Translate";
            _configValues[OLLAMA_URL] = "http://localhost";
            _configValues[OLLAMA_PORT] = (11434).ToString(CultureInfo.InvariantCulture);
            _configValues[LM_STUDIO_URL] = "http://localhost";
            _configValues[LM_STUDIO_PORT] = (1234).ToString(CultureInfo.InvariantCulture);
            _configValues[OCR_METHOD] = "OneOCR";
            _configValues[OLLAMA_MODEL] = "gemma3:12b";
            _configValues[OLLAMA_TEMPERATURE] = (0.1).ToString(CultureInfo.InvariantCulture);
            _configValues[OLLAMA_TOP_P] = (0.9).ToString(CultureInfo.InvariantCulture);
            _configValues[OLLAMA_TOP_K] = (40).ToString(CultureInfo.InvariantCulture);
            _configValues[LM_STUDIO_MODEL] = "google/gemma-3-4b";
            _configValues[SOURCE_LANGUAGE] = "en";
            _configValues[TARGET_LANGUAGE] = "vi";
            _configValues[ELEVENLABS_API_KEY] = "<your API key here>";
            _configValues[ELEVENLABS_VOICE] = "21m00Tcm4TlvDq8ikWAM";
            _configValues[ELEVENLABS_MODEL] = "eleven_flash_v2_5";
            _configValues[TTS_SERVICE] = "Supertonic";
            _configValues[GOOGLE_TTS_API_KEY] = "<your API key here>";
            _configValues[GOOGLE_TTS_VOICE] = "ja-JP-Neural2-B";
            _configValues[WINDOWS_TTS_VOICE] = "Microsoft David (en-US, Male)";
            _configValues[SUPERTONIC_MODEL_DIR] = "Supertonic";
            _configValues[SUPERTONIC_VOICE_STYLE] = "F2";
            _configValues[SUPERTONIC_TOTAL_STEPS] = (5).ToString(CultureInfo.InvariantCulture);
            // Supertonic default speed must stay in the stable range (1.05..1.3).
            // Higher values (e.g. 2.0) compress the final words into the last
            // latent chunk boundary and the ending becomes inaudible.
            _configValues[SUPERTONIC_SPEED] = (1.05f).ToString(CultureInfo.InvariantCulture);
            _configValues[TTS_ENABLED] = "false";
            _configValues[MAX_CONTEXT_PIECES] = (10).ToString(CultureInfo.InvariantCulture);
            _configValues[MIN_CONTEXT_SIZE] = (8).ToString(CultureInfo.InvariantCulture);
            _configValues[GAME_INFO] = "We're playing an unspecified game.";
            _configValues[MIN_TEXT_FRAGMENT_SIZE] = (1).ToString(CultureInfo.InvariantCulture);
            _configValues[CHATGPT_MODEL] = DEFAULT_CHATGPT_MODEL;
            _configValues[CHATGPT_API_KEY] = "<your API key here>";
            _configValues[MISTRAL_MODEL] = DEFAULT_MISTRAL_MODEL;
            _configValues[MISTRAL_API_KEY] = "<your API key here>";
            _configValues[GROQ_MODEL] = "openai/gpt-oss-120b";
            _configValues[GROQ_API_KEY] = "<your API key here>";
            _configValues[GEMINI_MODEL] = DEFAULT_GEMINI_MODEL;
            _configValues[BLOCK_DETECTION_SCALE] = (3.00).ToString(CultureInfo.InvariantCulture);
            _configValues[BLOCK_DETECTION_SETTLE_TIME] = (0.2).ToString(CultureInfo.InvariantCulture);
            _configValues[LINE_SPACING_FACTOR] = (0.63).ToString(CultureInfo.InvariantCulture);
            _configValues[KEEP_TRANSLATED_TEXT_UNTIL_REPLACED] = "true";
            _configValues[LEAVE_TRANSLATION_ONSCREEN] = "true";
            _configValues[MIN_LETTER_CONFIDENCE] = (0.1).ToString(CultureInfo.InvariantCulture);
            _configValues[MIN_LINE_CONFIDENCE] = (0.1).ToString(CultureInfo.InvariantCulture);
            _configValues[AUTO_TRANSLATE_ENABLED] = "true";
            _configValues[SHOW_TRANSLATION_ENABLED] = "true";
            _configValues[IGNORE_PHRASES] = "";
            _configValues[TEXTSIMILAR_THRESHOLD] = (0.9).ToString(CultureInfo.InvariantCulture);
            _configValues[OVERLAY_BACKGROUND_COLOR] = "#FF000000";
            _configValues[OVERLAY_TEXT_COLOR] = "#FFFFFFFF";
            _configValues[MULTI_SELECTION_AREA] = "false";
            _configValues[MULTI_AREA_MODE] = MULTI_AREA_MODE_PARALLEL;
            _configValues[WINDOW_SELECTOR_AT_STARTUP] = "true";
            _configValues[MINIMIZE_ON_SELECT_AREA] = "true";
            _configValues[HIDE_STALE_TRANSLATION] = "false";
            _configValues[HOTKEY_START_STOP] = "ALT+G";
            _configValues[HOTKEY_OVERLAY] = "ALT+F";
            _configValues[HOTKEY_SETTING] = "ALT+P";
            _configValues[HOTKEY_CHATBOX] = "ALT+C";
            _configValues[HOTKEY_SELECT_AREA] = "ALT+Q";
            _configValues[HOTKEY_CLEAR_AREAS] = "ALT+R";
            _configValues[HOTKEY_CLEAR_SELECTED_AREA] = "ALT+H";
            _configValues[HOTKEY_SHOW_AREA] = "ALT+B";
            _configValues[HOTKEY_AREA_1] = "ALT+1";
            _configValues[HOTKEY_AREA_2] = "ALT+2";
            _configValues[HOTKEY_AREA_3] = "ALT+3";
            _configValues[HOTKEY_AREA_4] = "ALT+4";
            _configValues[HOTKEY_AREA_5] = "ALT+5";
            _configValues[HOTKEY_AUDIO_SERVICE] = "ALT+K";
            _configValues[HOTKEY_SWAP_LANGUAGES] = "ALT+V";
            _configValues[HOTKEY_RETRY_TRANSLATION] = "ALT+T";
            _configValues[HOTKEY_TOGGLE_EXCLUDE_REGIONS] = "ALT+X";
            _configValues[SHOW_ICON_SIGNAL] = "true";
            _configValues[AUTO_OCR] = "true";
            _configValues[EXCLUDE_CHARACTER_NAME] = "false";
            _configValues[SHOW_QUICK_START] = "true";
            _configValues[FORCE_UPDATE_PROMPT] = (0).ToString(CultureInfo.InvariantCulture);
            _configValues[AUTO_CLEAR_CHAT_HISTORY] = "true";
            _configValues[AUTO_CLEAR_CHAT_TIMEOUT] = "30"; // Default 30 seconds, 0 = disabled
            _configValues[MANGA_MODE] = "false";
            _configValues[LANGUAGE_FONT_FAMILY] = "Arial";
            _configValues[LANGUAGE_FONT_OVERRIDE] = "false";
            _configValues[LANGUAGE_FONT_SIZE_MIN] = (10).ToString(CultureInfo.InvariantCulture);
            _configValues[LANGUAGE_FONT_SIZE_MAX] = (68).ToString(CultureInfo.InvariantCulture);
            _configValues[HDR_SUPPORT] = "false";
            _configValues[TEXT_COLOR_FILTER_ENABLED] = "false";
            _configValues[TEXT_COLOR_FILTER_COLOR] = "#FFFFFF";
            _configValues[TEXT_COLOR_FILTER_TOLERANCE] = DEFAULT_TEXT_COLOR_FILTER_TOLERANCE.ToString(CultureInfo.InvariantCulture);
            _configValues[LANGUAGE_INTERFACE] = "en";
            _configValues[CUSTOM_API_KEY] = "";
            _configValues[CUSTOM_API_URL] = "";
            _configValues[CUSTOM_API_MODEL] = "";
            _configValues[HOT_KEY_ENABLE] = "true";
            _configValues[AUDIO_PROCESSING_MODEL] = "ggml-tiny";
            _configValues[FUNASR_MODEL] = "";
            _configValues[FUNASR_LANGUAGE] = "auto";
            _configValues[FUNASR_MODEL_PRECISION] = "fp32";
            _configValues[SILENT_THRESHOLD] = "0.02f";
            _configValues[SILENCE_DURATION_MS] = "1000";
            _configValues[MAX_BUFFER_SAMPLES] = "5";
            _configValues[AUDIO_VAD_MODE] = "silero";
            _configValues[SILERO_VAD_THRESHOLD] = "0.5";
            _configValues[WHISPER_REDUCED_AUDIO_CTX] = "true";
            _configValues[AUDIO_CAPTURE_MODE] = "exclude_self";
            _configValues[GOOGLE_FREE_FALLBACK_SERVICE] = "Microsoft";
            _configValues[WINDOWS_TTS_SPEECH_RATE] = "2";
            _configValues[TTS_AUTO_SPEEDUP] = "true";
            _configValues[MIGRATED_AUDIO_DEFAULTS_1000MS_5S] = "true";
            _configValues[WHISPER_THREAD_COUNT] = "0"; // 0 = auto (use all cores)
            _configValues[CLIPBOARD_AUTO_TRANSLATE_ENABLED] = "false";
            _configValues[CLIPBOARD_AUTO_TRANSLATE_COPY_RESULT] = "true";
            _configValues[CLIPBOARD_AUTO_TRANSLATE_DEBOUNCE_MS] = "300";
            _configValues[CLIPBOARD_AUTO_TRANSLATE_MAX_CHARS] = "5000";
            _configValues[WHISPER_RUNTIME] = "cpu";
            _configValues[AUTO_MERGE_OVERLAPPING_TEXT] = "true";

            // Save the default configuration
            SaveConfig();
            Console.WriteLine("Default configuration created and saved.");
        }

        // Set by ResetToDefaults: the app restarts right after, and windows closing on the way out must
        // not write their current (pre-reset) state back over the reset config
        private bool _configWritesFrozen;

        // What a factory reset keeps: API keys and the custom endpoint (tedious to find again), the
        // interface language, and one-time state (welcome screen and tips already seen, migrations done)
        private static bool IsKeptOnReset(string key) =>
            key.Contains("api_key", StringComparison.OrdinalIgnoreCase) ||
            key == CUSTOM_API_URL || key == CUSTOM_API_MODEL ||
            key == LANGUAGE_INTERFACE ||
            key == SHOW_QUICK_START || key == ONBOARDING_TIPS_SHOWN || key == FORCE_UPDATE_PROMPT ||
            key.StartsWith("migrated_", StringComparison.Ordinal);

        /// <summary>
        /// Restores every setting in config.txt to its default, except what IsKeptOnReset keeps. The old
        /// file is backed up first. Profiles and the per-service prompt files are not touched. The app
        /// must restart afterwards: from here on config.txt is not written again in this session.
        /// </summary>
        /// <returns>The path of the backup, or null when there was no config file to back up</returns>
        public string? ResetToDefaults()
        {
            string? backupPath = null;
            if (File.Exists(_configFilePath))
            {
                backupPath = Path.Combine(Path.GetDirectoryName(_configFilePath)!,
                    $"config_backup_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                // Throws when the backup cannot be written, so nothing is reset without one
                File.Copy(_configFilePath, backupPath, overwrite: true);
            }

            var kept = _configValues.Where(e => IsKeptOnReset(e.Key)).ToList();
            _configValues.Clear();
            CreateDefaultConfig();
            foreach (var entry in kept)
            {
                _configValues[entry.Key] = entry.Value;
            }
            SaveConfig();
            _configWritesFrozen = true;

            Console.WriteLine($"Settings reset to defaults ({kept.Count} value(s) kept); backup: {backupPath ?? "none"}");
            return backupPath;
        }

        // Process multiline values enclosed in tags
        private void ProcessMultilineValues(string content, Dictionary<string, string>? target = null)
        {
            var values = target ?? _configValues;
            try
            {
                // Use regex to find content between tags like <key_start>content<key_end>
                string pattern = @"<(\w+)_start>(.*?)<\1_end>";

                // Use RegexOptions.Singleline to make '.' match newlines as well
                var matches = Regex.Matches(content, pattern, RegexOptions.Singleline);

                foreach (Match match in matches)
                {
                    if (match.Groups.Count >= 3)
                    {
                        string key = match.Groups[1].Value;
                        string value = match.Groups[2].Value;

                        // Store the value
                        values[key] = value;

                        // Console.WriteLine($"Loaded multiline config: {key} ({value.Length} chars)");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing multiline values: {ex.Message}");
            }
        }

        // Process single-line key-value pairs
        private void ProcessSingleLineValues(string content, Dictionary<string, string>? target = null)
        {
            var values = target ?? _configValues;
            try
            {
                // Remove sections with multiline tags to avoid parsing them as single-line entries
                content = Regex.Replace(content, @"<\w+_start>.*?<\w+_end>", "", RegexOptions.Singleline);

                // Split into lines and process each line
                string[] lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                foreach (string line in lines)
                {
                    // Skip comments and empty lines
                    if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                        continue;

                    // Skip lines that are part of multiline tags
                    if (line.Contains("_start>") || line.Contains("_end>"))
                        continue;

                    // Parse config entries in format "key|value|"
                    string[] parts = line.Split('|');
                    if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[0]))
                    {
                        string key = parts[0].Trim();

                        // Special handling for IGNORE_PHRASES
                        if (key == IGNORE_PHRASES)
                        {
                            // For IGNORE_PHRASES, we need to capture the full line after the key
                            string phraseValue = line.Substring(key.Length + 1);
                            // Remove trailing delimiter if present
                            if (phraseValue.EndsWith("|"))
                                phraseValue = phraseValue.Substring(0, phraseValue.Length - 1);

                            values[key] = phraseValue;
                            // Console.WriteLine($"Loaded ignore phrases config: {key}");
                            continue;
                        }

                        // Normal key-value pairs
                        values[key] = parts[1].Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing single-line values: {ex.Message}");
            }
        }

        // Save configuration to file
        public void SaveConfig(string filePath = "Default")
        {
            if (_configWritesFrozen && filePath == "Default")
            {
                Console.WriteLine("Settings were reset; not saving config until the app restarts");
                return;
            }

            try
            {
                string text = BuildConfigText(_configValues, "Configuration file for WPFScreenCapture");

                // Write to file
                if (filePath == "Default")
                    File.WriteAllText(_configFilePath, text);
                else
                {
                    File.WriteAllText(filePath, text);
                }

                Console.WriteLine($"Saved config to {_configFilePath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving config: {ex.Message}");
                MessageBox.Show($"Error saving configuration: {ex.Message}", "Configuration Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string BuildConfigText(IEnumerable<KeyValuePair<string, string>> entries, string title)
        {
            var list = entries.ToList();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"# {title}");
            sb.AppendLine("# Format for single-line values: key|value|");
            sb.AppendLine("# Format for multiline values: <key_start>multiple lines of content<key_end>");
            sb.AppendLine();

            // First add single-line entries
            foreach (var entry in list.Where(e => !ShouldBeMultiline(e.Key)))
            {
                sb.AppendLine($"{entry.Key}|{entry.Value}|");
            }

            // Then add multiline entries
            foreach (var entry in list.Where(e => ShouldBeMultiline(e.Key)))
            {
                sb.AppendLine();
                sb.AppendLine($"<{entry.Key}_start>");
                sb.AppendLine(entry.Value);
                sb.AppendLine($"<{entry.Key}_end>");
            }
            return sb.ToString();
        }

        // Determine if a key should be stored as multiline
        private bool ShouldBeMultiline(string key)
        {
            // List of keys that should use multiline format
            return key.EndsWith("_multi") || key.EndsWith("_template");
        }

        // Get a configuration value
        public string GetValue(string key, string defaultValue = "")
        {
            if (_configValues.TryGetValue(key, out var value))
            {
                //Console.WriteLine($"ConfigManager.GetValue: Found value for key '{key}': '{value}'");
                return value;
            }

            // Reported once per key: settings added after the config file was created are read on
            // every translation and would otherwise flood the log
            if (_reportedMissingKeys.TryAdd(key, 0))
            {
                Console.WriteLine($"ConfigManager.GetValue: Key '{key}' not found, returning default value: '{defaultValue}'");
            }
            return defaultValue;
        }

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _reportedMissingKeys = new();

        // Set a configuration value
        public void SetValue(string key, string value)
        {
            _configValues[key] = value;
        }

        // Get overlay background color
        public System.Windows.Media.Color GetOverlayBackgroundColor()
        {
            string colorHex = GetValue(OVERLAY_BACKGROUND_COLOR, "#FF000000");
            return ParseColor(colorHex);
        }

        // Get overlay text color
        public System.Windows.Media.Color GetOverlayTextColor()
        {
            string colorHex = GetValue(OVERLAY_TEXT_COLOR, "#FFFFFFFF");
            return ParseColor(colorHex);
        }

        // Get SilenceThreshold
        public float GetSilenceThreshold()
        {
            if (double.TryParse(GetValue(SILENT_THRESHOLD, "0.01f"), NumberStyles.Any, CultureInfo.InvariantCulture, out double textSimilar))
            {
                return (float)textSimilar;
            }
            return 0.01f;
        }

        // Get SilenceDurationMs
        public int GetSilenceDurationMs()
        {
            if (int.TryParse(GetValue(SILENCE_DURATION_MS, "1000"), NumberStyles.Any, CultureInfo.InvariantCulture, out int silenceDurationMs))
            {
                return silenceDurationMs;
            }
            return 1000;
        }

        // Get MaxBufferSamples
        public int GetMaxBufferSamples()
        {
            if (int.TryParse(GetValue(MAX_BUFFER_SAMPLES, "5"), NumberStyles.Any, CultureInfo.InvariantCulture, out int maxBufferSamples))
            {
                return maxBufferSamples;
            }
            return 5;
        }

        // Get VAD mode: "silero" (neural, tells speech from game music/SFX) or "rms" (energy only)
        public string GetAudioVadMode()
        {
            return GetValue(AUDIO_VAD_MODE, "silero").Trim().ToLowerInvariant();
        }

        // Service used while free Google Translate is rate limited (HTTP 429): "Microsoft",
        // "Yandex" (same response format, no API key needed) or "none"
        public string GetGoogleFreeFallbackService()
        {
            return GetValue(GOOGLE_FREE_FALLBACK_SERVICE, "Microsoft").Trim();
        }

        public void SetGoogleFreeFallbackService(string service)
        {
            _configValues[GOOGLE_FREE_FALLBACK_SERVICE] = service;
            SaveConfig();
        }

        // Windows TTS speech rate, -10 (slow) .. 10 (fast), 0 = normal
        public int GetWindowsTtsSpeechRate()
        {
            return int.TryParse(GetValue(WINDOWS_TTS_SPEECH_RATE, "2"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rate)
                ? rate : 2;
        }

        public void SetWindowsTtsSpeechRate(int rate)
        {
            _configValues[WINDOWS_TTS_SPEECH_RATE] = rate.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        // Speak faster when TTS falls behind the game (clips waiting to play)
        public bool IsTtsAutoSpeedUpEnabled()
        {
            return GetBoolValue(TTS_AUTO_SPEEDUP, true);
        }

        public void SetTtsAutoSpeedUpEnabled(bool enabled)
        {
            _configValues[TTS_AUTO_SPEEDUP] = enabled.ToString().ToLowerInvariant();
            SaveConfig();
        }

        // TTS playback volume in percent, 0 .. 200, 100 = unchanged (applies to every TTS engine)
        public int GetTtsVolume()
        {
            int volume = int.TryParse(GetValue(TTS_VOLUME, "100"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value : 100;
            return Math.Clamp(volume, TTS_MIN_VOLUME, TTS_MAX_VOLUME);
        }

        public void SetTtsVolume(int volume)
        {
            _configValues[TTS_VOLUME] = Math.Clamp(volume, TTS_MIN_VOLUME, TTS_MAX_VOLUME).ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        public void SetAudioCaptureMode(string mode)
        {
            _configValues[AUDIO_CAPTURE_MODE] = mode;
            SaveConfig();
        }

        public void SetAudioVadMode(string mode)
        {
            _configValues[AUDIO_VAD_MODE] = mode;
            SaveConfig();
        }

        public void SetSileroVadThreshold(float threshold)
        {
            _configValues[SILERO_VAD_THRESHOLD] = Math.Clamp(threshold, 0.05f, 0.95f).ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        public void SetWhisperReducedAudioContext(bool enabled)
        {
            _configValues[WHISPER_REDUCED_AUDIO_CTX] = enabled.ToString().ToLowerInvariant();
            SaveConfig();
        }

        // Audio capture: "exclude_self" (all system audio except this app, so TTS is not
        // transcribed back) or "device" (plain loopback of the default output device)
        public string GetAudioCaptureMode()
        {
            return GetValue(AUDIO_CAPTURE_MODE, "exclude_self").Trim().ToLowerInvariant();
        }

        // Whisper: encode clips up to 10s with a reduced audio context (much faster on short lines)
        public bool GetWhisperReducedAudioContext()
        {
            return !string.Equals(GetValue(WHISPER_REDUCED_AUDIO_CTX, "true").Trim(), "false", StringComparison.OrdinalIgnoreCase);
        }

        // Get Silero VAD speech probability threshold (0-1)
        public float GetSileroVadThreshold()
        {
            if (float.TryParse(GetValue(SILERO_VAD_THRESHOLD, "0.5"), NumberStyles.Any, CultureInfo.InvariantCulture, out float threshold))
            {
                return Math.Clamp(threshold, 0.05f, 0.95f);
            }
            return 0.5f;
        }

        // Set SilenceThreshold
        public void SetSilenceThreshold(string value)
        {
            if (float.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out float thresholdValue))
            {
                _configValues[SILENT_THRESHOLD] = thresholdValue.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                _configValues[SILENT_THRESHOLD] = value;
            }
            SaveConfig();
            Console.WriteLine($"Silence threshold set to: {value}");
        }

        // Set SilenceDurationMs
        public void SetSilenceDurationMs(string value)
        {
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int silenceDurationMs))
            {
                _configValues[SILENCE_DURATION_MS] = silenceDurationMs.ToString();
            }
            else
            {
                _configValues[SILENCE_DURATION_MS] = value;
            }
            SaveConfig();
            Console.WriteLine($"Silence duration set to: {value}");
        }

        // Set MaxBufferSamples
        public void SetMaxBufferSamples(string value)
        {
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int maxBufferSamples))
            {
                _configValues[MAX_BUFFER_SAMPLES] = maxBufferSamples.ToString();
            }
            else
            {
                _configValues[MAX_BUFFER_SAMPLES] = value;
            }
            SaveConfig();
            Console.WriteLine($"Max buffer samples set to: {value}");
        }

        // Get WhisperThreadCount (0 = auto/use all cores)
        public int GetWhisperThreadCount()
        {
            if (int.TryParse(GetValue(WHISPER_THREAD_COUNT, "0"), NumberStyles.Any, CultureInfo.InvariantCulture, out int threadCount))
            {
                return threadCount;
            }
            return 0; // 0 means auto
        }

        // Set WhisperThreadCount
        public void SetWhisperThreadCount(String value)
        {
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int threadCount))
            {
                _configValues[WHISPER_THREAD_COUNT] = threadCount.ToString();
            }
            else
            {
                _configValues[WHISPER_THREAD_COUNT] = value;
            }
            SaveConfig();
            Console.WriteLine($"Whisper thread count set to: {value}");
        }

        // Helper method to parse color from hex string
        private System.Windows.Media.Color ParseColor(string colorHex)
        {
            try
            {
                if (colorHex.StartsWith("#") && (colorHex.Length == 7 || colorHex.Length == 9))
                {
                    byte a = 255;
                    int startIndex = 1;

                    // If color includes alpha channel
                    if (colorHex.Length == 9)
                    {
                        a = Convert.ToByte(colorHex.Substring(1, 2), 16);
                        startIndex = 3;
                    }

                    byte r = Convert.ToByte(colorHex.Substring(startIndex, 2), 16);
                    byte g = Convert.ToByte(colorHex.Substring(startIndex + 2, 2), 16);
                    byte b = Convert.ToByte(colorHex.Substring(startIndex + 4, 2), 16);

                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing color '{colorHex}': {ex.Message}");
            }

            // Return default color if parsing fails
            return System.Windows.Media.Colors.White;
        }

        // Get selected screen index
        public int GetSelectedScreenIndex()
        {
            try
            {
                string value = GetValue(SELECTED_SCREEN_INDEX, "0");
                if (int.TryParse(value, out int index))
                {
                    return index;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting selected screen index: {ex.Message}");
            }
            return 0; // Default to first screen
        }

        // Set selected screen index
        public void SetSelectedScreenIndex(int index)
        {
            try
            {
                _configValues[SELECTED_SCREEN_INDEX] = index.ToString();
                SaveConfig();
                Console.WriteLine($"Selected screen index set to: {index}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error setting selected screen index: {ex.Message}");
            }
        }

        // Get Gemini API key
        public string GetGeminiApiKey()
        {
            return GetValue(GEMINI_API_KEY);
        }

        // Set Gemini API key
        public void SetGeminiApiKey(string apiKey)
        {
            _configValues[GEMINI_API_KEY] = apiKey;
            SaveConfig();
        }

        // Get Groq API key
        public string GetGroqApiKey()
        {
            return GetValue(GROQ_API_KEY);
        }

        // Set Gemini API key
        public void SetGroqApiKey(string apiKey)
        {
            _configValues[GROQ_API_KEY] = apiKey;
            SaveConfig();
        }

        // Hotkey function name -> (config key, default hotkey). "Toggle Exclude Regions" is a legacy alias.
        private static readonly Dictionary<string, (string ConfigKey, string Default)> _hotKeyEntries = new()
        {
            ["Start/Stop"] = (HOTKEY_START_STOP, "ALT+G"),
            ["Overlay"] = (HOTKEY_OVERLAY, "ALT+F"),
            ["ChatBox"] = (HOTKEY_CHATBOX, "ALT+C"),
            ["Select Area"] = (HOTKEY_SELECT_AREA, "ALT+Q"),
            ["Log"] = (HOTKEY_LOG, "ALT+L"),
            ["Setting"] = (HOTKEY_SETTING, "ALT+P"),
            ["Clear Areas"] = (HOTKEY_CLEAR_AREAS, "ALT+R"),
            ["Clear Selected Area"] = (HOTKEY_CLEAR_SELECTED_AREA, "ALT+H"),
            ["Show Area"] = (HOTKEY_SHOW_AREA, "ALT+B"),
            ["Area 1"] = (HOTKEY_AREA_1, "ALT+1"),
            ["Area 2"] = (HOTKEY_AREA_2, "ALT+2"),
            ["Area 3"] = (HOTKEY_AREA_3, "ALT+3"),
            ["Area 4"] = (HOTKEY_AREA_4, "ALT+4"),
            ["Area 5"] = (HOTKEY_AREA_5, "ALT+5"),
            ["Audio Service"] = (HOTKEY_AUDIO_SERVICE, "ALT+K"),
            ["Swap Languages"] = (HOTKEY_SWAP_LANGUAGES, "ALT+V"),
            ["Retry Translation"] = (HOTKEY_RETRY_TRANSLATION, "ALT+T"),
            ["Select Exclude Region"] = (HOTKEY_TOGGLE_EXCLUDE_REGIONS, "ALT+X"),
            ["Toggle Exclude Regions"] = (HOTKEY_TOGGLE_EXCLUDE_REGIONS, "ALT+X"),
        };

        // Set Hotkey (an empty string means the function has no hotkey)
        public void SetHotKey(string functionName, string hotKey)
        {
            if (!_hotKeyEntries.TryGetValue(functionName, out var entry))
            {
                Console.WriteLine($"Unknown hotkey function: {functionName}");
                return;
            }

            _configValues[entry.ConfigKey] = hotKey;
            SaveConfig();
            Console.WriteLine($"Saving {functionName} to hotkey {hotKey}");
        }

        // Get HotKey
        public string GetHotKey(string functionName)
        {
            return _hotKeyEntries.TryGetValue(functionName, out var entry)
                ? GetValue(entry.ConfigKey, entry.Default)
                : "";
        }

        // Get the built-in default hotkey of a function
        public string GetDefaultHotKey(string functionName)
        {
            return _hotKeyEntries.TryGetValue(functionName, out var entry) ? entry.Default : "";
        }

        // Restore every hotkey to its default, saving the config once. Gamepad hotkeys have no default and are cleared.
        public void ResetHotKeysToDefault()
        {
            foreach (var entry in _hotKeyEntries.Values)
            {
                _configValues[entry.ConfigKey] = entry.Default;
                _configValues[GamepadHotKeyConfigKey(entry.ConfigKey)] = "";
            }
            SaveConfig();
            Console.WriteLine("Hotkeys reset to defaults");
        }

        // Gamepad combo of a hotkey function is stored next to its keyboard hotkey, e.g. "gamepad_hotkey_start_stop"
        private static string GamepadHotKeyConfigKey(string hotKeyConfigKey) => "gamepad_" + hotKeyConfigKey;

        // Set gamepad hotkey (an empty string means the function has no gamepad combo)
        public void SetGamepadHotKey(string functionName, string combo)
        {
            if (!_hotKeyEntries.TryGetValue(functionName, out var entry))
            {
                Console.WriteLine($"Unknown hotkey function: {functionName}");
                return;
            }

            _configValues[GamepadHotKeyConfigKey(entry.ConfigKey)] = combo;
            SaveConfig();
            Console.WriteLine($"Saving {functionName} to gamepad hotkey {combo}");
        }

        public string GetGamepadHotKey(string functionName)
        {
            return _hotKeyEntries.TryGetValue(functionName, out var entry)
                ? GetValue(GamepadHotKeyConfigKey(entry.ConfigKey), "")
                : "";
        }

        // Get Mistral API key
        public string GetMistralApiKey()
        {
            return GetValue(MISTRAL_API_KEY);
        }

        // Set Mistral API key
        public void SetMistralApiKey(string apiKey)
        {
            _configValues[MISTRAL_API_KEY] = apiKey;
            SaveConfig();
        }

        // Get/Set Ollama URL
        public string GetOllamaUrl()
        {
            return GetValue(OLLAMA_URL, "http://localhost");
        }

        // Get/Set LM Studio URL
        public string GetLMStudioUrl()
        {
            return GetValue(LM_STUDIO_URL, "http://localhost");
        }

        public void SetOllamaUrl(string url)
        {
            _configValues[OLLAMA_URL] = url;
            SaveConfig();
        }

        // Get/Set Ollama Port
        public string GetOllamaPort()
        {
            return GetValue(OLLAMA_PORT, "11434");
        }

        public void SetOllamaPort(string port)
        {
            _configValues[OLLAMA_PORT] = port;
            SaveConfig();
        }

        // Get/Set Ollama Model
        public string GetOllamaModel()
        {
            return GetValue(OLLAMA_MODEL, "llama3"); // Default to llama3
        }

        public void SetOllamaModel(string model)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                _configValues[OLLAMA_MODEL] = model;
                SaveConfig();
                Console.WriteLine($"Ollama model set to: {model}");
            }
        }

        // Get/Set Ollama Temperature
        public float GetOllamaTemperature()
        {
            string val = GetValue(OLLAMA_TEMPERATURE, "0.1");
            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float result))
                return result;
            return 0.1f;
        }

        public void SetOllamaTemperature(float temperature)
        {
            _configValues[OLLAMA_TEMPERATURE] = temperature.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        // Get/Set Ollama Top P
        public float GetOllamaTopP()
        {
            string val = GetValue(OLLAMA_TOP_P, "0.9");
            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float result))
                return result;
            return 0.9f;
        }

        public void SetOllamaTopP(float topP)
        {
            _configValues[OLLAMA_TOP_P] = topP.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        // Get/Set Ollama Top K
        public int GetOllamaTopK()
        {
            string val = GetValue(OLLAMA_TOP_K, "40");
            if (int.TryParse(val, out int result))
                return result;
            return 40;
        }

        public void SetOllamaTopK(int topK)
        {
            _configValues[OLLAMA_TOP_K] = topK.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        // Get the full Ollama API endpoint
        public string GetOllamaApiEndpoint()
        {
            string url = GetOllamaUrl();
            string port = GetOllamaPort();

            // Ensure URL doesn't end with a slash
            if (url.EndsWith("/"))
            {
                url = url.Substring(0, url.Length - 1);
            }

            return $"{url}:{port}/api/generate";
        }

        public void SetLMStudioUrl(string url)
        {
            _configValues[LM_STUDIO_URL] = url;
            SaveConfig();
        }

        // Get/Set LMStudio Port
        public string GetLMStudioPort()
        {
            return GetValue(LM_STUDIO_PORT, "1234");
        }

        public void SetLMStudioPort(string port)
        {
            _configValues[LM_STUDIO_PORT] = port;
            SaveConfig();
        }

        // Get/Set LM Studio Model
        public string GetLMStudioModel()
        {
            return GetValue(LM_STUDIO_MODEL, "google/gemma-3-4b"); // Default to google/gemma-3-4b
        }

        public void SetLMStudioModel(string model)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                _configValues[LM_STUDIO_MODEL] = model;
                SaveConfig();
                Console.WriteLine($"LM Studio model set to: {model}");
            }
        }

        // Get the full Ollama API endpoint
        public string GetLMStudioApiEndpoint()
        {
            string url = GetLMStudioUrl();
            string port = GetLMStudioPort();

            // Ensure URL doesn't end with a slash
            if (url.EndsWith("/"))
            {
                url = url.Substring(0, url.Length - 1);
            }

            return $"{url}:{port}/v1/chat/completions";
        }

        // Get current translation service
        public string GetCurrentTranslationService()
        {
            return _currentTranslationService;
        }

        // Set current translation service
        public void SetTranslationService(string service)
        {
            if (service == "Gemini" || service == "Ollama" || service == "ChatGPT" || service == "Google Translate" || service == "Yandex" || service == "Mistral" || service == "LM Studio" || service == "Microsoft" || service == "Groq" || service == "Custom API" || service == FirefoxTranslationService.ServiceName)
            {
                // The offline engine holds its models in memory; free them when another service is chosen
                if (service != FirefoxTranslationService.ServiceName)
                    FirefoxTranslationService.Unload();
                _currentTranslationService = service;
                _configValues[TRANSLATION_SERVICE] = service;
                SaveConfig();
                Console.WriteLine($"Translation service set to {service}");
            }
        }

        // Get current OCR method
        public string GetOcrMethod()
        {
            string ocrMethod = GetValue(OCR_METHOD, "OneOCR"); // Default to OneOCR if not set
            // Migrate legacy third-party OCR engines (removed) to OneOCR
            if (ocrMethod == "EasyOCR" || ocrMethod == "PaddleOCR" || ocrMethod == "RapidOCR")
            {
                Console.WriteLine($"ConfigManager.GetOcrMethod() migrating legacy '{ocrMethod}' to 'OneOCR'");
                _configValues[OCR_METHOD] = "OneOCR";
                SaveConfig();
                ocrMethod = "OneOCR";
            }
            Console.WriteLine($"ConfigManager.GetOcrMethod() returning: '{ocrMethod}'");
            return ocrMethod;
        }

        // Set current OCR method
        public void SetOcrMethod(string method)
        {
            Console.WriteLine($"ConfigManager.SetOcrMethod called with method: {method}");
            if (method == "Windows OCR" || method == "OneOCR")
            {
                _configValues[OCR_METHOD] = method;
                SaveConfig();
                Console.WriteLine($"OCR method set to {method} and saved to config");
            }
            else
            {
                // Migrate legacy third-party OCR (EasyOCR, PaddleOCR, RapidOCR) to OneOCR
                Console.WriteLine($"WARNING: OCR method '{method}' is no longer supported. Falling back to OneOCR.");
                _configValues[OCR_METHOD] = "OneOCR";
                SaveConfig();
            }
        }

        public string GetDefaultServicePrompt(string service)
        {
            if (service == "Gemini")
            {
                return defaultGeminiPrompt;
            }
            else if (service == "ChatGPT")
            {
                return defaultChatGptPrompt;
            }
            else if (service == "Mistral")
            {
                return defaultMistralPrompt;
            }
            else if (service == "Ollama")
            {
                return defaultOllamaPrompt;
            }
            else if (service == "LM Studio")
            {
                return defaultLMStudioPrompt;
            }
            else if (service == "Custom API")
            {
                return defaultCustomApiPrompt;
            }
            else if (service == "Groq")
            {
                return defaultGroqPrompt;
            }
            else
            {
                return "";
            }
        }


        // Create service-specific config files if they don't exist
        private void EnsureServiceConfigFilesExist()
        {
            try
            {
                // Check and create Gemini config file
                if (!File.Exists(_geminiConfigFilePath))
                {
                    string geminiContent = $"<llm_prompt_multi_start>\n{defaultGeminiPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_geminiConfigFilePath, geminiContent);
                    // Console.WriteLine("Created default Gemini config file");
                }

                // Check and create Gemini config file
                if (!File.Exists(_groqConfigFilePath))
                {
                    string groqContent = $"<llm_prompt_multi_start>\n{defaultGroqPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_groqConfigFilePath, groqContent);
                    // Console.WriteLine("Created default Groq config file");
                }

                // Check and create Mistral config file
                if (!File.Exists(_mistralConfigFilePath))
                {
                    string mistralContent = $"<llm_prompt_multi_start>\n{defaultMistralPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_mistralConfigFilePath, mistralContent);
                    // Console.WriteLine("Created default Mistral config file");
                }

                // Check and create Ollama config file
                if (!File.Exists(_ollamaConfigFilePath))
                {
                    string ollamaContent = $"<llm_prompt_multi_start>\n{defaultOllamaPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_ollamaConfigFilePath, ollamaContent);
                    // Console.WriteLine("Created default Ollama config file");
                }

                if (!File.Exists(_lmstudioConfigFilePath))
                {
                    string lmstudioContent = $"<llm_prompt_multi_start>\n{defaultLMStudioPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_lmstudioConfigFilePath, lmstudioContent);
                    // Console.WriteLine("Created default LM Studio config file");
                }

                // Check and create ChatGPT config file
                if (!File.Exists(_chatgptConfigFilePath))
                {
                    string chatgptContent = $"<llm_prompt_multi_start>\n{defaultChatGptPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_chatgptConfigFilePath, chatgptContent);
                    // Console.WriteLine("Created default ChatGPT config file");
                }

                // Check and create Custom Api config file
                if (!File.Exists(_customApiConfigFilePath))
                {
                    string customApiContent = $"<llm_prompt_multi_start>\n{defaultCustomApiPrompt}\n<llm_prompt_multi_end>";
                    File.WriteAllText(_customApiConfigFilePath, customApiContent);
                    // Console.WriteLine("Created default Custom Api config file");
                }

                // Google Translate doesn't use prompts, so no need to create config file
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error ensuring service config files: {ex.Message}");
            }
        }

        // Get LLM Prompt from the current translation service
        public string GetLlmPrompt()
        {
            return GetServicePrompt(_currentTranslationService);
        }

        // Get prompt for specific translation service
        public string GetServicePrompt(string service)
        {
            // Google Translate/Yandex/Firefox Translations don't use prompts
            if (service == "Google Translate" || service == "Yandex" || service == FirefoxTranslationService.ServiceName)
            {
                return "";
            }

            string filePath;

            switch (service)
            {
                case "Gemini":
                    filePath = _geminiConfigFilePath;
                    break;
                case "Ollama":
                    filePath = _ollamaConfigFilePath;
                    break;
                case "LM Studio":
                    filePath = _lmstudioConfigFilePath;
                    break;
                case "ChatGPT":
                    filePath = _chatgptConfigFilePath;
                    break;
                case "Mistral":
                    filePath = _mistralConfigFilePath;
                    break;
                case "Groq":
                    filePath = _groqConfigFilePath;
                    break;
                case "Custom API":
                    filePath = _customApiConfigFilePath;
                    break;
                default:
                    filePath = _geminiConfigFilePath;
                    break;
            }

            try
            {
                if (File.Exists(filePath))
                {
                    string content = File.ReadAllText(filePath);

                    // Extract prompt text using regex
                    string pattern = @"<llm_prompt_multi_start>(.*?)<llm_prompt_multi_end>";
                    Match match = Regex.Match(content, pattern, RegexOptions.Singleline);

                    if (match.Success && match.Groups.Count >= 2)
                    {
                        return match.Groups[1].Value.Trim();
                    }
                }

                // Return default prompt if file doesn't exist or prompt not found
                return "You are a translator. Translate the text I'll provide into English. Keep it simple and conversational.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error reading service prompt: {ex.Message}");
                return "Error loading prompt";
            }
        }

        // Save prompt for specific translation service
        public bool SaveServicePrompt(string service, string prompt)
        {
            // Google Translate/Yandex/Firefox Translations don't use prompts
            if (service == "Google Translate" || service == "Yandex" || service == FirefoxTranslationService.ServiceName)
            {
                return true;
            }

            string filePath;

            switch (service)
            {
                case "Gemini":
                    filePath = _geminiConfigFilePath;
                    break;
                case "Ollama":
                    filePath = _ollamaConfigFilePath;
                    break;
                case "LM Studio":
                    filePath = _lmstudioConfigFilePath;
                    break;
                case "ChatGPT":
                    filePath = _chatgptConfigFilePath;
                    break;
                case "Mistral":
                    filePath = _mistralConfigFilePath;
                    break;
                case "Groq":
                    filePath = _groqConfigFilePath;
                    break;
                case "Custom API":
                    filePath = _customApiConfigFilePath;
                    break;
                default:
                    filePath = _geminiConfigFilePath;
                    break;
            }

            try
            {
                string content = $"<llm_prompt_multi_start>\n{prompt}\n<llm_prompt_multi_end>";
                File.WriteAllText(filePath, content);
                Console.WriteLine($"Saved {service} prompt ({prompt.Length} chars)");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving service prompt: {ex.Message}");
                return false;
            }
        }

        // Check if auto sizing text blocks is enabled
        public bool IsAutoSizeTextBlocksEnabled()
        {
            string value = GetValue(AUTO_SIZE_TEXT_BLOCKS, "true");
            return value.ToLower() == "true";
        }

        public bool IsDarkModeEnabled()
        {
            string value = GetValue(DARK_MODE, "false");
            return value.ToLower() == "true";
        }

        public void SetDarkModeEnabled(bool value)
        {
            SetValue(DARK_MODE, value ? "true" : "false");
        }

        // Get similary threshold
        public double GetTextSimilarThreshold()
        {
            string value = GetValue(TEXTSIMILAR_THRESHOLD, "0.75");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double textSimilar))
            {
                return textSimilar;
            }
            return 0.75;
        }

        // Get custom API key
        public string GetCustomApiKey()
        {
            return GetValue(CUSTOM_API_KEY, "");
        }

        // Set custom API key
        public void SetCustomApiKey(string apiKey)
        {
            _configValues[CUSTOM_API_KEY] = apiKey;
            SaveConfig();
        }

        // Get custom API url
        public string GetCustomApiUrl()
        {
            return GetValue(CUSTOM_API_URL, "");
        }

        // Set custom API url
        public void SetCustomApiUrl(string url)
        {
            _configValues[CUSTOM_API_URL] = url;
            SaveConfig();
        }

        // Get custom API model
        public string GetCustomApiModel()
        {
            return GetValue(CUSTOM_API_MODEL, "");
        }

        // Set custom API model
        public void SetCustomApiModel(string model)
        {
            _configValues[CUSTOM_API_MODEL] = model;
            SaveConfig();
        }

        // Set auto translate enabled
        public void SetTextSimilarThreshold(string threshold)
        {
            if (double.TryParse(threshold, NumberStyles.Any, CultureInfo.InvariantCulture, out double thresholdValue))
            {
                _configValues[TEXTSIMILAR_THRESHOLD] = thresholdValue.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                _configValues[TEXTSIMILAR_THRESHOLD] = threshold;
            }
            SaveConfig();
            Console.WriteLine($"Text similar threshold set to: {threshold}");
        }

        // Check if show icon signal is enabled
        public bool IsShowIconSignalEnabled()
        {
            string value = GetValue(SHOW_ICON_SIGNAL, "true");
            return value.ToLower() == "true";
        }

        // Set Show Icon Signal
        public void SetShowIconSignal(bool enabled)
        {
            _configValues[SHOW_ICON_SIGNAL] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Show icon signal enabled: {enabled}");
        }

        // Check if HDR support is enabled
        public bool IsHDRSupportEnabled()
        {
            string value = GetValue(HDR_SUPPORT, "false");
            return value.ToLower() == "true";
        }

        // Set HDR support
        public void SetHDRSupportEnabled(bool enabled)
        {
            _configValues[HDR_SUPPORT] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"HDR support enabled: {enabled}");
        }

        // Text color filter: before OCR keep only pixels close to the subtitle color (removes faint watermarks)
        public const int DEFAULT_TEXT_COLOR_FILTER_TOLERANCE = 60;

        public bool IsTextColorFilterEnabled()
        {
            return GetValue(TEXT_COLOR_FILTER_ENABLED, "false").ToLower() == "true";
        }

        public void SetTextColorFilterEnabled(bool enabled)
        {
            _configValues[TEXT_COLOR_FILTER_ENABLED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Text color filter enabled: {enabled}");
        }

        public System.Drawing.Color GetTextColorFilterColor()
        {
            return TextColorFilter.TryParseColor(GetValue(TEXT_COLOR_FILTER_COLOR, "#FFFFFF"), out var color)
                ? color
                : System.Drawing.Color.White;
        }

        public void SetTextColorFilterColor(System.Drawing.Color color)
        {
            _configValues[TEXT_COLOR_FILTER_COLOR] = TextColorFilter.ToHex(color);
            SaveConfig();
            Console.WriteLine($"Text color filter color set to: {TextColorFilter.ToHex(color)}");
        }

        public int GetTextColorFilterTolerance()
        {
            string value = GetValue(TEXT_COLOR_FILTER_TOLERANCE, DEFAULT_TEXT_COLOR_FILTER_TOLERANCE.ToString(CultureInfo.InvariantCulture));
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tolerance) && tolerance >= 0 && tolerance <= 255)
                return tolerance;
            return DEFAULT_TEXT_COLOR_FILTER_TOLERANCE;
        }

        public void SetTextColorFilterTolerance(int value)
        {
            if (value < 0 || value > 255)
                return;
            _configValues[TEXT_COLOR_FILTER_TOLERANCE] = value.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
            Console.WriteLine($"Text color filter tolerance set to: {value}");
        }

        // Check if need show quick start
        public bool IsNeedShowQuickStart()
        {
            string value = GetValue(SHOW_QUICK_START, "true");
            return value.ToLower() == "true";
        }

        // Set whether the quick start guide should be shown
        public void SetNeedShowQuickStart(bool enabled)
        {
            _configValues[SHOW_QUICK_START] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Show quick start: {enabled}");
        }

        // One-time onboarding tips that were already shown, stored as a comma-separated list of tip IDs
        public bool IsOnboardingTipShown(string tipId)
        {
            return GetValue(ONBOARDING_TIPS_SHOWN, "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(tipId);
        }

        public void MarkOnboardingTipShown(string tipId)
        {
            if (IsOnboardingTipShown(tipId))
                return;

            string current = GetValue(ONBOARDING_TIPS_SHOWN, "");
            _configValues[ONBOARDING_TIPS_SHOWN] = string.IsNullOrEmpty(current) ? tipId : $"{current},{tipId}";
            SaveConfig();
        }

        // Check if auto translate is enabled
        public bool IsAutoTranslateEnabled()
        {
            string value = GetValue(AUTO_TRANSLATE_ENABLED, "true");
            return value.ToLower() == "true";
        }

        // Set auto translate enabled
        public void SetAutoTranslateEnabled(bool enabled)
        {
            _configValues[AUTO_TRANSLATE_ENABLED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Auto translate enabled: {enabled}");
        }

        // Check if show translation is enabled (display translated text on screen)
        public bool IsShowTranslationEnabled()
        {
            string value = GetValue(SHOW_TRANSLATION_ENABLED, "true");
            return value.ToLower() == "true";
        }

        // Set show translation enabled
        public void SetShowTranslationEnabled(bool enabled)
        {
            _configValues[SHOW_TRANSLATION_ENABLED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Show translation enabled: {enabled}");
        }

        // Get ChatBox font family
        public string GetChatBoxFontFamily()
        {
            return GetValue(CHATBOX_FONT_FAMILY, "Segoe UI");
        }

        // Get ChatBox font size
        public double GetChatBoxFontSize()
        {
            string value = GetValue(CHATBOX_FONT_SIZE, "14");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double fontSize) && fontSize > 0)
            {
                return fontSize;
            }
            return 14; // Default font size
        }

        // Get ChatBox font color
        public System.Windows.Media.Color GetChatBoxFontColor()
        {
            string value = GetValue(CHATBOX_FONT_COLOR, "#FFFFFFFF"); // Default: White
            try
            {
                if (value.StartsWith("#") && value.Length >= 7)
                {
                    byte a = 255; // Default alpha is fully opaque

                    // Parse alpha if provided (#AARRGGBB format)
                    if (value.Length >= 9)
                    {
                        a = byte.Parse(value.Substring(1, 2), System.Globalization.NumberStyles.HexNumber);
                    }

                    // Parse RGB values
                    int offset = value.Length >= 9 ? 3 : 1;
                    byte r = byte.Parse(value.Substring(offset, 2), System.Globalization.NumberStyles.HexNumber);
                    byte g = byte.Parse(value.Substring(offset + 2, 2), System.Globalization.NumberStyles.HexNumber);
                    byte b = byte.Parse(value.Substring(offset + 4, 2), System.Globalization.NumberStyles.HexNumber);

                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing ChatBox font color: {ex.Message}");
            }

            // Return default color if parsing fails
            return System.Windows.Media.Colors.White;
        }

        // Get ChatBox background color
        public System.Windows.Media.Color GetChatBoxBackgroundColor()
        {
            string value = GetValue(CHATBOX_BACKGROUND_COLOR, "#80000000"); // Default: Semi-transparent black
            try
            {
                if (value.StartsWith("#") && value.Length >= 7)
                {
                    byte a = 255; // Default alpha is fully opaque

                    // Parse alpha if provided (#AARRGGBB format)
                    if (value.Length >= 9)
                    {
                        a = byte.Parse(value.Substring(1, 2), System.Globalization.NumberStyles.HexNumber);
                    }

                    // Parse RGB values
                    int offset = value.Length >= 9 ? 3 : 1;
                    byte r = byte.Parse(value.Substring(offset, 2), System.Globalization.NumberStyles.HexNumber);
                    byte g = byte.Parse(value.Substring(offset + 2, 2), System.Globalization.NumberStyles.HexNumber);
                    byte b = byte.Parse(value.Substring(offset + 4, 2), System.Globalization.NumberStyles.HexNumber);

                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing ChatBox background color: {ex.Message}");
            }

            // Return default color if parsing fails
            return System.Windows.Media.Color.FromArgb(128, 0, 0, 0);
        }

        // Get ChatBox window opacity (0.1 to 1.0)
        public double GetChatBoxWindowOpacity()
        {
            string value = GetValue(CHATBOX_WINDOW_OPACITY, "1.0"); // Default: 100% opacity
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double opacity))
            {
                // Ensure minimum 10% opacity so window never disappears completely
                return Math.Max(0.1, Math.Min(1.0, opacity));
            }
            return 1.0; // Default opacity
        }

        // Get ChatBox background opacity (0.0 to 1.0)
        public double GetChatBoxBackgroundOpacity()
        {
            string value = GetValue(CHATBOX_BACKGROUND_OPACITY, "0.5"); // Default: 50% opacity
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double opacity) && opacity >= 0 && opacity <= 1)
            {
                return opacity;
            }
            return 0.5; // Default opacity
        }

        // Get Original Text color
        public System.Windows.Media.Color GetOriginalTextColor()
        {
            string value = GetValue(CHATBOX_ORIGINAL_TEXT_COLOR, "#FFF8E0A0"); // Default: Light gold
            try
            {
                if (value.StartsWith("#") && value.Length >= 7)
                {
                    byte a = 255; // Default alpha is fully opaque

                    // Parse alpha if provided (#AARRGGBB format)
                    if (value.Length >= 9)
                    {
                        a = byte.Parse(value.Substring(1, 2), System.Globalization.NumberStyles.HexNumber);
                    }

                    // Parse RGB values
                    int offset = value.Length >= 9 ? 3 : 1;
                    byte r = byte.Parse(value.Substring(offset, 2), System.Globalization.NumberStyles.HexNumber);
                    byte g = byte.Parse(value.Substring(offset + 2, 2), System.Globalization.NumberStyles.HexNumber);
                    byte b = byte.Parse(value.Substring(offset + 4, 2), System.Globalization.NumberStyles.HexNumber);

                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing Original Text color: {ex.Message}");
            }

            // Return default color if parsing fails
            return System.Windows.Media.Colors.LightGoldenrodYellow;
        }

        // Get Translated Text color
        public System.Windows.Media.Color GetTranslatedTextColor()
        {
            string value = GetValue(CHATBOX_TRANSLATED_TEXT_COLOR, "#FFFFFFFF"); // Default: White
            try
            {
                if (value.StartsWith("#") && value.Length >= 7)
                {
                    byte a = 255; // Default alpha is fully opaque

                    // Parse alpha if provided (#AARRGGBB format)
                    if (value.Length >= 9)
                    {
                        a = byte.Parse(value.Substring(1, 2), System.Globalization.NumberStyles.HexNumber);
                    }

                    // Parse RGB values
                    int offset = value.Length >= 9 ? 3 : 1;
                    byte r = byte.Parse(value.Substring(offset, 2), System.Globalization.NumberStyles.HexNumber);
                    byte g = byte.Parse(value.Substring(offset + 2, 2), System.Globalization.NumberStyles.HexNumber);
                    byte b = byte.Parse(value.Substring(offset + 4, 2), System.Globalization.NumberStyles.HexNumber);

                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing Translated Text color: {ex.Message}");
            }

            // Return default color if parsing fails
            return System.Windows.Media.Colors.White;
        }

        // Get Text Outline color
        public System.Windows.Media.Color GetTextOutlineColor()
        {
            string value = GetValue(CHATBOX_TEXT_OUTLINE_COLOR, "#FF000000"); // Default: Black
            try
            {
                if (value.StartsWith("#") && value.Length >= 7)
                {
                    byte a = 255; // Default alpha is fully opaque

                    // Parse alpha if provided (#AARRGGBB format)
                    if (value.Length >= 9)
                    {
                        a = byte.Parse(value.Substring(1, 2), System.Globalization.NumberStyles.HexNumber);
                    }

                    // Parse RGB values
                    int offset = value.Length >= 9 ? 3 : 1;
                    byte r = byte.Parse(value.Substring(offset, 2), System.Globalization.NumberStyles.HexNumber);
                    byte g = byte.Parse(value.Substring(offset + 2, 2), System.Globalization.NumberStyles.HexNumber);
                    byte b = byte.Parse(value.Substring(offset + 4, 2), System.Globalization.NumberStyles.HexNumber);

                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error parsing Text Outline color: {ex.Message}");
            }

            // Return default color if parsing fails
            return System.Windows.Media.Colors.Black;
        }

        // Get ChatBox history size
        public int GetChatBoxHistorySize()
        {
            string value = GetValue(CHATBOX_LINES_OF_HISTORY, "20"); // Default: 20 entries
            if (int.TryParse(value, out int historySize) && historySize > 0)
            {
                return historySize;
            }
            return 20; // Default history size
        }

        // Get min ChatBox text size
        public int GetChatBoxMinTextSize()
        {
            string value = GetValue(CHATBOX_MIN_TEXT_SIZE, "2"); // Default: 2 characters
            if (int.TryParse(value, out int minSize) && minSize >= 0)
            {
                return minSize;
            }
            return 2; // Default min size
        }

        // Get ChatBox text alignment (Left, Center, Right, Justify)
        public System.Windows.TextAlignment GetChatBoxTextAlignment()
        {
            string value = GetValue(CHATBOX_TEXT_ALIGNMENT, "Left");
            if (System.Enum.TryParse(value, out System.Windows.TextAlignment alignment))
            {
                return alignment;
            }
            return System.Windows.TextAlignment.Left;
        }

        // Set min ChatBox text size
        public void SetChatBoxMinTextSize(int value)
        {
            if (value >= 0)
            {
                _configValues[CHATBOX_MIN_TEXT_SIZE] = value.ToString();
                SaveConfig();
                Console.WriteLine($"Min ChatBox text size set to: {value}");
            }
        }

        // Get/Set translation context settings
        public int GetMaxContextPieces()
        {
            string value = GetValue(MAX_CONTEXT_PIECES, "3"); // Default: 3 pieces
            if (int.TryParse(value, out int maxContextPieces) && maxContextPieces >= 0)
            {
                return maxContextPieces;
            }
            return 3; // Default: 3 context pieces
        }

        public void SetMaxContextPieces(int value)
        {
            if (value >= 0)
            {
                _configValues[MAX_CONTEXT_PIECES] = value.ToString();
                SaveConfig();
                Console.WriteLine($"Max context pieces set to: {value}");
            }
        }

        public int GetMinContextSize()
        {
            string value = GetValue(MIN_CONTEXT_SIZE, "20"); // Default: 20 characters
            if (int.TryParse(value, out int minContextSize) && minContextSize >= 0)
            {
                return minContextSize;
            }
            return 20; // Default: 20 characters
        }

        public void SetMinContextSize(int value)
        {
            if (value >= 0)
            {
                _configValues[MIN_CONTEXT_SIZE] = value.ToString();
                SaveConfig();
                Console.WriteLine($"Min context size set to: {value}");
            }
        }

        // Get/Set game info
        public string GetGameInfo()
        {
            return GetValue(GAME_INFO, "");
        }

        public void SetGameInfo(string gameInfo)
        {
            _configValues[GAME_INFO] = gameInfo;
            SaveConfig();
            Console.WriteLine($"Game info set to: {gameInfo}");
        }

        // Get/Set minimum text fragment size
        public int GetMinTextFragmentSize()
        {
            string value = GetValue(MIN_TEXT_FRAGMENT_SIZE, "2"); // Default: 2 characters
            if (int.TryParse(value, out int minSize) && minSize >= 0)
            {
                return minSize;
            }
            return 2; // Default: 2 characters
        }

        public void SetMinTextFragmentSize(int value)
        {
            if (value >= 0)
            {
                _configValues[MIN_TEXT_FRAGMENT_SIZE] = value.ToString();
                SaveConfig();
                Console.WriteLine($"Minimum text fragment size set to: {value}");
            }
        }

        // Get/Set audio processing model
        public string GetAudioProcessingModel()
        {
            return GetValue(AUDIO_PROCESSING_MODEL, "ggml-tiny");
        }

        public void SetAudioProcessingModel(string model)
        {
            _configValues[AUDIO_PROCESSING_MODEL] = model;
            SaveConfig();
            Console.WriteLine($"Audio processing model set to: {model}");
        }

        // Get/Set FunASR (SenseVoice) model — folder name under AudioModel/FunASR
        public string GetFunAsrModel()
        {
            return GetValue(FUNASR_MODEL, "");
        }

        public void SetFunAsrModel(string model)
        {
            _configValues[FUNASR_MODEL] = model;
            SaveConfig();
            Console.WriteLine($"FunASR model set to: {model}");
        }

        // Get/Set FunASR language hint: "auto" (default) or a specific language code (ja/en/zh/ko/yue).
        // When "auto", SenseVoice auto-detects; a specific hint improves accuracy significantly.
        public string GetFunAsrLanguage()
        {
            return GetValue(FUNASR_LANGUAGE, "auto");
        }

        public void SetFunAsrLanguage(string language)
        {
            _configValues[FUNASR_LANGUAGE] = language;
            SaveConfig();
            Console.WriteLine($"FunASR language set to: {language}");
        }

        // Get/Set FunASR model precision: "fp32" (default, more accurate, slower) or "int8" (faster).
        public string GetFunAsrModelPrecision()
        {
            string v = GetValue(FUNASR_MODEL_PRECISION, "fp32");
            return string.Equals(v, "int8", StringComparison.OrdinalIgnoreCase) ? "int8" : "fp32";
        }

        public void SetFunAsrModelPrecision(string precision)
        {
            _configValues[FUNASR_MODEL_PRECISION] = string.Equals(precision, "int8", StringComparison.OrdinalIgnoreCase) ? "int8" : "fp32";
            SaveConfig();
            Console.WriteLine($"FunASR model precision set to: {_configValues[FUNASR_MODEL_PRECISION]}");
        }

        // Get/Set Whisper runtime (cpu, cuda, vulkan)
        public string GetWhisperRuntime()
        {
            return GetValue(WHISPER_RUNTIME, "cpu");
        }

        public void SetWhisperRuntime(string runtime)
        {
            _configValues[WHISPER_RUNTIME] = runtime.ToLower();
            SaveConfig();
            Console.WriteLine($"Whisper runtime set to: {runtime}");
        }

        // Get/Set force update prompt
        public int GetForceUpdatePrompt()
        {
            string value = GetValue(FORCE_UPDATE_PROMPT, "0"); // Default: 0
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int forceupdateprompt) && forceupdateprompt >= 0)
            {
                return forceupdateprompt;
            }
            return 0;
        }

        public void SetForceUpdatePrompt(int value)
        {
            if (value >= 0)
            {
                _configValues[FORCE_UPDATE_PROMPT] = value.ToString(CultureInfo.InvariantCulture);
                SaveConfig();
                Console.WriteLine($"Force update prompt set to: {value}");
            }
        }

        // Get/Set minimum letter confidence
        public double GetMinLetterConfidence()
        {
            string value = GetValue(MIN_LETTER_CONFIDENCE, "0.1"); // Default: 0.1 (10%)
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double minConfidence) && minConfidence >= 0 && minConfidence <= 1)
            {
                return minConfidence;
            }
            return 0.1; // Default: 0.1 (10%)
        }

        public void SetMinLetterConfidence(double value)
        {
            if (value >= 0 && value <= 1)
            {
                _configValues[MIN_LETTER_CONFIDENCE] = value.ToString(CultureInfo.InvariantCulture);
                SaveConfig();
                Console.WriteLine($"Minimum letter confidence set to: {value}");
            }
            else
            {
                Console.WriteLine($"Invalid minimum letter confidence: {value}. Must be between 0 and 1.");
            }
        }

        // Get/Set minimum line confidence
        public double GetMinLineConfidence()
        {
            string value = GetValue(MIN_LINE_CONFIDENCE, "0.2"); // Default: 0.2 (20%)
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double minConfidence) && minConfidence >= 0 && minConfidence <= 1)
            {
                return minConfidence;
            }
            return 0.2; // Default: 0.2 (20%)
        }

        public void SetMinLineConfidence(double value)
        {
            if (value >= 0 && value <= 1)
            {
                _configValues[MIN_LINE_CONFIDENCE] = value.ToString(CultureInfo.InvariantCulture);
                SaveConfig();
                Console.WriteLine($"Minimum line confidence set to: {value}");
            }
            else
            {
                Console.WriteLine($"Invalid minimum line confidence: {value}. Must be between 0 and 1.");
            }
        }

        // Get/Set source language
        // Google Translate code (see LanguageCatalog) or "auto"; codes saved by older versions (ch_sim, he, ...) are converted
        public string GetSourceLanguage()
        {
            return LanguageCatalog.Normalize(GetValue(SOURCE_LANGUAGE, "ja"), "ja", allowAuto: true); // Default to Japanese
        }

        public void SetSourceLanguage(string language)
        {
            if (!string.IsNullOrWhiteSpace(language))
            {
                _configValues[SOURCE_LANGUAGE] = language;
                SaveConfig();
                Console.WriteLine($"Source language set to: {language}");
            }
        }

        // Get/Set language interface
        public string GetLanguageInterface()
        {
            return GetValue(LANGUAGE_INTERFACE, "en"); // Default to English
        }

        public void SetLanguageInterface(string language)
        {
            if (!string.IsNullOrWhiteSpace(language))
            {
                _configValues[LANGUAGE_INTERFACE] = language;
                SaveConfig();
                Console.WriteLine($"Language interface set to: {language}");
            }
        }

        // Get/Set target language
        // Google Translate code (see LanguageCatalog); never "auto"
        public string GetTargetLanguage()
        {
            return LanguageCatalog.Normalize(GetValue(TARGET_LANGUAGE, "en"), "en", allowAuto: false); // Default to English
        }

        public void SetTargetLanguage(string language)
        {
            if (!string.IsNullOrWhiteSpace(language))
            {
                _configValues[TARGET_LANGUAGE] = language;
                SaveConfig();
                Console.WriteLine($"Target language set to: {language}");
            }
        }

        public bool IsAutoSetOverlayBackground()
        {
            string value = GetValue(IS_AUTO_SET_OVERLAY_BACKGROUND, "true");
            return value.ToLower() == "true";
        }

        public void SetAutoSetOverlayBackground(bool enabled)
        {
            _configValues[IS_AUTO_SET_OVERLAY_BACKGROUND] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Auto Set Overlay Background enabled: {enabled}");
        }

        public bool IsAutoMergeOverlappingTextEnabled()
        {
            string value = GetValue(AUTO_MERGE_OVERLAPPING_TEXT, "true");
            return value.ToLower() == "true";
        }

        public void SetAutoMergeOverlappingText(bool enabled)
        {
            _configValues[AUTO_MERGE_OVERLAPPING_TEXT] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Auto Merge Overlapping Text enabled: {enabled}");
        }

        //Get/Set AutoOCR
        public bool IsAutoOCREnabled()
        {

            string value = GetValue(AUTO_OCR, "true");
            return value.ToLower() == "true";
        }
        public void SetAutoOCR(bool enabled)
        {
            _configValues[AUTO_OCR] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Auto OCR enabled: {enabled}");
        }

        // Get/Set TTS enabled
        public bool IsTtsEnabled()
        {
            string value = GetValue(TTS_ENABLED, "false");
            return value.ToLower() == "true";
        }

        public void SetTtsEnabled(bool enabled)
        {
            _configValues[TTS_ENABLED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"TTS enabled: {enabled}");
        }

        // Get/Set exclude character name
        public bool IsExcludeCharacterNameEnabled()
        {
            string value = GetValue(EXCLUDE_CHARACTER_NAME, "false");
            return value.ToLower() == "true";
        }

        public void SetExcludeCharacterName(bool enabled)
        {
            _configValues[EXCLUDE_CHARACTER_NAME] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"exclude character name enabled: {enabled}");
        }

        // Get/Set auto clear chatbox history
        public bool IsAutoClearChatboxHistoryEnabled()
        {
            string value = GetValue(AUTO_CLEAR_CHAT_HISTORY, "false");
            return value.ToLower() == "true";
        }

        public void SetAutoClearChatboxHistory(bool enabled)
        {
            _configValues[AUTO_CLEAR_CHAT_HISTORY] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Auto clear chatbox history enabled: {enabled}");
        }

        // Get/Set auto clear chat timeout (in seconds, 0 = disabled)
        public int GetAutoClearChatTimeout()
        {
            string value = GetValue(AUTO_CLEAR_CHAT_TIMEOUT, "30");
            if (int.TryParse(value, out int result))
            {
                return Math.Max(0, Math.Min(60, result));
            }
            return 30; // Default to 30 seconds
        }

        public void SetAutoClearChatTimeout(int seconds)
        {
            int clampedValue = Math.Max(0, Math.Min(60, seconds));
            _configValues[AUTO_CLEAR_CHAT_TIMEOUT] = clampedValue.ToString();
            SaveConfig();
            Console.WriteLine($"Auto clear chat timeout set to: {clampedValue} seconds");
        }

        // Get/Set chatbox recreate-on-show behavior
        public bool IsChatboxRecreateOnShowEnabled()
        {
            string value = GetValue(CHATBOX_RECREATE_ON_SHOW, "false");
            return value.ToLower() == "true";
        }

        public void SetChatboxRecreateOnShow(bool enabled)
        {
            _configValues[CHATBOX_RECREATE_ON_SHOW] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Chatbox recreate on show enabled: {enabled}");
        }

        // Get/Set chatbox position
        public double GetChatboxPositionLeft()
        {
            string value = GetValue(CHATBOX_POSITION_LEFT, "0");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double left))
            {
                return left;
            }
            return 0;
        }

        public void SetChatboxPositionLeft(double left)
        {
            _configValues[CHATBOX_POSITION_LEFT] = left.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        public double GetChatboxPositionTop()
        {
            string value = GetValue(CHATBOX_POSITION_TOP, "0");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double top))
            {
                return top;
            }
            return 0;
        }

        public void SetChatboxPositionTop(double top)
        {
            _configValues[CHATBOX_POSITION_TOP] = top.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        public double GetChatboxPositionWidth()
        {
            string value = GetValue(CHATBOX_POSITION_WIDTH, "400");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double width))
            {
                return Math.Max(200, width); // Minimum width
            }
            return 400;
        }

        public void SetChatboxPositionWidth(double width)
        {
            _configValues[CHATBOX_POSITION_WIDTH] = width.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        public double GetChatboxPositionHeight()
        {
            string value = GetValue(CHATBOX_POSITION_HEIGHT, "300");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double height))
            {
                return Math.Max(150, height); // Minimum height
            }
            return 300;
        }

        public void SetChatboxPositionHeight(double height)
        {
            _configValues[CHATBOX_POSITION_HEIGHT] = height.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        // ChatBox rect in physical screen pixels. Under PerMonitorV2 WPF's Left/Top depend on the
        // DPI of the monitor the window is on, so they put a ChatBox saved on a monitor with
        // another scale back in the wrong place; restoring uses this rect instead.
        public bool TryGetChatboxPhysicalRect(out int left, out int top, out int width, out int height)
        {
            left = top = width = height = 0;
            string[] parts = GetValue(CHATBOX_PHYSICAL_RECT, "").Split(',');
            return parts.Length == 4
                && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out left)
                && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out top)
                && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out width)
                && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out height)
                && width > 0 && height > 0;
        }

        // Save the ChatBox position (WPF units, plus physical pixels when the window has a handle)
        // with a single config write
        public void SetChatboxPosition(double left, double top, double width, double height,
            int physicalLeft, int physicalTop, int physicalWidth, int physicalHeight)
        {
            _configValues[CHATBOX_POSITION_LEFT] = left.ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_POSITION_TOP] = top.ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_POSITION_WIDTH] = width.ToString(CultureInfo.InvariantCulture);
            _configValues[CHATBOX_POSITION_HEIGHT] = height.ToString(CultureInfo.InvariantCulture);
            if (physicalWidth > 0 && physicalHeight > 0)
            {
                _configValues[CHATBOX_PHYSICAL_RECT] = string.Join(",",
                    physicalLeft.ToString(CultureInfo.InvariantCulture),
                    physicalTop.ToString(CultureInfo.InvariantCulture),
                    physicalWidth.ToString(CultureInfo.InvariantCulture),
                    physicalHeight.ToString(CultureInfo.InvariantCulture));
            }
            SaveConfig();
        }

        // Get/Set chatbox display mode (0 = both, 1 = target only, 2 = source only)
        public int GetChatboxDisplayMode()
        {
            string value = GetValue(CHATBOX_DISPLAY_MODE, "0");
            if (int.TryParse(value, out int mode) && mode >= 0 && mode <= 2)
            {
                return mode;
            }
            return 0; // Default to "both"
        }

        public void SetChatboxDisplayMode(int mode)
        {
            if (mode >= 0 && mode <= 2)
            {
                _configValues[CHATBOX_DISPLAY_MODE] = mode.ToString();
                SaveConfig();
                Console.WriteLine($"Chatbox display mode set to: {mode}");
            }
        }

        // Get/Set clipboard auto-translate settings
        public bool IsClipboardAutoTranslateEnabled()
        {
            string value = GetValue(CLIPBOARD_AUTO_TRANSLATE_ENABLED, "false");
            return value.ToLower() == "true";
        }

        public void SetClipboardAutoTranslateEnabled(bool enabled)
        {
            _configValues[CLIPBOARD_AUTO_TRANSLATE_ENABLED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Clipboard auto-translate enabled: {enabled}");
        }

        public bool IsClipboardCopyResultEnabled()
        {
            string value = GetValue(CLIPBOARD_AUTO_TRANSLATE_COPY_RESULT, "true");
            return value.ToLower() == "true";
        }

        public void SetClipboardCopyResultEnabled(bool enabled)
        {
            _configValues[CLIPBOARD_AUTO_TRANSLATE_COPY_RESULT] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Clipboard copy result enabled: {enabled}");
        }

        public int GetClipboardDebounceMs()
        {
            string value = GetValue(CLIPBOARD_AUTO_TRANSLATE_DEBOUNCE_MS, "300");
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int clipboardDebounce) && clipboardDebounce >= 0 && clipboardDebounce <= 1)
            {
                return clipboardDebounce;
            }
            return 300;
        }

        public void SetClipboardDebounceMs(int value)
        {
            _configValues[CLIPBOARD_AUTO_TRANSLATE_DEBOUNCE_MS] = Math.Clamp(value, 100, 2000).ToString();
            SaveConfig();
            Console.WriteLine($"Clipboard debounce ms: {value}");
        }

        public int GetClipboardMaxChars()
        {
            string value = GetValue(CLIPBOARD_AUTO_TRANSLATE_MAX_CHARS, "5000");
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int maxChars) && maxChars >= 10 && maxChars <= 10000)
            {
                return maxChars;
            }
            return 5000; // Default value
        }

        public void SetClipboardMaxChars(int value)
        {
            _configValues[CLIPBOARD_AUTO_TRANSLATE_MAX_CHARS] = Math.Clamp(value, 10, 10000).ToString();
            SaveConfig();
            Console.WriteLine($"Clipboard max chars: {value}");
        }

        // Get/Set manga mode
        public bool IsMangaModeEnabled()
        {
            string value = GetValue(MANGA_MODE, "false");
            return value.ToLower() == "true";
        }

        public void SetMangaMode(bool enabled)
        {
            _configValues[MANGA_MODE] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Manga mode enabled: {enabled}");
        }

        // Get/Set TTS service
        public string GetTtsService()
        {
            return GetValue(TTS_SERVICE, "Supertonic"); // Default to Supertonic
        }

        public void SetTtsService(string service)
        {
            if (!string.IsNullOrWhiteSpace(service))
            {
                _configValues[TTS_SERVICE] = service;
                SaveConfig();
                Console.WriteLine($"TTS service set to: {service}");
            }
        }

        // Get/Set ElevenLabs API key
        public string GetElevenLabsApiKey()
        {
            return GetValue(ELEVENLABS_API_KEY, "");
        }

        public void SetElevenLabsApiKey(string apiKey)
        {
            _configValues[ELEVENLABS_API_KEY] = apiKey;
            SaveConfig();
            Console.WriteLine("ElevenLabs API key updated");
        }

        // Get/Set ElevenLabs voice
        public string GetElevenLabsVoice()
        {
            return GetValue(ELEVENLABS_VOICE, "21m00Tcm4TlvDq8ikWAM"); // Default to Rachel
        }

        public void SetElevenLabsVoice(string voiceId)
        {
            if (!string.IsNullOrWhiteSpace(voiceId))
            {
                _configValues[ELEVENLABS_VOICE] = voiceId;
                SaveConfig();
                Console.WriteLine($"ElevenLabs voice set to: {voiceId}");
            }
        }

        // Get/Set ElevenLabs model
        public string GetElevenLabsModel()
        {
            return GetValue(ELEVENLABS_MODEL, "eleven_flash_v2_5"); // Default to Flash v2.5
        }

        public void SetElevenLabsModel(string modelId)
        {
            if (!string.IsNullOrWhiteSpace(modelId))
            {
                _configValues[ELEVENLABS_MODEL] = modelId;
                SaveConfig();
                Console.WriteLine($"ElevenLabs model set to: {modelId}");
            }
        }

        // Get/Set Windows TTS voice
        public string GetWindowsTtsVoice()
        {
            return GetValue(WINDOWS_TTS_VOICE, "Microsoft David (en-US, Male)");
        }

        public void SetWindowsTtsVoice(string voiceName)
        {
            if (!string.IsNullOrWhiteSpace(voiceName))
            {
                _configValues[WINDOWS_TTS_VOICE] = voiceName;
                SaveConfig();
                Console.WriteLine($"Windows TTS voice set to: {voiceName}");
            }
        }


        // Get/Set Google TTS API key
        public string GetGoogleTtsApiKey()
        {
            return GetValue(GOOGLE_TTS_API_KEY, "");
        }

        public void SetGoogleTtsApiKey(string apiKey)
        {
            _configValues[GOOGLE_TTS_API_KEY] = apiKey;
            SaveConfig();
            Console.WriteLine("Google TTS API key updated");
        }

        // Get/Set Google TTS voice
        public string GetGoogleTtsVoice()
        {
            return GetValue(GOOGLE_TTS_VOICE, "ja-JP-Neural2-B"); // Default to Female - Neural2
        }

        public void SetGoogleTtsVoice(string voiceId)
        {
            if (!string.IsNullOrWhiteSpace(voiceId))
            {
                _configValues[GOOGLE_TTS_VOICE] = voiceId;
                SaveConfig();
                Console.WriteLine($"Google TTS voice set to: {voiceId}");
            }
        }

        // Get/Set Supertonic model directory (relative to app base)
        public string GetSupertonicModelDir()
        {
            return GetValue(SUPERTONIC_MODEL_DIR, "Supertonic");
        }

        public void SetSupertonicModelDir(string dir)
        {
            if (!string.IsNullOrWhiteSpace(dir))
            {
                _configValues[SUPERTONIC_MODEL_DIR] = dir;
                SaveConfig();
                Console.WriteLine($"Supertonic model dir set to: {dir}");
            }
        }

        // Get/Set Supertonic voice style (e.g. M1, F1, M2, F2, ...)
        public string GetSupertonicVoiceStyle()
        {
            return GetValue(SUPERTONIC_VOICE_STYLE, "M1");
        }

        public void SetSupertonicVoiceStyle(string style)
        {
            if (!string.IsNullOrWhiteSpace(style))
            {
                _configValues[SUPERTONIC_VOICE_STYLE] = style;
                SaveConfig();
                Console.WriteLine($"Supertonic voice style set to: {style}");
            }
        }

        // Get/Set Supertonic total denoising steps (1..32, default 8)
        public int GetSupertonicTotalSteps()
        {
            if (int.TryParse(GetValue(SUPERTONIC_TOTAL_STEPS, "8"), NumberStyles.Integer,
                             CultureInfo.InvariantCulture, out int v))
                return v;
            return 8;
        }

        public void SetSupertonicTotalSteps(int steps)
        {
            if (steps < 1) steps = 1;
            if (steps > 32) steps = 32;
            _configValues[SUPERTONIC_TOTAL_STEPS] = steps.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
            Console.WriteLine($"Supertonic total steps set to: {steps}");
        }

        // Get/Set Supertonic speed factor (1.05..1.3, default 1.05).
        // Values above ~1.3 make the duration predictor compress the final
        // words into the last latent chunk boundary, which renders them
        // inaudible ("nuốt chữ cuối"), so the allowed range is intentionally
        // narrow.
        public const float SUPERTONIC_MIN_SPEED = 1.05f;
        public const float SUPERTONIC_MAX_SPEED = 2.0f;
        // Auto speed-up (TTS lagging behind) never pushes Supertonic past this, for the reason above:
        // faster lines came out with words cut off and replaced by a buzz
        public const float SUPERTONIC_AUTO_SPEED_MAX = 1.3f;

        public float GetSupertonicSpeed()
        {
            if (float.TryParse(GetValue(SUPERTONIC_SPEED, "1.05"), NumberStyles.Float,
                               CultureInfo.InvariantCulture, out float v))
            {
                // Clamp legacy/out-of-range values (e.g. old default of 2.0)
                // so existing configs get healed on read.
                if (v < SUPERTONIC_MIN_SPEED) return SUPERTONIC_MIN_SPEED;
                if (v > SUPERTONIC_MAX_SPEED) return SUPERTONIC_MAX_SPEED;
                return v;
            }
            return 1.05f;
        }

        public void SetSupertonicSpeed(float speed)
        {
            if (speed < SUPERTONIC_MIN_SPEED) speed = SUPERTONIC_MIN_SPEED;
            if (speed > SUPERTONIC_MAX_SPEED) speed = SUPERTONIC_MAX_SPEED;
            _configValues[SUPERTONIC_SPEED] = speed.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
            Console.WriteLine($"Supertonic speed set to: {speed}");
        }

        // ChatGPT methods

        // Get/Set ChatGPT API key
        public string GetChatGptApiKey()
        {
            return GetValue(CHATGPT_API_KEY, "");
        }

        public void SetChatGptApiKey(string apiKey)
        {
            _configValues[CHATGPT_API_KEY] = apiKey;
            SaveConfig();
            Console.WriteLine("ChatGPT API key updated");
        }

        // GPT-4.1 family and gpt-3.5-turbo are deprecated/shutdown by OpenAI
        public const string DEFAULT_CHATGPT_MODEL = "gpt-6-luna";

        // Get/Set ChatGPT model
        public string GetChatGptModel()
        {
            var configured = GetValue(CHATGPT_MODEL, DEFAULT_CHATGPT_MODEL);

            // Previously shipped models were deprecated or shut down by OpenAI,
            // so silently migrate them to the current default.
            if (string.IsNullOrWhiteSpace(configured) || configured.StartsWith("<") ||
                configured.Contains("gpt-3.5") ||
                configured.Contains("gpt-4.1") ||
                configured.Contains("gpt-4o") ||
                configured.Contains("gpt-5-mini") ||
                configured.Contains("gpt-5.1"))
            {
                return DEFAULT_CHATGPT_MODEL;
            }

            return configured;
        }

        public void SetChatGptModel(string? model)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                _configValues[CHATGPT_MODEL] = model;
                SaveConfig();
                Console.WriteLine($"ChatGPT model set to: {model}");
            }
        }

        // Gemini methods

        // Alias Google keeps pointing at the newest Flash-Lite, so the default never goes stale
        public const string DEFAULT_GEMINI_MODEL = "gemini-flash-lite-latest";

        // Gemini 1.5 and 2.0 models are shut down (2.0: June 1, 2026)
        private static bool IsRetiredGeminiModel(string model)
        {
            string id = model.Trim().ToLowerInvariant();
            if (id.StartsWith("models/"))
                id = id.Substring("models/".Length);
            return id.StartsWith("gemini-1.5-") || id.StartsWith("gemini-2.0-");
        }

        // Get Gemini model
        public string GetGeminiModel()
        {
            return GetValue(GEMINI_MODEL, DEFAULT_GEMINI_MODEL);
        }

        // Set Gemini model
        public void SetGeminiModel(string? model)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                _configValues[GEMINI_MODEL] = model;
                SaveConfig();
                Console.WriteLine($"Gemini model set to: {model}");
            }
        }

        // Get Groq model
        public string GetGroqModel()
        {
            var configured = GetValue(GROQ_MODEL, "openai/gpt-oss-120b");

            // Previously shipped defaults were deprecated and shut down by Groq
            // (moonshotai/kimi-k2-instruct-0905, qwen/qwen3-32b), so silently migrate them.
            if (string.IsNullOrWhiteSpace(configured) || configured.StartsWith("<") ||
                configured.Contains("kimi") ||
                configured.Contains("qwen3-32b") ||
                configured.Contains("llama-guard-4"))
            {
                return "openai/gpt-oss-120b";
            }

            return configured;
        }

        // Set Groq model
        public void SetGroqModel(string? model)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                _configValues[GROQ_MODEL] = model;
                SaveConfig();
                Console.WriteLine($"Groq model set to: {model}");
            }
        }

        // Legacy pinned IDs (mistral-medium, mistral-small-2503) are retired by Mistral;
        // the -latest aliases always point at the current snapshot.
        public const string DEFAULT_MISTRAL_MODEL = "mistral-small-latest";

        // Get Mistral model
        public string GetMistralModel()
        {
            var configured = GetValue(MISTRAL_MODEL, DEFAULT_MISTRAL_MODEL);

            // Silently migrate retired pinned IDs to current equivalents.
            if (string.IsNullOrWhiteSpace(configured) || configured.StartsWith("<") ||
                configured.Contains("2503") || configured.Contains("2407"))
            {
                return DEFAULT_MISTRAL_MODEL;
            }

            return configured;
        }

        // Set Mistral model
        public void SetMistralModel(string model)
        {
            if (!string.IsNullOrWhiteSpace(model))
            {
                _configValues[MISTRAL_MODEL] = model;
                SaveConfig();
                Console.WriteLine($"Mistral model set to: {model}");
            }
        }

        // OCR Display methods

        // Check if translation should stay onscreen until replaced
        public bool IsLeaveTranslationOnscreenEnabled()
        {
            string value = GetValue(LEAVE_TRANSLATION_ONSCREEN, "false");
            return value.ToLower() == "true";
        }

        // Set whether translation should stay onscreen until replaced
        public void SetLeaveTranslationOnscreenEnabled(bool enabled)
        {
            _configValues[LEAVE_TRANSLATION_ONSCREEN] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Leave translation onscreen enabled: {enabled}");
        }

        // Check if translated text should be kept until replaced
        public bool IsKeepTranslatedTextUntilReplacedEnabled()
        {
            string value = GetValue(KEEP_TRANSLATED_TEXT_UNTIL_REPLACED, "true");
            return value.ToLower() == "true";
        }

        // Check if translated text should be kept until replaced
        public bool IsMultiSelectionAreaEnabled()
        {
            string value = GetValue(MULTI_SELECTION_AREA, "false");
            return value.ToLower() == "true";
        }

        // Multi area translation mode: true = one area at a time (switched with the Area 1..5
        // hotkeys), false = every area translated together
        public bool IsMultiAreaSwitchMode()
        {
            return string.Equals(GetValue(MULTI_AREA_MODE, MULTI_AREA_MODE_PARALLEL).Trim(),
                MULTI_AREA_MODE_SWITCH, StringComparison.OrdinalIgnoreCase);
        }

        public void SetMultiAreaSwitchMode(bool switchMode)
        {
            _configValues[MULTI_AREA_MODE] = switchMode ? MULTI_AREA_MODE_SWITCH : MULTI_AREA_MODE_PARALLEL;
            SaveConfig();
            Console.WriteLine($"Multi area mode set to: {_configValues[MULTI_AREA_MODE]}");
        }

        // Several areas are kept but only the current one is translated
        public bool IsAreaSwitchingActive()
        {
            return IsMultiSelectionAreaEnabled() && IsMultiAreaSwitchMode();
        }

        // Whether the game window picker opens by itself when the app starts
        public bool IsWindowSelectorAtStartupEnabled()
        {
            string value = GetValue(WINDOW_SELECTOR_AT_STARTUP, "true");
            return value.ToLower() == "true";
        }

        public void SetWindowSelectorAtStartupEnabled(bool enabled)
        {
            _configValues[WINDOW_SELECTOR_AT_STARTUP] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Window selector at startup set to: {enabled}");
        }

        // Whether the main window minimizes while a translation or exclude area is being selected
        public bool IsMinimizeOnSelectAreaEnabled()
        {
            string value = GetValue(MINIMIZE_ON_SELECT_AREA, "true");
            return value.ToLower() == "true";
        }

        public void SetMinimizeOnSelectAreaEnabled(bool enabled)
        {
            _configValues[MINIMIZE_ON_SELECT_AREA] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Minimize on select area set to: {enabled}");
        }

        // What the main window's close button (and Alt+F4) does: ask every time, keep running in the tray, or exit
        public CloseButtonAction GetCloseButtonAction()
        {
            return GetValue(CLOSE_BUTTON_ACTION, "ask").ToLowerInvariant() switch
            {
                "tray" => CloseButtonAction.MinimizeToTray,
                "exit" => CloseButtonAction.Exit,
                _ => CloseButtonAction.Ask,
            };
        }

        public void SetCloseButtonAction(CloseButtonAction action)
        {
            _configValues[CLOSE_BUTTON_ACTION] = action switch
            {
                CloseButtonAction.MinimizeToTray => "tray",
                CloseButtonAction.Exit => "exit",
                _ => "ask",
            };
            SaveConfig();
            Console.WriteLine($"Close button action set to: {action}");
        }

        // Whether selecting a translation area starts translating it right away (no separate Start)
        public bool IsTranslateAfterSelectAreaEnabled()
        {
            return GetValue(TRANSLATE_AFTER_SELECT_AREA, "false").ToLowerInvariant() == "true";
        }

        public void SetTranslateAfterSelectAreaEnabled(bool enabled)
        {
            _configValues[TRANSLATE_AFTER_SELECT_AREA] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Translate after select area set to: {enabled}");
        }

        // Whether RST started with Windows goes straight to the tray (no splash screen, no window)
        public bool IsAutostartMinimizedEnabled()
        {
            return GetValue(AUTOSTART_MINIMIZED, "true").ToLowerInvariant() == "true";
        }

        public void SetAutostartMinimizedEnabled(bool enabled)
        {
            _configValues[AUTOSTART_MINIMIZED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Autostart minimized set to: {enabled}");
        }

        // Whether a translation is hidden as soon as the text on screen changes, and an unfinished one for text
        // that already changed is dropped (it then only goes to the ChatBox history)
        public bool IsHideStaleTranslationEnabled()
        {
            string value = GetValue(HIDE_STALE_TRANSLATION, "false");
            return value.ToLower() == "true";
        }

        public void SetHideStaleTranslationEnabled(bool enabled)
        {
            _configValues[HIDE_STALE_TRANSLATION] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Hide stale translation set to: {enabled}");
        }
        // Get api key for service type
        public List<string> GetApiKeysList(string serviceType)
        {
            List<string> result = new List<string>();
            string keysConfigKey;

            switch (serviceType)
            {
                case "Gemini":
                    keysConfigKey = GEMINI_API_KEYS;
                    break;
                case "ChatGPT":
                    keysConfigKey = CHATGPT_API_KEYS;
                    break;
                case "Mistral":
                    keysConfigKey = MISTRAL_API_KEYS;
                    break;
                case "Groq":
                    keysConfigKey = GROQ_API_KEYS;
                    break;
                case "Custom API":
                    keysConfigKey = CUSTOM_API_KEYS;
                    break;
                case "Google Translate":
                    keysConfigKey = GOOGLE_TRANSLATE_API_KEYS;
                    break;
                case "Microsoft":
                    keysConfigKey = MICROSOFT_API_KEYS;
                    break;
                default:
                    return result;
            }

            string keysValue = GetValue(keysConfigKey, "");
            if (!string.IsNullOrEmpty(keysValue))
            {
                string[] keys = keysValue.Split(new[] { "+++" }, StringSplitOptions.RemoveEmptyEntries);
                result.AddRange(keys);
            }


            return result;
        }

        // Get/Set Language Font Family
        public string GetLanguageFontFamily()
        {
            return GetValue(LANGUAGE_FONT_FAMILY, "Arial");
        }

        public void SetLanguageFontFamily(string fontFamily)
        {
            if (!string.IsNullOrWhiteSpace(fontFamily))
            {
                _configValues[LANGUAGE_FONT_FAMILY] = fontFamily;
                SaveConfig();
                Console.WriteLine($"Language font family set to: {fontFamily}");
            }
        }

        // Get/Set Language Font Overide
        public bool IsLanguageFontOverrideEnabled()
        {
            return GetBoolValue(LANGUAGE_FONT_OVERRIDE, false);
        }

        public void SetLanguageFontOverride(bool enabled)
        {
            _configValues[LANGUAGE_FONT_OVERRIDE] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Language font overide set to: {enabled}");
        }

        // Save list api key
        public void SaveApiKeysList(string serviceType, List<string> keys)
        {
            string keysConfigKey;

            switch (serviceType)
            {
                case "Gemini":
                    keysConfigKey = GEMINI_API_KEYS;
                    break;
                case "ChatGPT":
                    keysConfigKey = CHATGPT_API_KEYS;
                    break;
                case "Mistral":
                    keysConfigKey = MISTRAL_API_KEYS;
                    break;
                case "Groq":
                    keysConfigKey = GROQ_API_KEYS;
                    break;
                case "Custom API":
                    keysConfigKey = CUSTOM_API_KEYS;
                    break;
                case "Google Translate":
                    keysConfigKey = GOOGLE_TRANSLATE_API_KEYS;
                    break;
                case "Microsoft":
                    keysConfigKey = MICROSOFT_API_KEYS;
                    break;
                default:
                    return;
            }

            string keysValue = string.Join("+++", keys);
            _configValues[keysConfigKey] = keysValue;
            SaveConfig();

            // Update current api key
            string singleKeyConfigKey = GetSingleKeyConfigKey(serviceType);
            if (keys.Count > 0)
            {
                _configValues[singleKeyConfigKey] = keys[0];
            }
            else
            {
                _configValues[singleKeyConfigKey] = "";
            }

            Console.WriteLine($"Saved {keys.Count} API keys for {serviceType}");
        }

        // Add new api key to list
        public void AddApiKey(string serviceType, string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey))
                return;

            List<string> keys = GetApiKeysList(serviceType);

            // Check new api is exist?
            if (!keys.Contains(apiKey))
            {
                keys.Add(apiKey);
                SaveApiKeysList(serviceType, keys);

                Console.WriteLine($"Added new API key to list for {serviceType}");
            }
            // Always update single keys with the latest key
            string singleKeyConfigKey = GetSingleKeyConfigKey(serviceType);
            _configValues[singleKeyConfigKey] = apiKey;
            SaveConfig();
        }

        // Retrieve configuration key for single key based on service type
        private string GetSingleKeyConfigKey(string serviceType)
        {
            switch (serviceType)
            {
                case "Gemini":
                    return GEMINI_API_KEY;
                case "ChatGPT":
                    return CHATGPT_API_KEY;
                case "Mistral":
                    return MISTRAL_API_KEY;
                case "Groq":
                    return GROQ_API_KEY;
                case "Custom API":
                    return CUSTOM_API_KEY;
                case "Google Translate":
                    return GOOGLE_TRANSLATE_API_KEY;
                case "Microsoft":
                    return MICROSOFT_API_KEY;
                default:
                    return "";
            }
        }

        // Get/Set the key a service currently uses (the one ApiKeyRotation switches)
        public string GetCurrentApiKey(string serviceType)
        {
            string configKey = GetSingleKeyConfigKey(serviceType);
            return configKey.Length > 0 ? GetValue(configKey, "") : "";
        }

        public void SetCurrentApiKey(string serviceType, string apiKey)
        {
            string configKey = GetSingleKeyConfigKey(serviceType);
            if (configKey.Length == 0)
                return;
            _configValues[configKey] = apiKey;
            SaveConfig();
        }

        // Set whether translated text should be kept until replaced
        public void SetKeepTranslatedTextUntilReplacedEnabled(bool enabled)
        {
            _configValues[KEEP_TRANSLATED_TEXT_UNTIL_REPLACED] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Keep translated text until replaced enabled: {enabled}");
        }

        // Set whether translated text should be kept until replaced
        public void SetUseMultiSelectionArea(bool enabled)
        {
            _configValues[MULTI_SELECTION_AREA] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Enable Multi seletion area set to: {enabled}");
        }

        // Block Detection methods

        // Get Block Detection Scale
        public double GetBlockDetectionScale()
        {
            string value = GetValue(BLOCK_DETECTION_SCALE, "5.0");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double scale) && scale > 0)
            {
                return scale;
            }
            return 5.0; // Default
        }

        // Set Block Detection Scale
        public void SetBlockDetectionScale(double scale)
        {
            if (scale > 0)
            {
                _configValues[BLOCK_DETECTION_SCALE] = scale.ToString("F2", CultureInfo.InvariantCulture);
                SaveConfig();
                Console.WriteLine($"Block detection scale set to: {scale:F2}");
            }
        }

        // Get Block Detection Settle Time
        public double GetBlockDetectionSettleTime()
        {
            string value = GetValue(BLOCK_DETECTION_SETTLE_TIME, "0.15");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double time) && time >= 0)
            {
                return time;
            }
            return 0.15; // Default
        }

        // Set Block Detection Settle Time
        public void SetBlockDetectionSettleTime(double seconds)
        {
            if (seconds >= 0)
            {
                _configValues[BLOCK_DETECTION_SETTLE_TIME] = seconds.ToString("F2", CultureInfo.InvariantCulture);
                SaveConfig();
                Console.WriteLine($"Block detection settle time set to: {seconds:F2} seconds");
            }
        }

        public double GetLineSpacingFactor()
        {
            string value = GetValue(LINE_SPACING_FACTOR, "0.63");
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double factor) && factor > 0)
                return factor;
            return 0.63;
        }

        public void SetLineSpacingFactor(double factor)
        {
            if (factor > 0)
            {
                _configValues[LINE_SPACING_FACTOR] = factor.ToString("F2", CultureInfo.InvariantCulture);
                SaveConfig();
                Console.WriteLine($"Line spacing factor set to: {factor:F2}");
            }
        }

        // Get all ignore phrases as a list of tuples (phrase, matchType)
        public IReadOnlyList<(string Phrase, IgnorePhraseMatchType MatchType)> GetIgnorePhrases()
        {
            return GetIgnorePhraseSet().Phrases;
        }

        // The ignore phrases together with their compiled regexes, as one consistent snapshot
        public IgnorePhraseSet GetIgnorePhraseSet()
        {
            var set = _ignorePhraseSet;
            if (set == null)
            {
                set = new IgnorePhraseSet(ParseIgnorePhrases(GetValue(IGNORE_PHRASES, "")));
                _ignorePhraseSet = set;
            }
            return set;
        }

        private static List<(string, IgnorePhraseMatchType)> ParseIgnorePhrases(string value)
        {
            var result = new List<(string, IgnorePhraseMatchType)>();
            if (string.IsNullOrEmpty(value))
                return result;

            // Fix the format if it contains the key prefix (from old format)
            if (value.StartsWith(IGNORE_PHRASES + "|"))
            {
                value = value.Substring((IGNORE_PHRASES + "|").Length);
            }

            string[] parts = value.Split('|');

            // Process in pairs
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                string phrase = DecodeIgnorePhrase(parts[i]);
                string matchTypeStr = parts[i + 1];

                IgnorePhraseMatchType matchType;
                if (bool.TryParse(matchTypeStr, out bool isExact))
                {
                    // Old format stored an "exact match" flag
                    matchType = isExact ? IgnorePhraseMatchType.ExactMatch : IgnorePhraseMatchType.Contains;
                }
                else if (!Enum.TryParse(matchTypeStr, out matchType))
                {
                    matchType = IgnorePhraseMatchType.ExactMatch;
                }

                if (!string.IsNullOrEmpty(phrase))
                {
                    result.Add((phrase, matchType));
                }
            }

            return result;
        }

        // The list is stored as "phrase|type|phrase|type|" on one config line, so a phrase
        // containing '|' (e.g. the regex "Skip|Next") split into extra fields and shifted every
        // later entry: phrases became match types and vice versa. '%', '|' and line breaks are
        // percent-encoded; decoding is a single pass so "%257C" round-trips as "%7C".
        private static string EncodeIgnorePhrase(string phrase)
        {
            return phrase.Replace("%", "%25").Replace("|", "%7C").Replace("\r", "%0D").Replace("\n", "%0A");
        }

        private static string DecodeIgnorePhrase(string encoded)
        {
            // Case-sensitive on purpose: only the exact sequences the encoder writes
            return Regex.Replace(encoded, "%(25|7C|0D|0A)", m => m.Groups[1].Value switch
            {
                "25" => "%",
                "7C" => "|",
                "0D" => "\r",
                _ => "\n"
            });
        }

        // Save all ignore phrases
        public void SaveIgnorePhrases(IEnumerable<(string Phrase, IgnorePhraseMatchType MatchType)> phrases)
        {
            var list = phrases.Where(p => !string.IsNullOrEmpty(p.Phrase)).ToList();

            StringBuilder sb = new StringBuilder();
            foreach (var (phrase, matchType) in list)
            {
                sb.Append(EncodeIgnorePhrase(phrase));
                sb.Append('|');
                sb.Append(matchType.ToString());
                sb.Append('|');
            }

            _configValues[IGNORE_PHRASES] = sb.ToString();
            _ignorePhraseSet = new IgnorePhraseSet(list);
            SaveConfig();
            Console.WriteLine($"Saved {list.Count} ignore phrases: {sb}");
        }

        // Get/set language font size min
        public double GetLanguageFontSizeMin()
        {
            string value = GetValue(LANGUAGE_FONT_SIZE_MIN, "10"); // Default: 0
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double min_font_size) && min_font_size >= 0)
            {
                return min_font_size;
            }
            return 10;
        }
        public void SetLanguageFontSizeMin(double fontSize)
        {
            _configValues[LANGUAGE_FONT_SIZE_MIN] = fontSize.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        // Get/set language font size max
        public double GetLanguageFontSizeMax()
        {
            string value = GetValue(LANGUAGE_FONT_SIZE_MAX, "68"); // Default: 68
            if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out double max_font_size) && max_font_size >= 0)
            {
                return max_font_size;
            }
            return 68;
        }
        public void SetLanguageFontSizeMax(double fontSize)
        {
            _configValues[LANGUAGE_FONT_SIZE_MAX] = fontSize.ToString(CultureInfo.InvariantCulture);
            SaveConfig();
        }

        public string GetGoogleTranslateApiKey()
        {
            return GetValue(GOOGLE_TRANSLATE_API_KEY, "");
        }

        public void SetGoogleTranslateApiKey(string apiKey)
        {
            _configValues[GOOGLE_TRANSLATE_API_KEY] = apiKey;
            SaveConfig();
            Console.WriteLine("Google Translate API key updated");
        }

        // Get Microsoft API key (single)
        public string GetMicrosoftApiKey()
        {
            return GetValue(MICROSOFT_API_KEY, "");
        }

        // Set Microsoft API key (single)
        public void SetMicrosoftApiKey(string apiKey)
        {
            _configValues[MICROSOFT_API_KEY] = apiKey;
            SaveConfig();
            Console.WriteLine("Microsoft API key updated");
        }

        // Get/Set Microsoft legacy signature key override (hex or base64 string)
        public string GetMicrosoftLegacySignatureKey()
        {
            return GetValue(MICROSOFT_LEGACY_SIGNATURE_KEY, "");
        }

        public void SetMicrosoftLegacySignatureKey(string key)
        {
            _configValues[MICROSOFT_LEGACY_SIGNATURE_KEY] = key;
            SaveConfig();
        }

        // Get/Set Microsoft legacy signature mode (bool)
        public bool GetMicrosoftLegacySignatureMode()
        {
            return GetBoolValue(MICROSOFT_LEGACY_SIGNATURE_MODE, true);
        }

        public void SetMicrosoftLegacySignatureMode(bool enabled)
        {
            _configValues[MICROSOFT_LEGACY_SIGNATURE_MODE] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Microsoft legacy signature mode set to: {enabled}");
        }

        public string GetAudioProcessingProvider()
        {
            // Normalize legacy/unknown values ("WhisperX", "OpenAI Realtime API", ...) to "Whisper"
            string provider = GetValue(AUDIO_PROCESSING_PROVIDER, "Whisper");
            if (provider.StartsWith("FunASR", StringComparison.OrdinalIgnoreCase))
            {
                return "FunASR";
            }
            return "Whisper";
        }
        public void SetAudioProcessingProvider(string provider)
        {
            _configValues[AUDIO_PROCESSING_PROVIDER] = provider;
            SaveConfig();
        }
        public string GetOpenAiRealtimeApiKey()
        {
            return GetValue(OPENAI_REALTIME_API_KEY, "");
        }
        public void SetOpenAiRealtimeApiKey(string apiKey)
        {
            _configValues[OPENAI_REALTIME_API_KEY] = apiKey;
            SaveConfig();
        }
        // Get whether audio service should auto-translate transcripts
        public bool IsAudioServiceAutoTranslateEnabled()
        {
            return GetBoolValue(AUDIO_SERVICE_AUTO_TRANSLATE, false);
        }
        // Set whether audio service should auto-translate transcripts
        public void SetAudioServiceAutoTranslateEnabled(bool enabled)
        {
            _configValues[AUDIO_SERVICE_AUTO_TRANSLATE] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Audio service auto-translate enabled: {enabled}");
        }

        // Get whether hot key should be enabled
        // Ask LLM services to think as little as possible (lower latency; see ReasoningFallback)
        public bool IsLlmPreferSpeedEnabled() => GetBoolValue(LLM_PREFER_SPEED, true);

        public void SetLlmPreferSpeedEnabled(bool enabled)
        {
            _configValues[LLM_PREFER_SPEED] = enabled.ToString().ToLower();
            SaveConfig();
        }

        // Reuse translations of text seen before (see TranslationCache)
        public bool IsTranslationCacheEnabled() => GetBoolValue(TRANSLATION_CACHE_ENABLED, true);

        public void SetTranslationCacheEnabled(bool enabled)
        {
            _configValues[TRANSLATION_CACHE_ENABLED] = enabled.ToString().ToLower();
            SaveConfig();
            if (!enabled)
                TranslationCache.Instance.Clear();
        }

        // Start translating new text while waiting for it to settle (see Logic.StartTranslationPrefetch)
        public bool IsTranslationPrefetchEnabled() => GetBoolValue(TRANSLATION_PREFETCH, true);

        public void SetTranslationPrefetchEnabled(bool enabled)
        {
            _configValues[TRANSLATION_PREFETCH] = enabled.ToString().ToLower();
            SaveConfig();
        }

        // Model of the current translation service, or "" for services without a model choice
        public string GetCurrentTranslationModel()
        {
            return GetCurrentTranslationService() switch
            {
                "Gemini" => GetGeminiModel(),
                "ChatGPT" => GetChatGptModel(),
                "Ollama" => GetOllamaModel(),
                "LM Studio" => GetLMStudioModel(),
                "Custom API" => GetCustomApiModel(),
                "Groq" => GetGroqModel(),
                "Mistral" => GetMistralModel(),
                _ => ""
            };
        }

        public bool IsHotKeyEnabled()
        {
            string value = GetValue(HOT_KEY_ENABLE, "true");
            return value.ToLower() == "true";
        }
        // Set whether hot key should be enabled
        public void SetHotKeyEnable(bool enabled)
        {
            _configValues[HOT_KEY_ENABLE] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Hot key enable: {enabled}");
        }

        public bool IsGamepadHotKeyEnabled()
        {
            string value = GetValue(GAMEPAD_HOT_KEY_ENABLE, "false");
            return value.ToLower() == "true";
        }

        public void SetGamepadHotKeyEnable(bool enabled)
        {
            _configValues[GAMEPAD_HOT_KEY_ENABLE] = enabled.ToString().ToLower();
            SaveConfig();
            Console.WriteLine($"Gamepad hot key enable: {enabled}");
        }

        // ===== Game profiles =====
        // A profile keeps only the settings that belong to one game. API keys, hotkeys, the interface
        // language, TTS/audio and the other app-wide settings stay out of it, so loading an old profile
        // never brings back an old key, and a profile file can be shared safely.

        public const string ACTIVE_PROFILE = "active_profile";
        public const int MaxProfileNameLength = 60;

        private static readonly string[] ProfileKeyList =
        {
            // Where to read
            TRANSLATION_AREAS, MULTI_SELECTION_AREA, MULTI_AREA_MODE, SELECTED_SCREEN_INDEX, EXCLUDE_REGIONS, SHOW_EXCLUDE_REGIONS,
            // Languages
            SOURCE_LANGUAGE, TARGET_LANGUAGE,
            // OCR
            OCR_METHOD, AUTO_OCR, MANGA_MODE, HDR_SUPPORT,
            TEXT_COLOR_FILTER_ENABLED, TEXT_COLOR_FILTER_COLOR, TEXT_COLOR_FILTER_TOLERANCE,
            MIN_LETTER_CONFIDENCE, MIN_LINE_CONFIDENCE, MIN_TEXT_FRAGMENT_SIZE,
            BLOCK_DETECTION_SCALE, BLOCK_DETECTION_SETTLE_TIME, LINE_SPACING_FACTOR, TEXTSIMILAR_THRESHOLD,
            // Text handling
            IGNORE_PHRASES, EXCLUDE_CHARACTER_NAME, GAME_INFO,
            // Overlay
            OVERLAY_BACKGROUND_COLOR, OVERLAY_TEXT_COLOR, IS_AUTO_SET_OVERLAY_BACKGROUND, AUTO_MERGE_OVERLAPPING_TEXT,
            AUTO_SIZE_TEXT_BLOCKS, LEAVE_TRANSLATION_ONSCREEN, KEEP_TRANSLATED_TEXT_UNTIL_REPLACED, HIDE_STALE_TRANSLATION,
        };
        private static readonly HashSet<string> ProfileKeys = new HashSet<string>(ProfileKeyList, StringComparer.Ordinal);

        public sealed class ProfileSummary
        {
            public string Name { get; init; } = "";
            public int AreaCount { get; init; }
            public string SourceLanguage { get; init; } = "";
            public string TargetLanguage { get; init; } = "";
            public string OcrMethod { get; init; } = "";
            public DateTime LastSaved { get; init; }
        }

        public string ProfileFolderPath => _profileFolderPath;

        // Raised after a profile is saved, loaded, renamed or deleted (on the calling thread)
        public event EventHandler? ProfilesChanged;
        private void OnProfilesChanged() => ProfilesChanged?.Invoke(this, EventArgs.Empty);

        public string GetProfilePath(string name) => Path.Combine(_profileFolderPath, $"{name}.txt");

        public bool ProfileExists(string name) => File.Exists(GetProfilePath(name));

        public List<string> GetProfileNames()
        {
            Directory.CreateDirectory(_profileFolderPath);
            // The EndsWith check is not redundant: "*.txt" also matches longer extensions through 8.3 aliases
            return Directory.GetFiles(_profileFolderPath, "*.txt")
                .Where(path => path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileNameWithoutExtension)
                .Where(name => !string.IsNullOrEmpty(name))
                .Select(name => name!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        // Name of the profile last loaded or saved; empty when none is in use
        public string GetActiveProfile()
        {
            string name = GetValue(ACTIVE_PROFILE, "");
            return name.Length > 0 && ProfileExists(name) ? name : "";
        }

        private void SetActiveProfile(string name)
        {
            _configValues[ACTIVE_PROFILE] = name;
            SaveConfig();
        }

        // Returns the localization key of the problem with the name, or null when it can be used.
        // Spaces and accented letters are fine; only what Windows does not allow in a file name is refused.
        public static string? ValidateProfileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Msg_PleaseEnterProfileName";
            if (name.Length > MaxProfileNameLength)
                return "Msg_ProfileNameTooLong";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".") || name.StartsWith("."))
                return "Msg_ProfileNameInvalidChars";

            string[] reserved = { "CON", "PRN", "AUX", "NUL",
                "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
            if (reserved.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase))
                return "Msg_ProfileNameInvalidChars";
            return null;
        }

        private Dictionary<string, string> ReadConfigFile(string path)
        {
            var values = new Dictionary<string, string>();
            string content = File.ReadAllText(path);
            ProcessMultilineValues(content, values);
            ProcessSingleLineValues(content, values);
            return values;
        }

        private void WriteProfileFile(string name, IEnumerable<KeyValuePair<string, string>> values)
        {
            Directory.CreateDirectory(_profileFolderPath);
            var entries = values.Where(e => ProfileKeys.Contains(e.Key));
            File.WriteAllText(GetProfilePath(name), BuildConfigText(entries, $"RST game profile: {name} (game settings only, no API keys)"));
        }

        // Save the current game settings and translation areas as a profile (creates or overwrites it).
        // Throws when the file cannot be written.
        public void SaveProfile(string name, List<TranslationAreaInfo> areas)
        {
            _configValues[TRANSLATION_AREAS] = SerializeTranslationAreas(areas);
            WriteProfileFile(name, _configValues);
            SetActiveProfile(name);
            Console.WriteLine($"Saved game profile '{name}' with {areas.Count} translation areas");
            OnProfilesChanged();
        }

        // Apply a profile's game settings to the current config and return its translation areas.
        // Throws when the file cannot be read.
        public List<TranslationAreaInfo> LoadProfile(string name)
        {
            var values = ReadConfigFile(GetProfilePath(name));

            foreach (var entry in values)
            {
                if (ProfileKeys.Contains(entry.Key))
                    _configValues[entry.Key] = entry.Value;
            }
            // A profile without areas or exclude regions has none: don't keep the previous game's
            if (!values.ContainsKey(TRANSLATION_AREAS))
                _configValues[TRANSLATION_AREAS] = "";
            if (!values.ContainsKey(EXCLUDE_REGIONS))
                _configValues[EXCLUDE_REGIONS] = "";

            _ignorePhraseSet = null;
            SetActiveProfile(name); // also saves the config, so the profile is still in use after a restart

            // Profiles made by older versions were a copy of the whole config, API keys included
            if (values.Keys.Any(key => !ProfileKeys.Contains(key)))
            {
                try
                {
                    WriteProfileFile(name, values);
                    Console.WriteLine($"Removed app-wide settings and API keys from old profile '{name}'");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Could not clean up old profile '{name}': {ex.Message}");
                }
            }

            List<TranslationAreaInfo> areas = ParseTranslationAreas(GetValue(TRANSLATION_AREAS, ""));
            Console.WriteLine($"Loaded game profile '{name}' with {areas.Count} translation areas");
            OnProfilesChanged();
            return areas;
        }

        public void DeleteProfile(string name)
        {
            File.Delete(GetProfilePath(name));
            if (string.Equals(GetValue(ACTIVE_PROFILE, ""), name, StringComparison.OrdinalIgnoreCase))
                SetActiveProfile("");
            OnProfilesChanged();
        }

        public void RenameProfile(string oldName, string newName)
        {
            string from = GetProfilePath(oldName);
            string to = GetProfilePath(newName);
            if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
            {
                // Only the letter case changes: go through a temporary name, Windows names ignore case
                string temp = Path.Combine(_profileFolderPath, $"{Guid.NewGuid():N}.tmp");
                File.Move(from, temp);
                File.Move(temp, to);
            }
            else
            {
                File.Move(from, to);
            }

            if (string.Equals(GetValue(ACTIVE_PROFILE, ""), oldName, StringComparison.OrdinalIgnoreCase))
                SetActiveProfile(newName);
            OnProfilesChanged();
        }

        // Translation areas stored in the config (those of the profile last loaded or saved)
        public List<TranslationAreaInfo> GetSavedTranslationAreas() => ParseTranslationAreas(GetValue(TRANSLATION_AREAS, ""));

        public ProfileSummary? GetProfileSummary(string name)
        {
            try
            {
                string path = GetProfilePath(name);
                var values = ReadConfigFile(path);
                return new ProfileSummary
                {
                    Name = name,
                    AreaCount = ParseTranslationAreas(values.GetValueOrDefault(TRANSLATION_AREAS, "")).Count,
                    SourceLanguage = values.GetValueOrDefault(SOURCE_LANGUAGE, ""),
                    TargetLanguage = values.GetValueOrDefault(TARGET_LANGUAGE, ""),
                    OcrMethod = values.GetValueOrDefault(OCR_METHOD, ""),
                    LastSaved = File.GetLastWriteTime(path),
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not read profile '{name}': {ex.Message}");
                return null;
            }
        }

        // Format: X,Y,Width,Height,ScreenIndex,DpiScaleX,DpiScaleY,ScreenDevice+...
        private static string SerializeTranslationAreas(List<TranslationAreaInfo> areas)
        {
            StringBuilder sb = new StringBuilder();
            foreach (var area in areas)
            {
                // Use invariant culture to ensure consistent decimal formatting
                sb.Append(area.X.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.Y.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.Width.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.Height.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.ScreenIndex.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.DpiScaleX.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.DpiScaleY.ToString(CultureInfo.InvariantCulture)).Append(',');
                sb.Append(area.ScreenDevice ?? string.Empty);
                sb.Append('+');
            }
            return sb.ToString();
        }

        private static List<TranslationAreaInfo> ParseTranslationAreas(string value)
        {
            List<TranslationAreaInfo> areas = new List<TranslationAreaInfo>();
            if (string.IsNullOrEmpty(value))
                return areas;

            foreach (string areaString in value.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = areaString.Split(',');

                // Old format has 4 parts, newer ones 7 or 8
                if (parts.Length < 4)
                    continue;

                // Parse using invariant culture to handle different decimal separators
                if (double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out double x) &&
                    double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out double y) &&
                    double.TryParse(parts[2], NumberStyles.Any, CultureInfo.InvariantCulture, out double width) &&
                    double.TryParse(parts[3], NumberStyles.Any, CultureInfo.InvariantCulture, out double height))
                {
                    int screenIndex = 0;
                    double dpiScaleX = 1.0;
                    double dpiScaleY = 1.0;

                    if (parts.Length >= 7)
                    {
                        int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out screenIndex);
                        double.TryParse(parts[5], NumberStyles.Any, CultureInfo.InvariantCulture, out dpiScaleX);
                        double.TryParse(parts[6], NumberStyles.Any, CultureInfo.InvariantCulture, out dpiScaleY);
                    }
                    string screenDevice = parts.Length >= 8 ? parts[7].Trim() : string.Empty;

                    areas.Add(new TranslationAreaInfo(new Rect(x, y, width, height), screenIndex, dpiScaleX, dpiScaleY, screenDevice));
                }
            }
            return areas;
        }

        // Get exclude regions from config
        public List<Rect> GetExcludeRegions()
        {
            List<Rect> regions = new List<Rect>();
            try
            {
                string value = GetValue(EXCLUDE_REGIONS, "");

                if (!string.IsNullOrEmpty(value))
                {
                    string[] regionStrings = value.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);

                    foreach (string regionString in regionStrings)
                    {
                        string[] parts = regionString.Split(',');

                        if (parts.Length == 4)
                        {
                            if (double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out double x) &&
                                double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out double y) &&
                                double.TryParse(parts[2], NumberStyles.Any, CultureInfo.InvariantCulture, out double width) &&
                                double.TryParse(parts[3], NumberStyles.Any, CultureInfo.InvariantCulture, out double height))
                            {
                                regions.Add(new Rect(x, y, width, height));
                            }
                        }
                    }
                }

                Console.WriteLine($"Loaded {regions.Count} exclude regions from config");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading exclude regions: {ex.Message}");
            }

            return regions;
        }

        // Save exclude regions to config
        public void SaveExcludeRegions(List<Rect> regions)
        {
            try
            {
                if (regions.Count == 0)
                {
                    _configValues[EXCLUDE_REGIONS] = "";
                }
                else
                {
                    string value = string.Join("+", regions.Select(r =>
                        string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}", r.X, r.Y, r.Width, r.Height)));
                    _configValues[EXCLUDE_REGIONS] = value;
                }
                SaveConfig();
                Console.WriteLine($"Saved {regions.Count} exclude regions to config");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving exclude regions: {ex.Message}");
            }
        }

        // Get/Set show exclude regions
        public bool GetShowExcludeRegions()
        {
            string value = GetValue(SHOW_EXCLUDE_REGIONS, "true");
            // return bool.TryParse(value, out bool result) && result;
            return false;
        }

        public void SetShowExcludeRegions(bool show)
        {
            _configValues[SHOW_EXCLUDE_REGIONS] = show.ToString();
            SaveConfig();
            Console.WriteLine($"Show exclude regions set to: {show}");
        }
    }

    // Immutable set of ignore phrases with their regexes compiled once
    public sealed class IgnorePhraseSet
    {
        public IgnorePhraseSet(IReadOnlyList<(string Phrase, IgnorePhraseMatchType MatchType)> phrases)
        {
            Phrases = phrases;

            var regexes = new Dictionary<string, Regex>();
            foreach (var (phrase, matchType) in phrases)
            {
                if (matchType != IgnorePhraseMatchType.RegularExpression || regexes.ContainsKey(phrase))
                    continue;
                try
                {
                    regexes[phrase] = new Regex(phrase, RegexOptions.Compiled | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to compile regex '{phrase}': {ex.Message}");
                }
            }
            Regexes = regexes;
        }

        public IReadOnlyList<(string Phrase, IgnorePhraseMatchType MatchType)> Phrases { get; }

        // Only valid patterns are present
        public IReadOnlyDictionary<string, Regex> Regexes { get; }
    }
}
