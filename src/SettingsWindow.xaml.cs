using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Navigation;
using System.Windows.Media.Animation;
using System.Diagnostics;
using System.Collections.ObjectModel;
using ComboBox = System.Windows.Controls.ComboBox;
using ProgressBar = System.Windows.Controls.ProgressBar;
using MessageBox = System.Windows.MessageBox;
using System.Globalization;
using System.Windows.Forms;
using System.Windows.Interop;
using RST;
using Windows.Media.SpeechSynthesis;
using System.IO;

namespace RSTGameTranslation
{
    // Class to represent an ignore phrase
    public enum IgnorePhraseMatchType
    {
        ExactMatch,
        Contains,
        RegularExpression
    }

    public class IgnorePhrase
    {
        public string Phrase { get; set; } = string.Empty;
        public IgnorePhraseMatchType MatchType { get; set; } = IgnorePhraseMatchType.ExactMatch;

        public IgnorePhrase(string phrase, IgnorePhraseMatchType matchType)
        {
            Phrase = phrase;
            MatchType = matchType;
        }
    }

    // One row of the exclude region list in Settings
    public class ExcludeRegionItem
    {
        public ExcludeRegionItem(int index, string text)
        {
            Index = index;
            Text = text;
        }

        public int Index { get; }
        public string Text { get; }
    }

    // Entry of the ignore-phrase match type dropdowns; the label follows the interface language
    public class MatchTypeOption : System.ComponentModel.INotifyPropertyChanged
    {
        private readonly string _labelKey;

        public MatchTypeOption(IgnorePhraseMatchType value, string labelKey)
        {
            Value = value;
            _labelKey = labelKey;
        }

        public IgnorePhraseMatchType Value { get; }
        public string Label => LocalizationManager.Instance[_labelKey];

        public void RefreshText() => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Label)));

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    // One row of the hotkey table in the HotKeys tab
    public class HotkeySettingRow : System.ComponentModel.INotifyPropertyChanged
    {
        private string _hotkey = "";
        private bool _isCapturing;
        private string? _captureText;
        private string? _conflictText;

        public HotkeySettingRow(string functionName, string labelKey, string mainWindowLabelName)
        {
            FunctionName = functionName;
            LabelKey = labelKey;
            MainWindowLabelName = mainWindowLabelName;
        }

        public string FunctionName { get; }
        public string LabelKey { get; }
        public string MainWindowLabelName { get; }

        public string Label => LocalizationManager.Instance[LabelKey];

        public string Hotkey
        {
            get => _hotkey;
            set { _hotkey = value; Notify(nameof(Hotkey), nameof(HasHotkey), nameof(DisplayText), nameof(ClearVisibility)); }
        }

        public bool HasHotkey => !string.IsNullOrEmpty(_hotkey);

        public bool IsCapturing
        {
            get => _isCapturing;
            set { _isCapturing = value; Notify(nameof(IsCapturing), nameof(DisplayText), nameof(ClearVisibility)); }
        }

        // Partial combination shown while recording, e.g. "Ctrl + Alt + ..."
        public string? CaptureText
        {
            get => _captureText;
            set { _captureText = value; Notify(nameof(CaptureText), nameof(DisplayText)); }
        }

        public string DisplayText =>
            IsCapturing ? (CaptureText ?? LocalizationManager.Instance["Lbl_HotKeyPress"])
            : HasHotkey ? KeyboardShortcuts.FormatForDisplay(_hotkey)
            : LocalizationManager.Instance["Lbl_HotKeyNotSet"];

        public Visibility ClearVisibility => HasHotkey && !IsCapturing ? Visibility.Visible : Visibility.Hidden;

        public string? ConflictText
        {
            get => _conflictText;
            set { _conflictText = value; Notify(nameof(ConflictText), nameof(ConflictVisibility)); }
        }

        public Visibility ConflictVisibility => string.IsNullOrEmpty(_conflictText) ? Visibility.Collapsed : Visibility.Visible;

        // ----- Gamepad combo (only for functions GamepadShortcuts supports) -----

        private string _gamepadHotkey = "";
        private bool _isGamepadCapturing;
        private string? _gamepadCaptureText;
        private string? _gamepadConflictText;

        public bool SupportsGamepad => GamepadShortcuts.IsSupportedFunction(FunctionName);
        public Visibility GamepadVisibility => SupportsGamepad ? Visibility.Visible : Visibility.Hidden;

        public string GamepadHotkey
        {
            get => _gamepadHotkey;
            set { _gamepadHotkey = value; Notify(nameof(GamepadHotkey), nameof(HasGamepadHotkey), nameof(GamepadDisplayText), nameof(GamepadClearVisibility)); }
        }

        public bool HasGamepadHotkey => !string.IsNullOrEmpty(_gamepadHotkey);

        public bool IsGamepadCapturing
        {
            get => _isGamepadCapturing;
            set { _isGamepadCapturing = value; Notify(nameof(IsGamepadCapturing), nameof(GamepadDisplayText), nameof(GamepadClearVisibility)); }
        }

        // Buttons held so far while recording, e.g. "Back + …"
        public string? GamepadCaptureText
        {
            get => _gamepadCaptureText;
            set { _gamepadCaptureText = value; Notify(nameof(GamepadCaptureText), nameof(GamepadDisplayText)); }
        }

        public string GamepadDisplayText =>
            IsGamepadCapturing ? (GamepadCaptureText ?? LocalizationManager.Instance["Lbl_GamepadPress"])
            : HasGamepadHotkey ? GamepadShortcuts.FormatForDisplay(_gamepadHotkey)
            : LocalizationManager.Instance["Lbl_HotKeyNotSet"];

        public Visibility GamepadClearVisibility => SupportsGamepad && HasGamepadHotkey && !IsGamepadCapturing ? Visibility.Visible : Visibility.Hidden;

        public string? GamepadConflictText
        {
            get => _gamepadConflictText;
            set { _gamepadConflictText = value; Notify(nameof(GamepadConflictText), nameof(GamepadConflictVisibility)); }
        }

        public Visibility GamepadConflictVisibility => string.IsNullOrEmpty(_gamepadConflictText) ? Visibility.Collapsed : Visibility.Visible;

        // Re-read localized texts after a language change
        public void RefreshText() => Notify(nameof(Label), nameof(DisplayText), nameof(GamepadDisplayText));

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        private void Notify(params string[] names)
        {
            foreach (string name in names)
            {
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
            }
        }
    }

    public partial class SettingsWindow : Window
    {
        private static SettingsWindow? _instance;

        public static bool _isLanguagePackInstall = false;

        public static SettingsWindow Instance
        {
            get
            {
                if (_instance == null || !IsWindowValid(_instance))
                {
                    _instance = new SettingsWindow();
                }
                return _instance;
            }
        }

        public SettingsWindow()
        {
            // Make sure the initialization flag is set before anything else
            _isInitializing = true;
            Console.WriteLine("SettingsWindow constructor: Setting _isInitializing to true");

            InitializeComponent();
            _instance = this;
            LanguageCatalog.FillComboBox(sourceLanguageComboBox, includeAuto: true);
            LanguageCatalog.FillComboBox(targetLanguageComboBox, includeAuto: false);
            InitializeHotkeyRows();
            LocalizationManager.Instance.PropertyChanged += (s, e) => MatchTypeOptions.ForEach(option => option.RefreshText());
            // The list follows changes made anywhere: hotkey selection, profile load, Settings buttons
            MainWindow.Instance.ExcludeRegionsChanged += (s, e) => LoadExcludeRegions();
            ConfigManager.Instance.ProfilesChanged += (s, e) => { if (_instance == this) LoadAllProfile(); };
            LocalizationManager.Instance.PropertyChanged += (s, e) => { if (_instance == this) LoadAllProfile(); };
            LocalizationManager.Instance.PropertyChanged += (s, e) => LoadExcludeRegions();
            LocalizationManager.Instance.PropertyChanged += (s, e) => UpdateCustomApiEndpointHint();
            LoadAvailableScreens();
            LoadAllProfile();
            LoadAllAudioProcessingModel();
            LoadAvailableWindowTTSVoice();

            // Add Loaded event handler to ensure controls are initialized
            this.Loaded += SettingsWindow_Loaded;

            // Set up closing behavior (hide instead of close)
            this.Closing += (s, e) =>
            {
                e.Cancel = true;  // Cancel the close
                StopHotkeyCapture();
                this.Hide();      // Just hide the window
                ToolbarButton.SetState(MainWindow.Instance.settingsButton, ToolbarState.Off);
            };
        }

        // Reload setting for setting windows
        public void ReloadSetting()
        {
            _instance = this;
            LoadAvailableScreens();
            LoadAllProfile();
            // LoadAllAudioProcessingModel();
            LoadAvailableWindowTTSVoice();
            SettingsWindow_Loaded(null, null);
        }

        // Show message for multi selection are
        private bool isNeedShowMessage = false;

        // Show message for Auto OCR
        private bool isNeedShowWarningAutoOCR = false;

        // Flag to prevent saving during initialization
        private static bool _isInitializing = true;

        // Collection to hold the ignore phrases
        private ObservableCollection<IgnorePhrase> _ignorePhrases = new ObservableCollection<IgnorePhrase>();

        public List<MatchTypeOption> MatchTypeOptions { get; } = new List<MatchTypeOption>
        {
            new MatchTypeOption(IgnorePhraseMatchType.ExactMatch, "Cmb_MatchType_ExactMatch"),
            new MatchTypeOption(IgnorePhraseMatchType.Contains, "Cmb_MatchType_Contains"),
            new MatchTypeOption(IgnorePhraseMatchType.RegularExpression, "Cmb_MatchType_RegularExpression"),
        };

        private void SettingsWindow_Loaded(object? sender, RoutedEventArgs? e)
        {
            try
            {
                Console.WriteLine("SettingsWindow_Loaded: Starting initialization");

                // Set initialization flag to prevent saving during setup
                _isInitializing = true;

                // Make sure keyboard shortcuts work from this window too
                PreviewKeyDown -= Application_KeyDown;
                PreviewKeyDown += Application_KeyDown;

                // Set initial values only after the window is fully loaded
                LoadSettingsFromMainWindow();

                // Make sure service-specific settings are properly initialized
                string currentService = ConfigManager.Instance.GetCurrentTranslationService();
                UpdateServiceSpecificSettings(currentService);

                // Make sure button check language package are properly initialize
                string currentOcr = ConfigManager.Instance.GetOcrMethod();
                if (currentOcr != "Windows OCR")
                {
                    checkLanguagePack.Visibility = Visibility.Collapsed;
                    checkLanguagePackButton.Visibility = Visibility.Collapsed;
                }
                // Set selected screen from config
                int selectedScreenIndex = ConfigManager.Instance.GetSelectedScreenIndex();
                if (selectedScreenIndex >= 0 && selectedScreenIndex < screenComboBox.Items.Count)
                {
                    screenComboBox.SelectedIndex = selectedScreenIndex;
                }
                else if (screenComboBox.Items.Count > 0)
                {
                    // Default to first screen if saved index is invalid
                    screenComboBox.SelectedIndex = 0;
                }

                // Now that initialization is complete, allow saving changes
                _isInitializing = false;

                // Force the OCR method and translation service to match the config again
                // This ensures the config values are preserved and not overwritten
                string configOcrMethod = ConfigManager.Instance.GetOcrMethod();
                string configTransService = ConfigManager.Instance.GetCurrentTranslationService();
                Console.WriteLine($"Ensuring config values are preserved: OCR={configOcrMethod}, Translation={configTransService}");

                ConfigManager.Instance.SetOcrMethod(configOcrMethod);
                ConfigManager.Instance.SetTranslationService(configTransService);

                // NOTE: do not build a speech engine here. This used to call
                // localWhisperService.Instance.CreateEngine().Initialize() when the provider was
                // FunASR, which loaded the whole SenseVoice ONNX model (239 MB int8 / 938 MB fp32)
                // synchronously on the UI thread — so the Settings window did not appear until the
                // load finished. The engine was also never stored or disposed, so each time
                // Settings opened it leaked another native recognizer. The engine that actually
                // gets used is created by StartServiceAsync when audio capture starts.

                Console.WriteLine("Settings window fully loaded and initialized. Changes will now be saved.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error initializing Settings window: {ex.Message}");
                _isInitializing = false; // Ensure we don't get stuck in initialization mode
            }
        }

        // Load list of available window TTS voice
        private void LoadAvailableWindowTTSVoice()
        {
            try
            {
                // Clear any existing items
                windowTTSVoiceComboBox.Items.Clear();

                // Get all available voices from WindowsTTSService
                var availableVoices = WindowsTTSService.GetInstalledVoiceNames();

                if (availableVoices.Count == 0)
                {
                    // Add a placeholder item if no voices are available
                    ComboBoxItem noVoicesItem = new ComboBoxItem
                    {
                        Content = "No voices available",
                        IsEnabled = false
                    };
                    windowTTSVoiceComboBox.Items.Add(noVoicesItem);
                    Console.WriteLine("No Windows TTS voices found");
                }
                else
                {
                    // Group voices by language
                    var groupedVoices = new Dictionary<string, List<string>>();

                    foreach (string voiceName in availableVoices)
                    {
                        // Extract language information from voice
                        string languageCode = "Other";


                        int startIndex = voiceName.IndexOf('(');
                        if (startIndex > 0)
                        {
                            int endIndex = voiceName.IndexOf(',', startIndex);
                            if (endIndex > startIndex)
                            {
                                languageCode = voiceName.Substring(startIndex + 1, endIndex - startIndex - 1).Trim();
                            }
                        }

                        // Add to group
                        if (!groupedVoices.ContainsKey(languageCode))
                        {
                            groupedVoices[languageCode] = new List<string>();
                        }
                        groupedVoices[languageCode].Add(voiceName);
                    }

                    // Prefer show VN language
                    List<string> languagePriority = new List<string> { "vi-VN", "Vietnamese" };

                    foreach (string priorityLang in languagePriority)
                    {
                        if (groupedVoices.ContainsKey(priorityLang))
                        {
                            foreach (string voiceName in groupedVoices[priorityLang])
                            {
                                ComboBoxItem item = new ComboBoxItem
                                {
                                    Content = voiceName
                                };
                                windowTTSVoiceComboBox.Items.Add(item);
                            }
                            groupedVoices.Remove(priorityLang);
                        }
                    }

                    foreach (var group in groupedVoices)
                    {
                        foreach (string voiceName in group.Value)
                        {
                            ComboBoxItem item = new ComboBoxItem
                            {
                                Content = voiceName
                            };
                            windowTTSVoiceComboBox.Items.Add(item);
                        }
                    }

                    // Try to select the current voice from config
                    string currentVoice = ConfigManager.Instance.GetWindowsTtsVoice();
                    bool foundVoice = false;

                    // First try to find an exact match
                    foreach (ComboBoxItem item in windowTTSVoiceComboBox.Items)
                    {
                        if (string.Equals(item.Content?.ToString(), currentVoice, StringComparison.OrdinalIgnoreCase))
                        {
                            windowTTSVoiceComboBox.SelectedItem = item;
                            foundVoice = true;
                            Console.WriteLine($"Selected voice from config: {currentVoice}");
                            break;
                        }
                    }

                    // If the configured voice wasn't found, try to find a Vietnamese voice
                    if (!foundVoice)
                    {
                        foreach (ComboBoxItem item in windowTTSVoiceComboBox.Items)
                        {
                            string? itemContent = item.Content?.ToString();
                            if (itemContent != null &&
                                (itemContent.Contains("Vietnamese") ||
                                itemContent.Contains("vi-VN") ||
                                itemContent.Contains("An")))
                            {
                                windowTTSVoiceComboBox.SelectedItem = item;
                                foundVoice = true;
                                Console.WriteLine($"Selected Vietnamese voice: {itemContent}");
                                break;
                            }
                        }
                    }

                    // If still no voice selected, try to get the default system voice
                    if (!foundVoice)
                    {
                        string? defaultVoice = WindowsTTSService.GetDefaultSystemVoice();

                        if (!string.IsNullOrEmpty(defaultVoice))
                        {
                            foreach (ComboBoxItem item in windowTTSVoiceComboBox.Items)
                            {
                                if (string.Equals(item.Content?.ToString(), defaultVoice, StringComparison.OrdinalIgnoreCase))
                                {
                                    windowTTSVoiceComboBox.SelectedItem = item;
                                    foundVoice = true;
                                    Console.WriteLine($"Selected default system voice: {defaultVoice}");
                                    break;
                                }
                            }
                        }

                        // If still no voice selected, select the first one
                        if (!foundVoice && windowTTSVoiceComboBox.Items.Count > 0)
                        {
                            windowTTSVoiceComboBox.SelectedIndex = 0;
                            ComboBoxItem? firstItem = windowTTSVoiceComboBox.SelectedItem as ComboBoxItem;
                            Console.WriteLine($"Selected first available voice: {firstItem?.Content}");
                        }
                    }
                }

                Console.WriteLine($"Loaded {availableVoices.Count} Windows TTS voices");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading Windows TTS voices: {ex.Message}");
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_ErrorLoadingTTSVoices"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        // Load list of available screens with display name and resolution
        private void LoadAvailableScreens()
        {
            try
            {
                // Clear existing items
                screenComboBox.Items.Clear();

                // Get all screens
                var screens = System.Windows.Forms.Screen.AllScreens;

                // Add each screen to the combo box
                for (int i = 0; i < screens.Length; i++)
                {
                    var screen = screens[i];

                    // Get native resolution
                    int width = screen.Bounds.Width;
                    int height = screen.Bounds.Height;

                    // Get friendly display name
                    string displayName = GetFriendlyScreenName(screen.DeviceName);

                    // Create display info
                    string screenInfo = $"{displayName} ({width} x {height})";
                    if (screen.Primary)
                    {
                        screenInfo += " (Primary)";
                    }

                    // Create combo box item
                    ComboBoxItem item = new ComboBoxItem
                    {
                        Content = screenInfo,
                        Tag = i  // Store screen index as Tag
                    };


                    screenComboBox.Items.Add(item);

                    Console.WriteLine($"Screen {i}: {displayName}, {width}x{height}, Primary: {screen.Primary}");
                }

                // Select the primary screen by default
                for (int i = 0; i < screenComboBox.Items.Count; i++)
                {
                    if (screenComboBox.Items[i] is ComboBoxItem item &&
                        item.Content.ToString()?.Contains("Primary") == true)
                    {
                        screenComboBox.SelectedIndex = i;
                        break;
                    }
                }

                // If no primary screen was found, select the first item
                if (screenComboBox.SelectedIndex == -1 && screenComboBox.Items.Count > 0)
                {
                    screenComboBox.SelectedIndex = 0;
                }

                Console.WriteLine($"Loaded {screenComboBox.Items.Count} screens");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading available screens: {ex.Message}");
            }
        }
        // Get friendly name for a screen device
        private string GetFriendlyScreenName(string deviceName)
        {
            try
            {
                // Extract the device name from the full path (e.g., \\.\DISPLAY1)
                string shortDeviceName = deviceName.Substring(deviceName.LastIndexOf('\\') + 1);

                // Try multiple methods to get the friendly name

                // Method 1: Using EnumDisplayDevices with the device name
                DISPLAY_DEVICE displayDevice = new DISPLAY_DEVICE();
                displayDevice.cb = Marshal.SizeOf(displayDevice);

                if (EnumDisplayDevices(deviceName, 0, ref displayDevice, 0))
                {
                    if (!string.IsNullOrEmpty(displayDevice.DeviceString))
                    {
                        return $"{shortDeviceName} - {displayDevice.DeviceString}";
                    }
                }

                uint deviceIndex = 0;
                DISPLAY_DEVICE device = new DISPLAY_DEVICE();
                device.cb = Marshal.SizeOf(device);

                while (EnumDisplayDevices(null, deviceIndex, ref device, 0))
                {
                    if (device.DeviceName.Equals(deviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(device.DeviceString))
                        {
                            return $"{shortDeviceName} - {device.DeviceString}";
                        }
                        break;
                    }

                    // Try to get monitor info for this adapter
                    DISPLAY_DEVICE monitor = new DISPLAY_DEVICE();
                    monitor.cb = Marshal.SizeOf(monitor);
                    uint monitorIndex = 0;

                    while (EnumDisplayDevices(device.DeviceName, monitorIndex, ref monitor, 0))
                    {
                        if (monitor.DeviceName.Equals(deviceName, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrEmpty(monitor.DeviceString))
                            {
                                return $"{shortDeviceName} - {monitor.DeviceString}";
                            }
                            break;
                        }
                        monitorIndex++;
                        monitor.cb = Marshal.SizeOf(monitor);
                    }

                    deviceIndex++;
                    device.cb = Marshal.SizeOf(device);
                }


                try
                {
                    using (var searcher = new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_DesktopMonitor"))
                    {
                        foreach (var monitor in searcher.Get())
                        {
                            string monitorName = monitor["Name"]?.ToString() ?? "";
                            string monitorDeviceId = monitor["DeviceID"]?.ToString() ?? "";
                            string monitorDescription = monitor["Description"]?.ToString() ?? "";

                            if (!string.IsNullOrEmpty(monitorName) && monitorName != "Default Monitor")
                            {
                                return $"{shortDeviceName} - {monitorName}";
                            }
                            else if (!string.IsNullOrEmpty(monitorDescription) && monitorDescription != "Default Monitor")
                            {
                                return $"{shortDeviceName} - {monitorDescription}";
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error getting monitor name via WMI: {ex.Message}");
                }

                // Fallback to just the device name if we couldn't get the friendly name
                return shortDeviceName;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error getting friendly screen name: {ex.Message}");
                return deviceName;
            }
        }

        // P/Invoke declarations for getting display device information
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool EnumDisplayDevices(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct DISPLAY_DEVICE
        {
            [MarshalAs(UnmanagedType.U4)]
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            [MarshalAs(UnmanagedType.U4)]
            public DisplayDeviceStateFlags StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [Flags]
        private enum DisplayDeviceStateFlags : int
        {
            AttachedToDesktop = 0x1,
            MultiDriver = 0x2,
            PrimaryDevice = 0x4,
            MirroringDriver = 0x8,
            VGACompatible = 0x16,
            Removable = 0x20,
            ModesPruned = 0x8000000,
            Remote = 0x4000000,
            Disconnect = 0x2000000
        }

        // Select screen - placeholder for now
        private void ScreenComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (screenComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    // Get the screen index from the Tag
                    if (selectedItem.Tag is int screenIndex)
                    {
                        // Save to config
                        ConfigManager.Instance.SetSelectedScreenIndex(screenIndex);
                        Console.WriteLine($"Selected screen index set to: {screenIndex}");

                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling screen selection change: {ex.Message}");
            }
        }

        private void ApiKeyPasswordBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                if (sender is PasswordBox passwordBox)
                {
                    string apiKey = passwordBox.Password.Trim();
                    string serviceType = ConfigManager.Instance.GetCurrentTranslationService();

                    if (!string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(serviceType))
                    {
                        // Add Api key to list
                        ConfigManager.Instance.AddApiKey(serviceType, apiKey);

                        // Clear textbox content
                        passwordBox.Password = "";

                        Console.WriteLine($"Added new API key for {serviceType}");


                        MessageBox.Show(
                            string.Format(LocalizationManager.Instance.Strings["Msg_ApiKeyAdded"], serviceType),
                            LocalizationManager.Instance.Strings["Title_ApiKeyAdded"],
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                }
            }
        }

        private void ViewApiKeysButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button button)
            {
                string serviceType = ConfigManager.Instance.GetCurrentTranslationService();

                if (!string.IsNullOrEmpty(serviceType))
                {
                    // Get list api key
                    List<string> apiKeys = ConfigManager.Instance.GetApiKeysList(serviceType);

                    // Show API keys management window
                    ApiKeysWindow apiKeysWindow = new ApiKeysWindow(serviceType, apiKeys);
                    apiKeysWindow.Owner = this;
                    apiKeysWindow.ShowDialog();
                }
            }
        }

        private void SaveApiKeysButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Get current service type
                string serviceType = ConfigManager.Instance.GetCurrentTranslationService();

                // Get the corresponding PasswordBox
                PasswordBox? passwordBox = null;

                switch (serviceType)
                {
                    case "Gemini":
                        passwordBox = geminiApiKeyPasswordBox;
                        break;
                    case "ChatGPT":
                        passwordBox = chatGptApiKeyPasswordBox;
                        break;
                    case "Mistral":
                        passwordBox = mistralApiKeyPasswordBox;
                        break;
                    case "Groq":
                        passwordBox = groqApiKeyPasswordBox;
                        break;
                    case "Custom API":
                        passwordBox = customApiKeyPasswordBox;
                        break;
                }

                if (passwordBox != null)
                {
                    string apiKey = passwordBox.Password.Trim();

                    if (!string.IsNullOrEmpty(apiKey))
                    {
                        // add Api key to list
                        ConfigManager.Instance.AddApiKey(serviceType, apiKey);

                        // Delete content in textbox
                        passwordBox.Password = "";

                        Console.WriteLine($"Added new API key for {serviceType}");

                        MessageBox.Show(
                            string.Format(LocalizationManager.Instance.Strings["Msg_ApiKeyAdded"], serviceType),
                            LocalizationManager.Instance.Strings["Title_ApiKeyAdded"],
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    else
                    {
                        MessageBox.Show(
                            LocalizationManager.Instance.Strings["Msg_PleaseEnterApiKey"],
                            LocalizationManager.Instance.Strings["Title_EmptyApiKey"],
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                    }
                }
                else
                {
                    MessageBox.Show(
                        string.Format(LocalizationManager.Instance.Strings["Msg_NoPasswordField"], serviceType),
                        LocalizationManager.Instance.Strings["Title_ConfigurationError"],
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving API key: {ex.Message}");
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_ErrorSavingApiKey"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }
        // Handler for application-level keyboard shortcuts
        private void Application_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // Forward to the central keyboard shortcuts handler
            KeyboardShortcuts.HandleKeyDown(e);
        }

        // Google Translate API Key changed
        private void GoogleTranslateApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                // string apiKey = googleTranslateApiKeyPasswordBox.Password.Trim();

                // // Update the config
                // ConfigManager.Instance.SetGoogleTranslateApiKey(apiKey);
                Console.WriteLine("Google Translate API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Google Translate API key: {ex.Message}");
            }
        }

        // Google Translate Service Type changed
        private void GoogleTranslateServiceTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (googleTranslateServiceTypeComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    bool isCloudApi = selectedItem.Content.ToString() == "Cloud API (paid)";

                    // Show/hide API key field based on selection
                    googleTranslateApiKeyLabel.Visibility = isCloudApi ? Visibility.Visible : Visibility.Collapsed;
                    googleTranslateApiKeyGrid.Visibility = isCloudApi ? Visibility.Visible : Visibility.Collapsed;
                    // viewGoogleTranslateKeysButton.Visibility = isCloudApi ? Visibility.Visible : Visibility.Collapsed;

                    // Save to config
                    ConfigManager.Instance.SetGoogleTranslateUseCloudApi(isCloudApi);
                    Console.WriteLine($"Google Translate service type set to: {(isCloudApi ? "Cloud API" : "Free Web Service")}");

                    // Trigger retranslation if the current service is Google Translate
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Google Translate")
                    {
                        Console.WriteLine("Google Translate service type changed. Triggering retranslation...");

                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Google Translate service type: {ex.Message}");
            }
        }

        // Google Translate API link click
        private void GoogleTranslateApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://cloud.google.com/translate/docs/setup");
        }

        // Helper method to check if a window instance is still valid
        private static bool IsWindowValid(Window window)
        {
            // Check if the window still exists in the application's window collection
            var windowCollection = System.Windows.Application.Current.Windows;
            for (int i = 0; i < windowCollection.Count; i++)
            {
                if (windowCollection[i] == window)
                {
                    return true;
                }
            }
            return false;
        }

        private void LoadSettingsFromMainWindow()
        {
            // Temporarily remove event handlers to prevent triggering changes during initialization
            sourceLanguageComboBox.SelectionChanged -= SourceLanguageComboBox_SelectionChanged;
            targetLanguageComboBox.SelectionChanged -= TargetLanguageComboBox_SelectionChanged;

            // Remove focus event handlers
            maxContextPiecesTextBox.LostFocus -= MaxContextPiecesTextBox_LostFocus;
            minContextSizeTextBox.LostFocus -= MinContextSizeTextBox_LostFocus;
            minChatBoxTextSizeTextBox.LostFocus -= MinChatBoxTextSizeTextBox_LostFocus;
            gameInfoTextBox.TextChanged -= GameInfoTextBox_TextChanged;
            minTextFragmentSizeTextBox.LostFocus -= MinTextFragmentSizeTextBox_LostFocus;
            minLetterConfidenceTextBox.LostFocus -= MinLetterConfidenceTextBox_LostFocus;
            minLineConfidenceTextBox.LostFocus -= MinLineConfidenceTextBox_LostFocus;
            lineSpacingFactorTextBox.LostFocus -= LineSpacingFactorTextBox_LostFocus;
            blockDetectionPowerTextBox.LostFocus -= BlockDetectionPowerTextBox_LostFocus;
            settleTimeTextBox.LostFocus -= SettleTimeTextBox_LostFocus;

            // Set context settings
            maxContextPiecesTextBox.Text = ConfigManager.Instance.GetMaxContextPieces().ToString();
            minContextSizeTextBox.Text = ConfigManager.Instance.GetMinContextSize().ToString();
            minChatBoxTextSizeTextBox.Text = ConfigManager.Instance.GetChatBoxMinTextSize().ToString();
            gameInfoTextBox.Text = ConfigManager.Instance.GetGameInfo();
            minTextFragmentSizeTextBox.Text = ConfigManager.Instance.GetMinTextFragmentSize().ToString();
            minLetterConfidenceTextBox.Text = ConfigManager.Instance.GetMinLetterConfidence().ToString(CultureInfo.InvariantCulture);
            minLineConfidenceTextBox.Text = ConfigManager.Instance.GetMinLineConfidence().ToString(CultureInfo.InvariantCulture);
            lineSpacingFactorTextBox.Text = ConfigManager.Instance.GetLineSpacingFactor().ToString(CultureInfo.InvariantCulture);

            // Reattach focus event handlers
            maxContextPiecesTextBox.LostFocus += MaxContextPiecesTextBox_LostFocus;
            minContextSizeTextBox.LostFocus += MinContextSizeTextBox_LostFocus;
            minChatBoxTextSizeTextBox.LostFocus += MinChatBoxTextSizeTextBox_LostFocus;
            gameInfoTextBox.TextChanged += GameInfoTextBox_TextChanged;
            minTextFragmentSizeTextBox.LostFocus += MinTextFragmentSizeTextBox_LostFocus;
            minLetterConfidenceTextBox.LostFocus += MinLetterConfidenceTextBox_LostFocus;
            minLineConfidenceTextBox.LostFocus += MinLineConfidenceTextBox_LostFocus;
            lineSpacingFactorTextBox.LostFocus += LineSpacingFactorTextBox_LostFocus;

            textSimilarThresholdTextBox.LostFocus += TextSimilarThresholdTextBox_LostFocus;
            SelectLanguagesFromConfig();
            ListHotKey_TextChanged();

            // Reattach event handlers
            sourceLanguageComboBox.SelectionChanged += SourceLanguageComboBox_SelectionChanged;
            targetLanguageComboBox.SelectionChanged += TargetLanguageComboBox_SelectionChanged;

            // Set text similar threshold from config
            textSimilarThresholdTextBox.Text = ConfigManager.Instance.GetTextSimilarThreshold().ToString(CultureInfo.InvariantCulture);

            // Set show icon signal
            showIconSignalCheckBox.IsChecked = ConfigManager.Instance.IsShowIconSignalEnabled();

            // Set auto set overlay background color
            autoSetOverlayBackgroundColorcheckBox.IsChecked = ConfigManager.Instance.IsAutoSetOverlayBackground();

            // Set auto merge overlapping text
            autoMergeOverlappingTextCheckBox.IsChecked = ConfigManager.Instance.IsAutoMergeOverlappingTextEnabled();

            // Set auto OCR
            AutoOCRCheckBox.IsChecked = ConfigManager.Instance.IsAutoOCREnabled();

            // Set HDR support
            hdrSupportCheckBox.IsChecked = ConfigManager.Instance.IsHDRSupportEnabled();

            translateAfterSelectAreaCheckBox.IsChecked = ConfigManager.Instance.IsTranslateAfterSelectAreaEnabled();

            // Close button behaviour
            string closeAction = ConfigManager.Instance.GetCloseButtonAction() switch
            {
                CloseButtonAction.MinimizeToTray => "tray",
                CloseButtonAction.Exit => "exit",
                _ => "ask",
            };
            closeButtonActionComboBox.SelectedItem = closeButtonActionComboBox.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => (string)item.Tag == closeAction);

            // Start with Windows: the scheduled task is the setting
            startWithWindowsCheckBox.IsChecked = StartupManager.IsEnabled();
            autostartMinimizedCheckBox.IsChecked = ConfigManager.Instance.IsAutostartMinimizedEnabled();

            // Set text color filter
            textColorFilterCheckBox.IsChecked = ConfigManager.Instance.IsTextColorFilterEnabled();
            ShowTextColorFilterColor(ConfigManager.Instance.GetTextColorFilterColor());
            textColorFilterToleranceTextBox.Text = ConfigManager.Instance.GetTextColorFilterTolerance().ToString(CultureInfo.InvariantCulture);

            // Set hot key enable
            hotKeyEnableCheckBox.IsChecked = ConfigManager.Instance.IsHotKeyEnabled();
            gamepadHotKeyEnableCheckBox.IsChecked = ConfigManager.Instance.IsGamepadHotKeyEnabled();
            UpdateGamepadStatus();

            // Translation speed
            llmPreferSpeedCheckBox.IsChecked = ConfigManager.Instance.IsLlmPreferSpeedEnabled();
            translationCacheCheckBox.IsChecked = ConfigManager.Instance.IsTranslationCacheEnabled();
            translationPrefetchCheckBox.IsChecked = ConfigManager.Instance.IsTranslationPrefetchEnabled();

            // Set audio option
            silenceThresholdTextBox.Text = ConfigManager.Instance.GetSilenceThreshold().ToString(CultureInfo.InvariantCulture);
            silenceDurationTextBox.Text = ConfigManager.Instance.GetSilenceDurationMs().ToString(CultureInfo.InvariantCulture);
            maxBufferSamplesTextBox.Text = ConfigManager.Instance.GetMaxBufferSamples().ToString(CultureInfo.InvariantCulture);
            whisperThreadCountTextBox.Text = ConfigManager.Instance.GetWhisperThreadCount().ToString(CultureInfo.InvariantCulture);
            SelectComboBoxItemByTag(audioCaptureModeComboBox, ConfigManager.Instance.GetAudioCaptureMode());
            SelectComboBoxItemByTag(vadModeComboBox, ConfigManager.Instance.GetAudioVadMode());
            sileroThresholdTextBox.Text = ConfigManager.Instance.GetSileroVadThreshold().ToString("0.##", CultureInfo.InvariantCulture);
            whisperReducedContextCheckBox.IsChecked = ConfigManager.Instance.GetWhisperReducedAudioContext();

            audioProcessingModelComboBox.SelectionChanged -= AudioProcessingModelComboBox_SelectionChanged;

            // Set audio processing model (provider-specific: whisper *.bin name or FunASR model folder name)
            string savedAudioModel = string.Equals(ConfigManager.Instance.GetAudioProcessingProvider(), "FunASR", StringComparison.OrdinalIgnoreCase)
                ? ConfigManager.Instance.GetFunAsrModel()
                : ConfigManager.Instance.GetAudioProcessingModel();
            foreach (var item in audioProcessingModelComboBox.Items)
            {
                string itemText = "";
                if (item is ComboBoxItem cbItem)
                {
                    itemText = cbItem.Content?.ToString() ?? "";
                }
                else
                {
                    itemText = item.ToString() ?? "";
                }
                if (string.Equals(itemText.Trim(), savedAudioModel, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"Found matching audio processing model: '{itemText}'");
                    audioProcessingModelComboBox.SelectedItem = item;
                    UpdateWhisperThreadCountVisibility(itemText);
                    break;
                }
            }

            // If config holds a stale/legacy value (e.g. a file name), fall back to the first available model
            if (audioProcessingModelComboBox.SelectedItem == null && audioProcessingModelComboBox.Items.Count > 0)
            {
                audioProcessingModelComboBox.SelectedIndex = 0;
            }

            audioProcessingModelComboBox.SelectionChanged += AudioProcessingModelComboBox_SelectionChanged;

            // Set Whisper runtime from config
            whisperRuntimeComboBox.SelectionChanged -= WhisperRuntimeComboBox_SelectionChanged;
            string savedRuntime = ConfigManager.Instance.GetWhisperRuntime();
            foreach (var item in whisperRuntimeComboBox.Items)
            {
                if (item is ComboBoxItem cbItem && string.Equals(cbItem.Tag?.ToString(), savedRuntime, StringComparison.OrdinalIgnoreCase))
                {
                    whisperRuntimeComboBox.SelectedItem = item;
                    break;
                }
            }
            // Set initial visibility for thread count (only show for CPU)
            UpdateWhisperThreadCountVisibility(savedRuntime);
            whisperRuntimeComboBox.SelectionChanged += WhisperRuntimeComboBox_SelectionChanged;

            // Set manga mode
            MangaModeCheckBox.IsChecked = ConfigManager.Instance.IsMangaModeEnabled();

            // Set multi selection area from config
            multiSelectionAreaCheckBox.IsChecked = ConfigManager.Instance.IsMultiSelectionAreaEnabled();
            LoadMultiAreaMode();
            windowSelectorAtStartupCheckBox.IsChecked = ConfigManager.Instance.IsWindowSelectorAtStartupEnabled();
            minimizeOnSelectAreaCheckBox.IsChecked = ConfigManager.Instance.IsMinimizeOnSelectAreaEnabled();
            if (!ConfigManager.Instance.IsMultiSelectionAreaEnabled())
            {
                isNeedShowMessage = true;
            }
            // Set OCR settings from config
            string savedOcrMethod = ConfigManager.Instance.GetOcrMethod();
            Console.WriteLine($"SettingsWindow: Loading OCR method '{savedOcrMethod}'");

            // Temporarily remove event handler to prevent triggering during initialization
            ocrMethodComboBox.SelectionChanged -= OcrMethodComboBox_SelectionChanged;

            // Find matching ComboBoxItem
            foreach (ComboBoxItem item in ocrMethodComboBox.Items)
            {
                string itemText = item.Content.ToString() ?? "";
                if (string.Equals(itemText, savedOcrMethod, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"Found matching OCR method: '{itemText}'");
                    ocrMethodComboBox.SelectedItem = item;
                    UpdateMangaModeVisibility(itemText);
                    break;
                }
            }

            // Re-attach event handler
            ocrMethodComboBox.SelectionChanged += OcrMethodComboBox_SelectionChanged;

            // Get auto-translate setting from config instead of MainWindow
            // This ensures the setting persists across application restarts
            autoTranslateCheckBox.IsChecked = ConfigManager.Instance.IsAutoTranslateEnabled();
            Console.WriteLine($"Settings window: Loading auto-translate from config: {ConfigManager.Instance.IsAutoTranslateEnabled()}");

            // Set leave translation onscreen setting
            leaveTranslationOnscreenCheckBox.IsChecked = ConfigManager.Instance.IsLeaveTranslationOnscreenEnabled();
            hideStaleTranslationCheckBox.IsChecked = ConfigManager.Instance.IsHideStaleTranslationEnabled();

            // Set block detection settings directly from BlockDetectionManager
            // Temporarily remove event handlers to prevent triggering changes
            blockDetectionPowerTextBox.LostFocus -= BlockDetectionPowerTextBox_LostFocus;
            settleTimeTextBox.LostFocus -= SettleTimeTextBox_LostFocus;


            blockDetectionPowerTextBox.Text = BlockDetectionManager.Instance.GetBlockDetectionScale().ToString("F2", CultureInfo.InvariantCulture);
            settleTimeTextBox.Text = ConfigManager.Instance.GetBlockDetectionSettleTime().ToString("F2", CultureInfo.InvariantCulture);

            Console.WriteLine($"SettingsWindow: Loaded block detection power: {blockDetectionPowerTextBox.Text}");
            Console.WriteLine($"SettingsWindow: Loaded settle time: {settleTimeTextBox.Text}");

            // Reattach event handlers
            blockDetectionPowerTextBox.LostFocus += BlockDetectionPowerTextBox_LostFocus;
            settleTimeTextBox.LostFocus += SettleTimeTextBox_LostFocus;

            // Set translation service from config
            string currentService = ConfigManager.Instance.GetCurrentTranslationService();

            // Temporarily remove event handler
            translationServiceComboBox.SelectionChanged -= TranslationServiceComboBox_SelectionChanged;

            foreach (ComboBoxItem item in translationServiceComboBox.Items)
            {
                if (string.Equals(item.Content.ToString(), currentService, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"Found matching translation service: '{item.Content}'");
                    translationServiceComboBox.SelectedItem = item;
                    break;
                }
            }

            // Re-attach event handler
            translationServiceComboBox.SelectionChanged += TranslationServiceComboBox_SelectionChanged;

            // Initialize API key for Gemini
            geminiApiKeyPasswordBox.Password = ConfigManager.Instance.GetGeminiApiKey();
            // Initialize API key for Custom API
            customApiKeyPasswordBox.Password = ConfigManager.Instance.GetCustomApiKey();
            // Initialize API key for Groq
            groqApiKeyPasswordBox.Password = ConfigManager.Instance.GetGroqApiKey();

            // Initialize Ollama settings
            ollamaUrlTextBox.Text = ConfigManager.Instance.GetOllamaUrl();
            ollamaPortTextBox.Text = ConfigManager.Instance.GetOllamaPort();
            ollamaModelTextBox.Text = ConfigManager.Instance.GetOllamaModel();
            ollamaTemperatureTextBox.Text = ConfigManager.Instance.GetOllamaTemperature().ToString(CultureInfo.InvariantCulture);
            ollamaTopPTextBox.Text = ConfigManager.Instance.GetOllamaTopP().ToString(CultureInfo.InvariantCulture);
            ollamaTopKTextBox.Text = ConfigManager.Instance.GetOllamaTopK().ToString(CultureInfo.InvariantCulture);

            // Initialize LM Studio settings
            lmstudioUrlTextBox.Text = ConfigManager.Instance.GetLMStudioUrl();
            lmstudioPortTextBox.Text = ConfigManager.Instance.GetLMStudioPort();
            lmstudioModelTextBox.Text = ConfigManager.Instance.GetLMStudioModel();

            // Update service-specific settings visibility based on selected service
            UpdateServiceSpecificSettings(currentService);

            // Load the current service's prompt
            LoadCurrentServicePrompt();

            // Load TTS settings

            // Temporarily remove TTS event handlers
            ttsEnabledCheckBox.Checked -= TtsEnabledCheckBox_CheckedChanged;
            ttsEnabledCheckBox.Unchecked -= TtsEnabledCheckBox_CheckedChanged;
            ttsServiceComboBox.SelectionChanged -= TtsServiceComboBox_SelectionChanged;
            elevenLabsVoiceComboBox.SelectionChanged -= ElevenLabsVoiceComboBox_SelectionChanged;
            googleTtsVoiceComboBox.SelectionChanged -= GoogleTtsVoiceComboBox_SelectionChanged;
            windowTTSVoiceComboBox.SelectionChanged -= WindowTTSVoiceComboBox_SelectionChanged;
            if (supertonicVoiceStyleComboBox != null)
                supertonicVoiceStyleComboBox.SelectionChanged -= SupertonicVoiceStyleComboBox_SelectionChanged;

            // Set TTS enabled state
            ttsEnabledCheckBox.IsChecked = ConfigManager.Instance.IsTtsEnabled();

            // Set Exclude character name
            excludeCharacterNameCheckBox.IsChecked = ConfigManager.Instance.IsExcludeCharacterNameEnabled();

            // Windows TTS speech rate and auto speed-up
            windowsTtsRateSlider.Value = WindowsTTSService.GetSpeechRate();
            windowsTtsRateValueText.Text = WindowsTTSService.GetSpeechRate().ToString(CultureInfo.InvariantCulture);
            ttsAutoSpeedUpCheckBox.IsChecked = ConfigManager.Instance.IsTtsAutoSpeedUpEnabled();
            ttsVolumeSlider.Value = ConfigManager.Instance.GetTtsVolume();
            ttsVolumeValueText.Text = $"{ConfigManager.Instance.GetTtsVolume()}%";

            // Set TTS service
            string ttsService = ConfigManager.Instance.GetTtsService();
            foreach (ComboBoxItem item in ttsServiceComboBox.Items)
            {
                if (string.Equals(item.Content.ToString(), ttsService, StringComparison.OrdinalIgnoreCase))
                {
                    ttsServiceComboBox.SelectedItem = item;
                    break;
                }
            }

            // Update service-specific settings visibility
            UpdateTtsServiceSpecificSettings(ttsService);

            // Set ElevenLabs API key
            elevenLabsApiKeyPasswordBox.Password = ConfigManager.Instance.GetElevenLabsApiKey();

            // Set ElevenLabs voice
            string elevenLabsVoiceId = ConfigManager.Instance.GetElevenLabsVoice();
            foreach (ComboBoxItem item in elevenLabsVoiceComboBox.Items)
            {
                if (string.Equals(item.Tag?.ToString(), elevenLabsVoiceId, StringComparison.OrdinalIgnoreCase))
                {
                    elevenLabsVoiceComboBox.SelectedItem = item;
                    break;
                }
            }

            // Set Window TTS voice
            string windowTTSvoiceId = ConfigManager.Instance.GetWindowsTtsVoice();
            foreach (ComboBoxItem item in windowTTSVoiceComboBox.Items)
            {
                if (string.Equals(item.Tag?.ToString(), windowTTSvoiceId, StringComparison.OrdinalIgnoreCase))
                {
                    windowTTSVoiceComboBox.SelectedItem = item;
                    break;
                }
            }

            // Set Google TTS API key
            googleTtsApiKeyPasswordBox.Password = ConfigManager.Instance.GetGoogleTtsApiKey();

            // Set Google TTS voice
            string googleVoiceId = ConfigManager.Instance.GetGoogleTtsVoice();
            foreach (ComboBoxItem item in googleTtsVoiceComboBox.Items)
            {
                if (string.Equals(item.Tag?.ToString(), googleVoiceId, StringComparison.OrdinalIgnoreCase))
                {
                    googleTtsVoiceComboBox.SelectedItem = item;
                    break;
                }
            }

            // Re-attach TTS event handlers
            ttsEnabledCheckBox.Checked += TtsEnabledCheckBox_CheckedChanged;
            ttsEnabledCheckBox.Unchecked += TtsEnabledCheckBox_CheckedChanged;
            ttsServiceComboBox.SelectionChanged += TtsServiceComboBox_SelectionChanged;
            elevenLabsVoiceComboBox.SelectionChanged += ElevenLabsVoiceComboBox_SelectionChanged;
            googleTtsVoiceComboBox.SelectionChanged += GoogleTtsVoiceComboBox_SelectionChanged;
            windowTTSVoiceComboBox.SelectionChanged += WindowTTSVoiceComboBox_SelectionChanged;
            if (supertonicVoiceStyleComboBox != null)
                supertonicVoiceStyleComboBox.SelectionChanged += SupertonicVoiceStyleComboBox_SelectionChanged;

            // Refresh Supertonic model status / voice list (so the user can
            // see at a glance whether the on-device model is ready, even if
            // Supertonic isn't currently the selected service).
            if (supertonicModelStatusText != null) RefreshSupertonicModelStatus();
            if (supertonicVoiceStyleComboBox != null) LoadSupertonicVoiceStyles();

            // Load ignore phrases
            LoadIgnorePhrases();

            // Load exclude regions
            LoadExcludeRegions();

            // Audio Processing settings — select provider from config (normalized: "Whisper" or "FunASR")
            string savedProvider = ConfigManager.Instance.GetAudioProcessingProvider();
            foreach (var item in audioProcessingProviderComboBox.Items)
            {
                if (item is ComboBoxItem cbItem && (cbItem.Content?.ToString() ?? "").StartsWith(savedProvider, StringComparison.OrdinalIgnoreCase))
                {
                    audioProcessingProviderComboBox.SelectedItem = cbItem;
                    break;
                }
            }
            if (audioProcessingProviderComboBox.SelectedItem == null && audioProcessingProviderComboBox.Items.Count > 0)
            {
                audioProcessingProviderComboBox.SelectedIndex = 0;
            }
            UpdateProviderDependentVisibility();

            // Load FunASR language + precision selections
            string funasrLang = ConfigManager.Instance.GetFunAsrLanguage();
            foreach (var item in funAsrLanguageComboBox.Items)
            {
                if (item is ComboBoxItem cb && string.Equals(cb.Tag?.ToString(), funasrLang, StringComparison.OrdinalIgnoreCase))
                {
                    funAsrLanguageComboBox.SelectedItem = cb;
                    break;
                }
            }
            string funasrPrec = ConfigManager.Instance.GetFunAsrModelPrecision();
            foreach (var item in funAsrPrecisionComboBox.Items)
            {
                if (item is ComboBoxItem cb && string.Equals(cb.Tag?.ToString(), funasrPrec, StringComparison.OrdinalIgnoreCase))
                {
                    funAsrPrecisionComboBox.SelectedItem = cb;
                    break;
                }
            }

            // openAiRealtimeApiKeyPasswordBox.Password = ConfigManager.Instance.GetOpenAiRealtimeApiKey();
            // Load Auto-translate for audio service
            // audioServiceAutoTranslateCheckBox.IsChecked = ConfigManager.Instance.IsAudioServiceAutoTranslateEnabled();

            // Load Clipboard Auto-Translate settings
            clipboardAutoTranslateCheckBox.IsChecked = ConfigManager.Instance.IsClipboardAutoTranslateEnabled();
            clipboardCopyResultCheckBox.IsChecked = ConfigManager.Instance.IsClipboardCopyResultEnabled();
            clipboardDebounceTextBox.Text = ConfigManager.Instance.GetClipboardDebounceMs().ToString();
            clipboardMaxCharsTextBox.Text = ConfigManager.Instance.GetClipboardMaxChars().ToString();
        }


        // ----- HotKeys tab -----

        // Display order of the hotkey table: function name, label key, name of the matching label in MainWindow
        private static readonly (string Function, string LabelKey, string MainWindowLabel)[] HotkeyRowDefinitions =
        {
            ("Start/Stop", "Lbl_StartStopTranslation", "hotKeyStartStop"),
            ("Overlay", "Lbl_ToggleOverlay", "hotKeyOverlay"),
            ("Setting", "Lbl_OpenSettings", "hotKeySetting"),
            ("Log", "Lbl_ToggleLog", "hotKeyLog"),
            ("Select Area", "Lbl_SelectArea", "hotKeySelectArea"),
            ("Clear Areas", "Lbl_ClearAllAreas", "hotKeyClearAreas"),
            ("Clear Selected Area", "Lbl_ClearSelectedArea", "hotKeyClearPreviousArea"),
            ("Show Area", "Lbl_ShowAreaBorder", "hotKeyShowArea"),
            ("Area 1", "Lbl_SelectArea1", "hotKeyArea1"),
            ("Area 2", "Lbl_SelectArea2", "hotKeyArea2"),
            ("Area 3", "Lbl_SelectArea3", "hotKeyArea3"),
            ("Area 4", "Lbl_SelectArea4", "hotKeyArea4"),
            ("Area 5", "Lbl_SelectArea5", "hotKeyArea5"),
            ("ChatBox","Lbl_ToggleChatBox", "hotKeyChatBox"),
            ("Audio Service", "Btn_AudioService", "hotKeyAudio"),
            ("Swap Languages", "Lbl_SwapLanguages", "hotKeySwapLanguages"),
            ("Retry Translation", "Lbl_TranslationRetry", "hotKeyRetryTranslate"),
            ("Select Exclude Region", "Lbl_SelectExcludeRegion", "hotKeyToggleExcludeRegions"),
        };

        private readonly ObservableCollection<HotkeySettingRow> _hotkeyRows = new ObservableCollection<HotkeySettingRow>();
        private HotkeySettingRow? _capturingHotkeyRow;
        private System.Windows.Threading.DispatcherTimer? _hotkeyStatusTimer;

        private void InitializeHotkeyRows()
        {
            foreach (var (function, labelKey, mainWindowLabel) in HotkeyRowDefinitions)
            {
                _hotkeyRows.Add(new HotkeySettingRow(function, labelKey, mainWindowLabel));
            }
            hotkeyItemsControl.ItemsSource = _hotkeyRows;

            LocalizationManager.Instance.PropertyChanged += (s, e) =>
            {
                foreach (var row in _hotkeyRows)
                {
                    row.RefreshText();
                }
                UpdateHotkeyConflicts();
                UpdateGamepadStatus();
            };

            GamepadShortcuts.CaptureProgress += OnGamepadCaptureProgress;
            GamepadShortcuts.CaptureCompleted += OnGamepadCaptureCompleted;
            GamepadShortcuts.ConnectionChanged += OnGamepadConnectionChanged;
            Closed += (s, e) =>
            {
                GamepadShortcuts.CaptureProgress -= OnGamepadCaptureProgress;
                GamepadShortcuts.CaptureCompleted -= OnGamepadCaptureCompleted;
                GamepadShortcuts.ConnectionChanged -= OnGamepadConnectionChanged;
                StopHotkeyCapture();
            };
        }

        // Reload all hotkeys from config into the Settings table and the MainWindow shortcut list
        public void ListHotKey_TextChanged()
        {
            foreach (var row in _hotkeyRows)
            {
                row.Hotkey = ConfigManager.Instance.GetHotKey(row.FunctionName);
                row.GamepadHotkey = row.SupportsGamepad ? ConfigManager.Instance.GetGamepadHotKey(row.FunctionName) : "";

                if (MainWindow.Instance.FindName(row.MainWindowLabelName) is TextBlock mainWindowLabel)
                {
                    mainWindowLabel.Text = row.HasHotkey ? KeyboardShortcuts.FormatForDisplay(row.Hotkey) : "—";
                }
            }
            UpdateHotkeyConflicts();
        }

        private void UpdateHotkeyConflicts()
        {
            foreach (var row in _hotkeyRows)
            {
                var other = _hotkeyRows.FirstOrDefault(r => r != row && KeyboardShortcuts.AreSameHotkey(r.Hotkey, row.Hotkey));
                row.ConflictText = other == null
                    ? null
                    : string.Format(LocalizationManager.Instance["Lbl_HotKeyConflictWith"], other.Label);

                var gamepadOther = _hotkeyRows.FirstOrDefault(r => r != row && GamepadShortcuts.AreSameCombo(r.GamepadHotkey, row.GamepadHotkey));
                row.GamepadConflictText = gamepadOther == null
                    ? null
                    : string.Format(LocalizationManager.Instance["Lbl_GamepadConflictWith"], gamepadOther.Label);
            }
        }

        private void HotkeyCaptureButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button { DataContext: HotkeySettingRow row } button)
                return;

            bool wasCapturingThisRow = _capturingHotkeyRow == row;
            StopHotkeyCapture();
            if (wasCapturingThisRow)
                return;

            _capturingHotkeyRow = row;
            row.IsCapturing = true;
            KeyboardShortcuts.SuspendHotkeys();
            HideHotkeyStatus();
            System.Windows.Input.Keyboard.Focus(button);
        }

        // Stop recording a keyboard hotkey or a gamepad combo, whichever is in progress
        private void StopHotkeyCapture()
        {
            StopGamepadCapture();

            if (_capturingHotkeyRow == null)
                return;

            _capturingHotkeyRow.IsCapturing = false;
            _capturingHotkeyRow.CaptureText = null;
            _capturingHotkeyRow = null;
            KeyboardShortcuts.ResumeHotkeys();
        }

        private void HotkeyCaptureButton_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            var row = _capturingHotkeyRow;
            if (row == null || (sender as FrameworkElement)?.DataContext != row)
                return;

            // Swallow everything while recording, including Space/Enter that would click the button
            e.Handled = true;

            var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
            var modifiers = System.Windows.Input.Keyboard.Modifiers;

            if (modifiers == System.Windows.Input.ModifierKeys.None)
            {
                if (key == System.Windows.Input.Key.Escape)
                {
                    StopHotkeyCapture();
                    return;
                }
                if (key == System.Windows.Input.Key.Back || key == System.Windows.Input.Key.Delete)
                {
                    StopHotkeyCapture();
                    AssignHotkey(row, "");
                    return;
                }
            }

            switch (KeyboardShortcuts.TryBuildHotkey(modifiers, key, out string hotkey))
            {
                case KeyboardShortcuts.HotkeyCaptureResult.ModifierOnly:
                    UpdateCapturePreview(row, modifiers);
                    break;
                case KeyboardShortcuts.HotkeyCaptureResult.NeedsModifier:
                    ShowHotkeyStatus(LocalizationManager.Instance["Msg_HotKeyNeedModifier"], isError: true);
                    break;
                case KeyboardShortcuts.HotkeyCaptureResult.Unsupported:
                    ShowHotkeyStatus(LocalizationManager.Instance["Msg_HotKeyUnsupportedKey"], isError: true);
                    break;
                case KeyboardShortcuts.HotkeyCaptureResult.Ok:
                    StopHotkeyCapture();
                    AssignHotkey(row, hotkey);
                    break;
            }
        }

        private void HotkeyCaptureButton_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            var row = _capturingHotkeyRow;
            if (row == null || (sender as FrameworkElement)?.DataContext != row)
                return;

            e.Handled = true;
            UpdateCapturePreview(row, System.Windows.Input.Keyboard.Modifiers);
        }

        private static void UpdateCapturePreview(HotkeySettingRow row, System.Windows.Input.ModifierKeys modifiers)
        {
            string prefix = KeyboardShortcuts.FormatModifiers(modifiers, " + ", forDisplay: true);
            row.CaptureText = prefix.Length > 0 ? prefix + "…" : null;
        }

        private void HotkeyCaptureButton_LostKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext == _capturingHotkeyRow)
            {
                StopHotkeyCapture();
            }
        }

        private void ClearHotkeyButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is HotkeySettingRow row)
            {
                StopHotkeyCapture();
                AssignHotkey(row, "");
            }
        }

        private void ResetHotkeysButton_Click(object sender, RoutedEventArgs e)
        {
            StopHotkeyCapture();

            var result = MessageBox.Show(
                LocalizationManager.Instance["Msg_HotKeyResetConfirm"],
                LocalizationManager.Instance["Btn_HotKeyReset"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
                return;

            ConfigManager.Instance.ResetHotKeysToDefault();
            ApplyHotkeyChanges();
        }

        // Save a new hotkey for a row ("" clears it), asking before taking the combination from another function
        private void AssignHotkey(HotkeySettingRow row, string hotkey)
        {
            if (!string.IsNullOrEmpty(hotkey))
            {
                var conflict = _hotkeyRows.FirstOrDefault(r => r != row && KeyboardShortcuts.AreSameHotkey(r.Hotkey, hotkey));
                if (conflict != null)
                {
                    var result = MessageBox.Show(
                        string.Format(LocalizationManager.Instance["Msg_HotKeyConflict"], KeyboardShortcuts.FormatForDisplay(hotkey), conflict.Label),
                        LocalizationManager.Instance["Title_HotKeyConflict"],
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (result != MessageBoxResult.Yes)
                        return;

                    ConfigManager.Instance.SetHotKey(conflict.FunctionName, "");
                }
            }

            ConfigManager.Instance.SetHotKey(row.FunctionName, hotkey);
            ApplyHotkeyChanges();
        }

        // ----- Gamepad combos -----

        private HotkeySettingRow? _capturingGamepadRow;

        private void GamepadCaptureButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button { DataContext: HotkeySettingRow row } button || !row.SupportsGamepad)
                return;

            bool wasCapturingThisRow = _capturingGamepadRow == row;
            StopHotkeyCapture();
            if (wasCapturingThisRow)
                return;

            _capturingGamepadRow = row;
            row.IsGamepadCapturing = true;
            GamepadShortcuts.BeginCapture();
            HideHotkeyStatus();
            System.Windows.Input.Keyboard.Focus(button);
        }

        private void StopGamepadCapture()
        {
            if (_capturingGamepadRow == null)
                return;

            _capturingGamepadRow.IsGamepadCapturing = false;
            _capturingGamepadRow.GamepadCaptureText = null;
            _capturingGamepadRow = null;
            GamepadShortcuts.EndCapture();
        }

        private void OnGamepadCaptureProgress(uint mask)
        {
            if (_capturingGamepadRow != null)
            {
                _capturingGamepadRow.GamepadCaptureText = GamepadShortcuts.FormatMaskForDisplay(mask) + " …";
            }
        }

        private void OnGamepadCaptureCompleted(uint mask)
        {
            var row = _capturingGamepadRow;
            if (row == null)
                return;

            if (GamepadShortcuts.CountButtons(mask) < GamepadShortcuts.MinComboButtons)
            {
                // Keep recording so the user can try again right away
                row.GamepadCaptureText = null;
                ShowHotkeyStatus(LocalizationManager.Instance["Msg_GamepadNeedTwoButtons"], isError: true);
                return;
            }

            StopHotkeyCapture();
            AssignGamepadHotkey(row, GamepadShortcuts.FormatCombo(mask));
        }

        // The keyboard still controls recording: Esc cancels, Backspace/Delete clears
        private void GamepadCaptureButton_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            var row = _capturingGamepadRow;
            if (row == null || (sender as FrameworkElement)?.DataContext != row)
                return;

            e.Handled = true;

            var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
            if (key == System.Windows.Input.Key.Escape)
            {
                StopHotkeyCapture();
            }
            else if (key == System.Windows.Input.Key.Back || key == System.Windows.Input.Key.Delete)
            {
                StopHotkeyCapture();
                AssignGamepadHotkey(row, "");
            }
        }

        private void GamepadCaptureButton_LostKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext == _capturingGamepadRow)
            {
                StopHotkeyCapture();
            }
        }

        private void ClearGamepadHotkeyButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is HotkeySettingRow row)
            {
                StopHotkeyCapture();
                AssignGamepadHotkey(row, "");
            }
        }

        // Save a new gamepad combo for a row ("" clears it), asking before taking the combo from another function
        private void AssignGamepadHotkey(HotkeySettingRow row, string combo)
        {
            if (!string.IsNullOrEmpty(combo))
            {
                var conflict = _hotkeyRows.FirstOrDefault(r => r != row && GamepadShortcuts.AreSameCombo(r.GamepadHotkey, combo));
                if (conflict != null)
                {
                    var result = MessageBox.Show(
                        string.Format(LocalizationManager.Instance["Msg_HotKeyConflict"], GamepadShortcuts.FormatForDisplay(combo), conflict.Label),
                        LocalizationManager.Instance["Title_HotKeyConflict"],
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (result != MessageBoxResult.Yes)
                        return;

                    ConfigManager.Instance.SetGamepadHotKey(conflict.FunctionName, "");
                }
            }

            ConfigManager.Instance.SetGamepadHotKey(row.FunctionName, combo);

            // Recording works while gamepad shortcuts are off, so turn them on when a combo is assigned;
            // otherwise the new combo would silently never fire
            if (!string.IsNullOrEmpty(combo) && gamepadHotKeyEnableCheckBox.IsChecked != true)
            {
                gamepadHotKeyEnableCheckBox.IsChecked = true;
            }

            ApplyHotkeyChanges();
        }

        private void GamepadHotKeyEnableCheckBox_CheckChange(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetGamepadHotKeyEnable(gamepadHotKeyEnableCheckBox.IsChecked == true);
            UpdateGamepadStatus();
        }

        private void OnGamepadConnectionChanged(object? sender, EventArgs e) => UpdateGamepadStatus();

        // Controllers are only polled while gamepad shortcuts are enabled, so the status is shown only then
        private void UpdateGamepadStatus()
        {
            if (!ConfigManager.Instance.IsGamepadHotKeyEnabled())
            {
                gamepadStatusText.Visibility = Visibility.Collapsed;
                return;
            }

            bool connected = GamepadShortcuts.IsAnyControllerConnected;
            gamepadStatusText.Text = LocalizationManager.Instance[connected ? "Lbl_GamepadConnected" : "Lbl_GamepadNotConnected"];
            gamepadStatusText.SetResourceReference(TextBlock.ForegroundProperty, connected ? "SuccessBrush" : "MutedBrush");
            gamepadStatusText.Visibility = Visibility.Visible;
        }

        private void ApplyHotkeyChanges()
        {
            KeyboardShortcuts.ReloadHotkeys();
            GamepadShortcuts.RefreshCombos();
            ListHotKey_TextChanged();
            ShowHotkeyStatus(LocalizationManager.Instance["Msg_HotKeyUpdateSuccess"], isError: false);
        }

        private void ShowHotkeyStatus(string message, bool isError)
        {
            statusUpdateHotKey.Text = message;
            statusUpdateHotKey.SetResourceReference(TextBlock.ForegroundProperty, isError ? "DangerBrush" : "SuccessBrush");
            statusUpdateHotKey.Visibility = Visibility.Visible;

            _hotkeyStatusTimer?.Stop();
            _hotkeyStatusTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(isError ? 4 : 2) };
            _hotkeyStatusTimer.Tick += (s, e) => HideHotkeyStatus();
            _hotkeyStatusTimer.Start();
        }

        private void HideHotkeyStatus()
        {
            _hotkeyStatusTimer?.Stop();
            statusUpdateHotKey.Visibility = Visibility.Collapsed;
        }

        // Language settings
        private void SourceLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Skip event if we're initializing
            if (_isInitializing)
            {
                return;
            }

            if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                string language = selectedItem.Content.ToString() ?? "ja";
                Console.WriteLine($"Settings: Source language changed to: {language}");

                // Save to config
                ConfigManager.Instance.SetSourceLanguage(language);

                // Update MainWindow source language
                if (MainWindow.Instance.sourceLanguageComboBox != null &&
                    MainWindow.FindLanguageItem(MainWindow.Instance.sourceLanguageComboBox, language) is ComboBoxItem mainItem)
                {
                    MainWindow.Instance.sourceLanguageComboBox.SelectedItem = mainItem;
                }

                // Reset the OCR hash to force a fresh comparison after changing source language
                Logic.Instance.ClearAllTextObjects();
                RefreshFirefoxModelStatusIfShown();
            }
        }

        private void TargetLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Skip event if we're initializing
            if (_isInitializing)
            {
                return;
            }

            if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                string language = selectedItem.Content.ToString() ?? "en";
                Console.WriteLine($"Settings: Target language changed to: {language}");

                // Save to config
                ConfigManager.Instance.SetTargetLanguage(language);

                // Update MainWindow target language
                if (MainWindow.Instance.targetLanguageComboBox != null &&
                    MainWindow.FindLanguageItem(MainWindow.Instance.targetLanguageComboBox, language) is ComboBoxItem mainItem)
                {
                    MainWindow.Instance.targetLanguageComboBox.SelectedItem = mainItem;
                }

                // Reset the OCR hash to force a fresh comparison after changing target language
                Logic.Instance.ClearAllTextObjects();
                RefreshFirefoxModelStatusIfShown();
            }
        }

        private void OcrMethodComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Skip event if we're initializing
            if (_isInitializing)
            {
                Console.WriteLine("Skipping OCR method change during initialization");
                return;
            }

            if (sender is ComboBox comboBox && comboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                string? ocrMethod = selectedItem.Content?.ToString();

                if (!string.IsNullOrEmpty(ocrMethod))
                {
                    Console.WriteLine($"Setting OCR method to: {ocrMethod}");

                    // Save to config
                    ConfigManager.Instance.SetOcrMethod(ocrMethod);

                    // Update UI
                    MainWindow.Instance.SetOcrMethod(ocrMethod);
                    UpdateMonitorWindowOcrMethod(ocrMethod);
                    UpdateMangaModeVisibility(ocrMethod);

                    if (ocrMethod != "Windows OCR")
                    {
                        checkLanguagePack.Visibility = Visibility.Collapsed;
                        checkLanguagePackButton.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        checkLanguagePack.Visibility = Visibility.Visible;
                        checkLanguagePackButton.Visibility = Visibility.Visible;
                    }
                    // Both engines are built in, so OCR is always available
                    MainWindow.Instance.OCRStatusEllipse.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(69, 176, 105)); // Green
                    MainWindow.Instance.OCRStatusText.Text = LocalizationManager.Instance.Strings["Btn_On"];

                }
            }
        }

        private void UpdateMonitorWindowOcrMethod(string ocrMethod)
        {
            // Update MonitorWindow OCR method selection
            if (MonitorWindow.Instance.ocrMethodComboBox != null)
            {
                foreach (ComboBoxItem item in MonitorWindow.Instance.ocrMethodComboBox.Items)
                {
                    if (string.Equals(item.Content.ToString(), ocrMethod, StringComparison.OrdinalIgnoreCase))
                    {
                        MonitorWindow.Instance.ocrMethodComboBox.SelectedItem = item;
                        break;
                    }
                }
            }
        }

        private void UpdateMangaModeVisibility(string? ocrMethod)
        {
            bool showMangaMode = string.Equals(ocrMethod, "OneOCR", StringComparison.OrdinalIgnoreCase);

            if (!showMangaMode && MangaModeCheckBox != null && (MangaModeCheckBox.IsChecked ?? false))
            {
                Console.WriteLine("Disabling Manga Mode because OCR method is not OneOCR.");

                if (_isInitializing)
                {
                    MangaModeCheckBox.IsChecked = false;
                    ConfigManager.Instance.SetMangaMode(false);
                }
                else
                {
                    MangaModeCheckBox.IsChecked = false;
                }
            }

            if (MangaModeLabel != null)
            {
                MangaModeLabel.Visibility = showMangaMode ? Visibility.Visible : Visibility.Collapsed;
            }

            if (MangaModeCheckBox != null)
            {
                MangaModeCheckBox.Visibility = showMangaMode ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void AutoTranslateCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            // Skip if initializing to prevent overriding values from config
            if (_isInitializing)
            {
                return;
            }

            bool isEnabled = autoTranslateCheckBox.IsChecked ?? false;
            Console.WriteLine($"Settings window: Auto-translate changed to {isEnabled}");

            // Update auto translate setting in MainWindow
            // This will also save to config and update the UI
            MainWindow.Instance.SetAutoTranslateEnabled(isEnabled);

            // Update MonitorWindow CheckBox if needed
            if (MonitorWindow.Instance.autoTranslateCheckBox != null)
            {
                MonitorWindow.Instance.autoTranslateCheckBox.IsChecked = autoTranslateCheckBox.IsChecked;
            }
        }

        private void LeaveTranslationOnscreenCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            // Skip if initializing
            if (_isInitializing)
                return;

            bool isEnabled = leaveTranslationOnscreenCheckBox.IsChecked ?? false;
            ConfigManager.Instance.SetLeaveTranslationOnscreenEnabled(isEnabled);
            Console.WriteLine($"Leave translation onscreen enabled: {isEnabled}");
        }

        // Language swap button handler
        public void SwapLanguagesButton_Click(object? sender, RoutedEventArgs e)
        {
            MainWindow.Instance.SwapLanguages();
        }

        // Select the source/target languages saved in config, falling back to the MainWindow selection
        private void SelectLanguagesFromConfig()
        {
            string? source = ConfigManager.Instance.GetSourceLanguage();
            if (string.IsNullOrEmpty(source))
                source = (MainWindow.Instance.sourceLanguageComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();

            string? target = ConfigManager.Instance.GetTargetLanguage();
            if (string.IsNullOrEmpty(target))
                target = (MainWindow.Instance.targetLanguageComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();

            if (MainWindow.FindLanguageItem(sourceLanguageComboBox, source) is ComboBoxItem sourceItem)
                sourceLanguageComboBox.SelectedItem = sourceItem;
            if (MainWindow.FindLanguageItem(targetLanguageComboBox, target) is ComboBoxItem targetItem)
                targetLanguageComboBox.SelectedItem = targetItem;
        }

        // Mirror a TTS on/off change made on the MainWindow toolbar without re-running the change handler
        public static void SyncTtsEnabled()
        {
            var window = _instance;
            if (window == null)
                return;

            window.ttsEnabledCheckBox.Checked -= window.TtsEnabledCheckBox_CheckedChanged;
            window.ttsEnabledCheckBox.Unchecked -= window.TtsEnabledCheckBox_CheckedChanged;
            window.ttsEnabledCheckBox.IsChecked = ConfigManager.Instance.IsTtsEnabled();
            window.ttsEnabledCheckBox.Checked += window.TtsEnabledCheckBox_CheckedChanged;
            window.ttsEnabledCheckBox.Unchecked += window.TtsEnabledCheckBox_CheckedChanged;
        }

        // Mirror a language change made elsewhere (MainWindow toolbar) without re-running the change handlers
        public static void SyncLanguageSelection()
        {
            var window = _instance;
            if (window == null)
                return;

            window.sourceLanguageComboBox.SelectionChanged -= window.SourceLanguageComboBox_SelectionChanged;
            window.targetLanguageComboBox.SelectionChanged -= window.TargetLanguageComboBox_SelectionChanged;
            window.SelectLanguagesFromConfig();
            window.RefreshFirefoxModelStatusIfShown();
            window.sourceLanguageComboBox.SelectionChanged += window.SourceLanguageComboBox_SelectionChanged;
            window.targetLanguageComboBox.SelectionChanged += window.TargetLanguageComboBox_SelectionChanged;
        }

        // Mirror a translation service change made elsewhere (MainWindow toolbar) without re-running the change handlers
        public static void SyncTranslationServiceSelection()
        {
            var window = _instance;
            if (window == null || !IsWindowValid(window))
                return;

            string currentService = ConfigManager.Instance.GetCurrentTranslationService();

            window.translationServiceComboBox.SelectionChanged -= window.TranslationServiceComboBox_SelectionChanged;
            foreach (ComboBoxItem item in window.translationServiceComboBox.Items)
            {
                if (string.Equals(item.Content.ToString(), currentService, StringComparison.OrdinalIgnoreCase))
                {
                    window.translationServiceComboBox.SelectedItem = item;
                    break;
                }
            }
            window.translationServiceComboBox.SelectionChanged += window.TranslationServiceComboBox_SelectionChanged;

            // Keep service-specific settings and prompt in sync
            window.UpdateServiceSpecificSettings(currentService);
            window.LoadCurrentServicePrompt();
        }

        // Block detection settings
        private void BlockDetectionPowerTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // Skip if initializing to prevent overriding values from config
            if (_isInitializing)
            {
                return;
            }

            // Update block detection power in MonitorWindow
            if (MonitorWindow.Instance.blockDetectionPowerTextBox != null)
            {
                MonitorWindow.Instance.blockDetectionPowerTextBox.Text = blockDetectionPowerTextBox.Text;
            }

            // Update BlockDetectionManager if applicable
            if (float.TryParse(blockDetectionPowerTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out float power))
            {
                // Note: SetBlockDetectionScale will save to config
                BlockDetectionManager.Instance.SetBlockDetectionScale(power);
                // Reset hash to force recalculation of text blocks
                Logic.Instance.ResetHash();
            }
            else
            {
                // If text is invalid, reset to the current value from BlockDetectionManager
                blockDetectionPowerTextBox.Text = BlockDetectionManager.Instance.GetBlockDetectionScale().ToString("F2", CultureInfo.InvariantCulture);
            }
        }

        private void SettleTimeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // Skip if initializing to prevent overriding values from config
            if (_isInitializing)
            {
                return;
            }

            // Update settle time in ConfigManager
            if (float.TryParse(settleTimeTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out float settleTime) && settleTime >= 0)
            {
                ConfigManager.Instance.SetBlockDetectionSettleTime(settleTime);
                Console.WriteLine($"Block detection settle time set to: {settleTime:F2} seconds");

                // Reset hash to force recalculation of text blocks
                Logic.Instance.ResetHash();
            }
            else
            {
                // If text is invalid, reset to the current value from ConfigManager
                settleTimeTextBox.Text = ConfigManager.Instance.GetBlockDetectionSettleTime().ToString("F2", CultureInfo.InvariantCulture);
            }
        }

        // Translation service changed
        private void TranslationServiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Skip event if we're initializing
            Console.WriteLine($"SettingsWindow.TranslationServiceComboBox_SelectionChanged called (isInitializing: {_isInitializing})");
            if (_isInitializing)
            {
                Console.WriteLine("Skipping translation service change during initialization");
                return;
            }

            try
            {
                if (translationServiceComboBox == null)
                {
                    Console.WriteLine("Translation service combo box not initialized yet");
                    return;
                }

                if (translationServiceComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string selectedService = selectedItem.Content.ToString() ?? "Gemini";

                    Console.WriteLine($"SettingsWindow translation service changed to: '{selectedService}'");

                    // Save the selected service to config
                    ConfigManager.Instance.SetTranslationService(selectedService);

                    // Keep the MainWindow toolbar quick picker in sync
                    MainWindow.SyncTranslationServiceQuickSelection();

                    // Update service-specific settings visibility
                    UpdateServiceSpecificSettings(selectedService);

                    // Load the prompt for the selected service
                    LoadCurrentServicePrompt();

                    // Retranslation is handled by MainWindow.SyncTranslationServiceQuickSelection()
                    // when the toolbar selection actually changes; if the toolbar already
                    // matched the new service, trigger it here.
                    if (MainWindow.Instance != null
                        && MainWindow.Instance.translationServiceQuickComboBox != null
                        && ReferenceEquals(
                            MainWindow.Instance.translationServiceQuickComboBox.SelectedItem,
                            MainWindow.FindTranslationServiceItem(MainWindow.Instance.translationServiceQuickComboBox, selectedService)))
                    {
                        Logic.Instance.ResetHash();
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error handling translation service change: {ex.Message}");
            }
        }

        // Load prompt for the currently selected translation service
        private void LoadCurrentServicePrompt()
        {
            try
            {
                if (translationServiceComboBox == null || promptTemplateTextBox == null)
                {
                    Console.WriteLine("Translation service controls not initialized yet. Skipping prompt loading.");
                    return;
                }

                if (translationServiceComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string selectedService = selectedItem.Content.ToString() ?? "Gemini";
                    string prompt = ConfigManager.Instance.GetServicePrompt(selectedService);

                    // Update the text box
                    promptTemplateTextBox.Text = prompt;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading prompt template: {ex.Message}");
            }
        }

        // Save prompt button clicked
        private void SavePromptButton_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentPrompt();
        }

        // Text box lost focus - save prompt
        private void PromptTemplateTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            SaveCurrentPrompt();
        }

        // Save the current prompt to the selected service
        private void SaveCurrentPrompt()
        {
            if (translationServiceComboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                string selectedService = selectedItem.Content.ToString() ?? "Gemini";
                string prompt = promptTemplateTextBox.Text;

                if (!string.IsNullOrWhiteSpace(prompt))
                {
                    // Save to config
                    bool success = ConfigManager.Instance.SaveServicePrompt(selectedService, prompt);

                    if (success)
                    {
                        statusPrompt.Visibility = Visibility.Visible;
                        statusPrompt.Foreground = new SolidColorBrush(System.Windows.Media.Colors.Green);
                        // Auto close status after 1.5 second
                        var timer = new System.Windows.Threading.DispatcherTimer
                        {
                            Interval = TimeSpan.FromSeconds(1.5)
                        };

                        timer.Tick += (s, e) =>
                        {
                            statusPrompt.Visibility = Visibility.Collapsed;
                            timer.Stop();
                        };

                        timer.Start();
                    }
                }
            }
        }

        private void RestoreDefaultPromptButton_Click(object sender, RoutedEventArgs e)
        {
            // Restore the default prompt for the selected service
            if (translationServiceComboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                string selectedService = selectedItem.Content.ToString() ?? "Gemini";
                string defaultPrompt = ConfigManager.Instance.GetDefaultServicePrompt(selectedService);

                if (!string.IsNullOrWhiteSpace(defaultPrompt))
                {
                    promptTemplateTextBox.Text = defaultPrompt;
                }
            }
        }

        // ----- Firefox Translations (offline) models -----

        private System.Threading.CancellationTokenSource? _firefoxDownloadCts;
        private int _firefoxStatusVersion;

        // The model chain for the current languages; null (with a reason shown) when it cannot be resolved
        private List<FirefoxTranslationModels.Pair>? GetFirefoxChain(out string? reason)
        {
            reason = null;
            string sourceSetting = ConfigManager.Instance.GetSourceLanguage();
            string? source = FirefoxTranslationModels.ToFirefoxCode(sourceSetting);
            string? target = FirefoxTranslationModels.ToFirefoxCode(ConfigManager.Instance.GetTargetLanguage());
            if (source == null)
            {
                reason = LocalizationManager.Instance.Strings["Lbl_FirefoxStatusAuto"];
                return null;
            }
            if (target == null)
                return null;
            var chain = FirefoxTranslationModels.ResolveChain(source, target);
            if (chain.Count == 0)
            {
                reason = LocalizationManager.Instance.Strings["Lbl_FirefoxStatusSameLanguage"];
                return null;
            }
            return chain;
        }

        /// <summary>Show which models the current languages need and whether they are downloaded.</summary>
        private async Task RefreshFirefoxModelStatusAsync()
        {
            if (_firefoxDownloadCts != null)
                return; // the download shows its own progress

            int version = ++_firefoxStatusVersion;
            var strings = LocalizationManager.Instance.Strings;
            firefoxModelDownloadButton.IsEnabled = false;
            firefoxModelDeleteButton.IsEnabled = false;

            var chain = GetFirefoxChain(out string? reason);
            if (chain == null)
            {
                firefoxModelStatusText.Text = reason ?? "";
                return;
            }

            firefoxModelStatusText.Text = strings["Lbl_FirefoxChecking"];
            IReadOnlyDictionary<string, FirefoxTranslationModels.PairModel>? catalog = null;
            string? catalogError = null;
            try
            {
                catalog = await FirefoxTranslationModels.GetCatalogAsync();
            }
            catch (Exception ex)
            {
                catalogError = ex.Message;
            }
            if (version != _firefoxStatusVersion)
                return; // languages changed meanwhile

            var lines = new List<string>();
            bool canDownload = catalog != null;
            bool anyInstalled = false;
            foreach (var pair in chain)
            {
                string? installed = FirefoxTranslationModels.ReadInstalledVersion(pair);
                anyInstalled |= installed != null;
                FirefoxTranslationModels.PairModel? offered = null;
                bool isOffered = catalog?.TryGetValue(pair.ToString(), out offered) == true;

                if (catalog != null && !isOffered)
                {
                    lines.Add(string.Format(strings["Lbl_FirefoxStatusUnavailable"], pair));
                    canDownload = false;
                }
                else if (installed != null && (offered == null || offered.Version == installed))
                {
                    lines.Add(string.Format(strings["Lbl_FirefoxStatusInstalled"], pair, installed));
                }
                else if (installed != null && offered != null)
                {
                    lines.Add(string.Format(strings["Lbl_FirefoxStatusUpdate"], pair, installed, offered.Version));
                }
                else
                {
                    lines.Add(string.Format(strings["Lbl_FirefoxStatusMissing"], pair,
                        offered != null ? FirefoxTranslationModels.FormatSize(offered.TotalSize) : "?"));
                }
            }

            bool allInstalled = chain.All(FirefoxTranslationModels.IsInstalled);
            bool needsDownload = chain.Any(p =>
            {
                string? installed = FirefoxTranslationModels.ReadInstalledVersion(p);
                return installed == null || (catalog != null && catalog.TryGetValue(p.ToString(), out var m) && m.Version != installed);
            });

            if (chain.Count > 1)
                lines.Add(strings["Lbl_FirefoxPivotNote"]);
            if (catalogError != null && !allInstalled)
                lines.Add(string.Format(strings["Lbl_FirefoxStatusOffline"], catalogError));

            firefoxModelStatusText.Text = string.Join("\n", lines);
            firefoxModelDownloadButton.IsEnabled = canDownload && needsDownload;
            firefoxModelDeleteButton.IsEnabled = anyInstalled;
        }

        private async void FirefoxModelDownloadButton_Click(object sender, RoutedEventArgs e)
        {
            var chain = GetFirefoxChain(out _);
            if (chain == null || _firefoxDownloadCts != null)
                return;

            var strings = LocalizationManager.Instance.Strings;
            _firefoxDownloadCts = new System.Threading.CancellationTokenSource();
            firefoxModelDownloadButton.IsEnabled = false;
            firefoxModelDeleteButton.IsEnabled = false;
            firefoxModelProgressBar.Value = 0;
            firefoxModelProgressBar.Visibility = Visibility.Visible;

            var progress = new Progress<(string Message, int Percent)>(p =>
            {
                firefoxModelProgressBar.Value = p.Percent;
                if (p.Message.Length > 0)
                    firefoxModelStatusText.Text = p.Message;
            });

            try
            {
                // The models being replaced may be loaded
                FirefoxTranslationService.Unload();
                await FirefoxTranslationModels.DownloadAsync(chain, progress, _firefoxDownloadCts.Token);
                Logic.Instance.ResetHash();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firefox Translations] Download failed: {ex}");
                MessageBox.Show(string.Format(strings["Msg_FirefoxDownloadFailed"], ex.Message),
                    strings["Title_FirefoxTranslations"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _firefoxDownloadCts.Dispose();
                _firefoxDownloadCts = null;
                firefoxModelProgressBar.Visibility = Visibility.Collapsed;
                await RefreshFirefoxModelStatusAsync();
            }
        }

        private async void FirefoxModelDeleteButton_Click(object sender, RoutedEventArgs e)
        {
            var chain = GetFirefoxChain(out _);
            if (chain == null)
                return;
            var installed = chain.Where(FirefoxTranslationModels.IsInstalled).ToList();
            if (installed.Count == 0)
                return;

            var strings = LocalizationManager.Instance.Strings;
            if (MessageBox.Show(string.Format(strings["Msg_FirefoxConfirmDelete"], string.Join(", ", installed)),
                    strings["Title_FirefoxTranslations"], MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try
            {
                FirefoxTranslationService.Unload();
                foreach (var pair in installed)
                    FirefoxTranslationModels.Delete(pair);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firefox Translations] Delete failed: {ex.Message}");
                MessageBox.Show(ex.Message, strings["Title_FirefoxTranslations"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
            await RefreshFirefoxModelStatusAsync();
        }

        // The languages changed: the offline service may need other models
        private void RefreshFirefoxModelStatusIfShown()
        {
            if (firefoxModelPanel != null && firefoxModelPanel.Visibility == Visibility.Visible)
                _ = RefreshFirefoxModelStatusAsync();
        }

        // Update service-specific settings visibility
        private void UpdateServiceSpecificSettings(string selectedService)
        {
            try
            {
                bool isOllamaSelected = selectedService == "Ollama";
                bool isLMStudioSelected = selectedService == "LM Studio";
                bool isGeminiSelected = selectedService == "Gemini";
                bool isCustomApiSelected = selectedService == "Custom API";
                bool isChatGptSelected = selectedService == "ChatGPT";
                bool isMistralSelected = selectedService == "Mistral";
                bool isGoogleTranslateSelected = selectedService == "Google Translate";
                bool isYandexSelected = selectedService == "Yandex";
                bool isGroqSelected = selectedService == "Groq";
                bool isMicrosoftSelected = selectedService == "Microsoft";
                bool isFirefoxSelected = selectedService == FirefoxTranslationService.ServiceName;

                // Make sure the window is fully loaded and controls are initialized
                if (ollamaUrlLabel == null || ollamaUrlTextBox == null ||
                    ollamaPortLabel == null || ollamaPortTextBox == null ||
                    ollamaModelLabel == null || ollamaModelGrid == null ||
                    ollamaTemperatureLabel == null || ollamaTemperatureTextBox == null ||
                    ollamaTopPLabel == null || ollamaTopPTextBox == null ||
                    ollamaTopKLabel == null || ollamaTopKTextBox == null ||
                    lmstudioUrlLabel == null || lmstudioUrlTextBox == null ||
                    lmstudioPortLabel == null || lmstudioPortTextBox == null ||
                    lmstudioModelLabel == null || lmstudioModelGrid == null ||
                    geminiApiKeyLabel == null || geminiApiKeyPasswordBox == null ||
                    geminiModelLabel == null || geminiModelGrid == null ||
                    customApiKeyLabel == null || customApiKeyPasswordBox == null ||
                    customApiModelLabel == null || customApiModelGrid == null ||
                    groqApiKeyLabel == null || groqApiKeyPasswordBox == null ||
                    groqModelLabel == null || groqModelGrid == null ||
                    mistralApiKeyLabel == null || mistralApiKeyPasswordBox == null ||
                    mistralModelLabel == null || mistralModelGrid == null ||
                    chatGptApiKeyLabel == null || chatGptApiKeyGrid == null ||
                    chatGptModelLabel == null || chatGptModelGrid == null ||
                    googleTranslateApiKeyLabel == null || googleTranslateApiKeyGrid == null ||
                    googleTranslateServiceTypeLabel == null || googleTranslateServiceTypeComboBox == null ||
                    microsoftApiKeyLabel == null || microsoftLegacyKeyPasswordBox == null ||
                    viewMicrosoftKeysButton == null || SaveMicrosoftKeysButton == null ||
                    microsoftLegacyModeCheckBox == null)
                {
                    Console.WriteLine("UI elements not initialized yet. Skipping visibility update.");
                    return;
                }

                // Show/hide Gemini-specific settings
                geminiApiKeyLabel.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;
                geminiApiKeyPasswordBox.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;
                geminiApiKeyHelpText.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;
                geminiModelLabel.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;
                geminiModelGrid.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;
                viewGeminiKeysButton.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;
                SaveGeminiKeysButton.Visibility = isGeminiSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Custom API-specific settings
                customApiKeyLabel.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiKeyPasswordBox.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiModelLabel.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiModelGrid.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                viewCustomApiKeysButton.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                SaveCustomApiKeysButton.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiUrlLabel.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiUrlTextBox.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiEndpointHint.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiModelLabel.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiModelGrid.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;
                customApiNoteTextBlock.Visibility = isCustomApiSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Groq-specific settings
                groqApiKeyLabel.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;
                groqApiKeyPasswordBox.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;
                groqApiKeyHelpText.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;
                groqModelLabel.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;
                groqModelGrid.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;
                viewGroqKeysButton.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;
                SaveGroqKeysButton.Visibility = isGroqSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Mistral-specific settings
                mistralApiKeyLabel.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;
                mistralApiKeyPasswordBox.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;
                mistralApiKeyHelpText.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;
                mistralModelLabel.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;
                mistralModelGrid.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;
                viewMistralKeysButton.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;
                SaveMistralKeysButton.Visibility = isMistralSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Ollama-specific settings
                ollamaUrlLabel.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaUrlGrid.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaPortLabel.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaPortTextBox.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaModelLabel.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaModelGrid.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaTemperatureLabel.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaTemperatureTextBox.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaTopPLabel.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaTopPTextBox.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaTopKLabel.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;
                ollamaTopKTextBox.Visibility = isOllamaSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide LM Studio-specific settings
                lmstudioUrlLabel.Visibility = isLMStudioSelected ? Visibility.Visible : Visibility.Collapsed;
                lmstudioUrlGrid.Visibility = isLMStudioSelected ? Visibility.Visible : Visibility.Collapsed;
                lmstudioPortLabel.Visibility = isLMStudioSelected ? Visibility.Visible : Visibility.Collapsed;
                lmstudioPortTextBox.Visibility = isLMStudioSelected ? Visibility.Visible : Visibility.Collapsed;
                lmstudioModelLabel.Visibility = isLMStudioSelected ? Visibility.Visible : Visibility.Collapsed;
                lmstudioModelGrid.Visibility = isLMStudioSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide ChatGPT-specific settings
                chatGptApiKeyLabel.Visibility = isChatGptSelected ? Visibility.Visible : Visibility.Collapsed;
                chatGptApiKeyGrid.Visibility = isChatGptSelected ? Visibility.Visible : Visibility.Collapsed;
                chatGptModelLabel.Visibility = isChatGptSelected ? Visibility.Visible : Visibility.Collapsed;
                chatGptModelGrid.Visibility = isChatGptSelected ? Visibility.Visible : Visibility.Collapsed;
                viewChatGptKeysButton.Visibility = isChatGptSelected ? Visibility.Visible : Visibility.Collapsed;
                SaveChatGptKeysButton.Visibility = isChatGptSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Google Translate-specific settings
                googleTranslateServiceTypeLabel.Visibility = isGoogleTranslateSelected ? Visibility.Visible : Visibility.Collapsed;
                googleTranslateServiceTypeComboBox.Visibility = isGoogleTranslateSelected ? Visibility.Visible : Visibility.Collapsed;
                googleFreeFallbackLabel.Visibility = isGoogleTranslateSelected ? Visibility.Visible : Visibility.Collapsed;
                googleFreeFallbackComboBox.Visibility = isGoogleTranslateSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Firefox Translations (offline) model settings
                firefoxModelLabel.Visibility = isFirefoxSelected ? Visibility.Visible : Visibility.Collapsed;
                firefoxModelPanel.Visibility = isFirefoxSelected ? Visibility.Visible : Visibility.Collapsed;
                if (isFirefoxSelected)
                    _ = RefreshFirefoxModelStatusAsync();

                // Hide prompt template for Google Translate / Yandex / Microsoft / Firefox Translations
                bool showPromptTemplate = !isGoogleTranslateSelected && !isYandexSelected && !isMicrosoftSelected && !isFirefoxSelected;

                // API key is only visible for Google Translate if Cloud API is selected
                bool showGoogleTranslateApiKey = isGoogleTranslateSelected &&
                    (googleTranslateServiceTypeComboBox.SelectedItem as ComboBoxItem)?.Content.ToString() == "Cloud API (paid)";

                googleTranslateApiKeyLabel.Visibility = showGoogleTranslateApiKey ? Visibility.Visible : Visibility.Collapsed;
                googleTranslateApiKeyGrid.Visibility = showGoogleTranslateApiKey ? Visibility.Visible : Visibility.Collapsed;
                // viewGoogleTranslateKeysButton.Visibility = showGoogleTranslateApiKey ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide prompt template and related controls for Google Translate
                promptLabel.Visibility = showPromptTemplate ? Visibility.Visible : Visibility.Collapsed;
                promptTemplateTextBox.Visibility = showPromptTemplate ? Visibility.Visible : Visibility.Collapsed;
                savePromptButton.Visibility = showPromptTemplate ? Visibility.Visible : Visibility.Collapsed;
                restoreDefaultPromptButton.Visibility = showPromptTemplate ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Microsoft-specific settings
                // microsoftApiKeyLabel.Visibility = isMicrosoftSelected ? Visibility.Visible : Visibility.Collapsed;
                // microsoftLegacyKeyPasswordBox.Visibility = isMicrosoftSelected ? Visibility.Visible : Visibility.Collapsed;
                // viewMicrosoftKeysButton.Visibility = isMicrosoftSelected ? Visibility.Visible : Visibility.Collapsed;
                // SaveMicrosoftKeysButton.Visibility = isMicrosoftSelected ? Visibility.Visible : Visibility.Collapsed;
                microsoftLegacyModeCheckBox.Visibility = isMicrosoftSelected ? Visibility.Visible : Visibility.Collapsed;

                // Load service-specific settings if they're being shown
                if (isGeminiSelected)
                {
                    geminiApiKeyPasswordBox.Password = ConfigManager.Instance.GetGeminiApiKey();

                    // Set selected Gemini model
                    string geminiModel = ConfigManager.Instance.GetGeminiModel();

                    // Temporarily remove event handlers to avoid triggering changes
                    geminiModelComboBox.SelectionChanged -= GeminiModelComboBox_SelectionChanged;

                    // First try to find exact match in dropdown items
                    bool found = false;
                    foreach (ComboBoxItem item in geminiModelComboBox.Items)
                    {
                        if (string.Equals(item.Content?.ToString(), geminiModel, StringComparison.OrdinalIgnoreCase))
                        {
                            geminiModelComboBox.SelectedItem = item;
                            found = true;
                            break;
                        }
                    }

                    // If not found in dropdown, set as custom text
                    if (!found)
                    {
                        geminiModelComboBox.Text = geminiModel;
                    }

                    // Reattach event handler
                    geminiModelComboBox.SelectionChanged += GeminiModelComboBox_SelectionChanged;
                }
                else if (isGroqSelected)
                {
                    groqApiKeyPasswordBox.Password = ConfigManager.Instance.GetGroqApiKey();

                    // Set selected Groq model
                    string groqModel = ConfigManager.Instance.GetGroqModel();

                    // Temporarily remove event handlers to avoid triggering changes
                    groqModelComboBox.SelectionChanged -= GroqModelComboBox_SelectionChanged;

                    // First try to find exact match in dropdown items
                    bool found = false;
                    foreach (ComboBoxItem item in groqModelComboBox.Items)
                    {
                        if (string.Equals(item.Content?.ToString(), groqModel, StringComparison.OrdinalIgnoreCase))
                        {
                            groqModelComboBox.SelectedItem = item;
                            found = true;
                            break;
                        }
                    }

                    // If not found in dropdown, set as custom text
                    if (!found)
                    {
                        groqModelComboBox.Text = groqModel;
                    }

                    // Reattach event handler
                    groqModelComboBox.SelectionChanged += GroqModelComboBox_SelectionChanged;
                }
                else if (isCustomApiSelected)
                {
                    customApiKeyPasswordBox.Password = ConfigManager.Instance.GetCustomApiKey();
                    // Temporarily remove event handlers to avoid triggering changes
                    customApiUrlTextBox.LostFocus -= CustomApiUrlTextBox_LostFocus;
                    customApiUrlTextBox.Text = ConfigManager.Instance.GetCustomApiUrl();
                    UpdateCustomApiEndpointHint();

                    // Temporarily remove event handlers to avoid triggering changes
                    customApiModelTextBox.TextChanged -= CustomApiModelTextBox_TextChanged;

                    // Set selected Custom API model
                    customApiModelTextBox.Text = ConfigManager.Instance.GetCustomApiModel();

                    // Reattach event handler
                    customApiModelTextBox.TextChanged += CustomApiModelTextBox_TextChanged;
                    customApiUrlTextBox.LostFocus += CustomApiUrlTextBox_LostFocus;

                    // Do not save or retranslate when programmatically loading the saved value.
                    customApiThinkingCheckBox.Checked -= CustomApiThinkingCheckBox_CheckedChanged;
                    customApiThinkingCheckBox.Unchecked -= CustomApiThinkingCheckBox_CheckedChanged;
                    customApiThinkingCheckBox.Indeterminate -= CustomApiThinkingCheckBox_CheckedChanged;
                    customApiThinkingCheckBox.IsChecked = ConfigManager.Instance.GetCustomApiThinking();
                    customApiThinkingCheckBox.Checked += CustomApiThinkingCheckBox_CheckedChanged;
                    customApiThinkingCheckBox.Unchecked += CustomApiThinkingCheckBox_CheckedChanged;
                    customApiThinkingCheckBox.Indeterminate += CustomApiThinkingCheckBox_CheckedChanged;

                }
                else if (isMistralSelected)
                {
                    mistralApiKeyPasswordBox.Password = ConfigManager.Instance.GetMistralApiKey();

                    // Set selected Mistral model
                    string mistralModel = ConfigManager.Instance.GetMistralModel();

                    // Temporarily remove event handlers to avoid triggering changes
                    mistralModelComboBox.SelectionChanged -= MistralModelComboBox_SelectionChanged;

                    // First try to find exact match in dropdown items
                    bool found = false;
                    foreach (ComboBoxItem item in mistralModelComboBox.Items)
                    {
                        if (string.Equals(item.Content?.ToString(), mistralModel, StringComparison.OrdinalIgnoreCase))
                        {
                            mistralModelComboBox.SelectedItem = item;
                            found = true;
                            break;
                        }
                    }

                    // If not found in dropdown, set as custom text
                    if (!found)
                    {
                        mistralModelComboBox.Text = mistralModel;
                    }

                    // Reattach event handler
                    mistralModelComboBox.SelectionChanged += MistralModelComboBox_SelectionChanged;
                }
                else if (isMicrosoftSelected)
                {
                    microsoftLegacyKeyPasswordBox.Password = ConfigManager.Instance.GetMicrosoftApiKey();
                    microsoftLegacyModeCheckBox.IsChecked = ConfigManager.Instance.GetMicrosoftLegacySignatureMode();
                }
                else if (isOllamaSelected)
                {
                    ollamaUrlTextBox.Text = ConfigManager.Instance.GetOllamaUrl();
                    ollamaPortTextBox.Text = ConfigManager.Instance.GetOllamaPort();
                    ollamaModelTextBox.Text = ConfigManager.Instance.GetOllamaModel();
                    ollamaTemperatureTextBox.Text = ConfigManager.Instance.GetOllamaTemperature().ToString(CultureInfo.InvariantCulture);
                    ollamaTopPTextBox.Text = ConfigManager.Instance.GetOllamaTopP().ToString(CultureInfo.InvariantCulture);
                    ollamaTopKTextBox.Text = ConfigManager.Instance.GetOllamaTopK().ToString(CultureInfo.InvariantCulture);
                }
                else if (isLMStudioSelected)
                {
                    lmstudioUrlTextBox.Text = ConfigManager.Instance.GetLMStudioUrl();
                    lmstudioPortTextBox.Text = ConfigManager.Instance.GetLMStudioPort();
                    lmstudioModelTextBox.Text = ConfigManager.Instance.GetLMStudioModel();
                }
                else if (isChatGptSelected)
                {
                    chatGptApiKeyPasswordBox.Password = ConfigManager.Instance.GetChatGptApiKey();

                    // Set selected model
                    string model = ConfigManager.Instance.GetChatGptModel();

                    // First try to find exact match in dropdown items
                    bool found = false;
                    foreach (ComboBoxItem item in chatGptModelComboBox.Items)
                    {
                        if (string.Equals(item.Content?.ToString(), model, StringComparison.OrdinalIgnoreCase))
                        {
                            chatGptModelComboBox.SelectedItem = item;
                            found = true;
                            break;
                        }
                    }

                    // If not found in dropdown, set as custom text
                    if (!found)
                    {
                        chatGptModelComboBox.Text = model;
                    }
                }
                else if (isGoogleTranslateSelected)
                {
                    // Set Google Translate service type
                    bool useCloudApi = ConfigManager.Instance.GetGoogleTranslateUseCloudApi();

                    // Temporarily remove event handler
                    googleTranslateServiceTypeComboBox.SelectionChanged -= GoogleTranslateServiceTypeComboBox_SelectionChanged;

                    googleTranslateServiceTypeComboBox.SelectedIndex = useCloudApi ? 1 : 0; // 0 = Free, 1 = Cloud API

                    // Reattach event handler
                    googleTranslateServiceTypeComboBox.SelectionChanged += GoogleTranslateServiceTypeComboBox_SelectionChanged;

                    // Set API key if using Cloud API
                    if (useCloudApi)
                    {
                        googleTranslateApiKeyPasswordBox.Password = ConfigManager.Instance.GetGoogleTranslateApiKey();
                    }

                    // Fallback service while the free service is rate limited
                    googleFreeFallbackComboBox.SelectionChanged -= GoogleFreeFallbackComboBox_SelectionChanged;
                    SelectComboBoxItemByTag(googleFreeFallbackComboBox, ConfigManager.Instance.GetGoogleFreeFallbackService());
                    googleFreeFallbackComboBox.SelectionChanged += GoogleFreeFallbackComboBox_SelectionChanged;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating service-specific settings: {ex.Message}");
            }
        }

        private void AdjustOverlayConfig_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Create options window
                var optionsWindow = new OverlayOptionsWindow();

                // Set the owner to ensure it appears on top of this window
                optionsWindow.Owner = this;

                // Make this window appear in front
                this.Topmost = false;
                this.Topmost = true;

                // Show the dialog
                var result = optionsWindow.ShowDialog();

                // If user clicked OK, styling will already be applied by the options window
                if (result == true)
                {
                    Console.WriteLine("Chat box options updated");

                    // Create and start the flash animation for visual feedback
                    CreateFlashAnimation(overlayConfig);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error showing options dialog: {ex.Message}");
            }
        }

        private void CreateFlashAnimation(System.Windows.Controls.Button button)
        {
            try
            {
                // Get the current background brush
                SolidColorBrush? currentBrush = button.Background as SolidColorBrush;

                if (currentBrush != null)
                {
                    // Need to freeze the original brush to animate its clone
                    currentBrush = currentBrush.Clone();
                    System.Windows.Media.Color originalColor = currentBrush.Color;

                    // Create a new brush for animation
                    SolidColorBrush animBrush = new SolidColorBrush(originalColor);
                    button.Background = animBrush;

                    // Create color animation for the brush's Color property
                    var animation = new ColorAnimation
                    {
                        From = originalColor,
                        To = Colors.LightGreen,
                        Duration = new Duration(TimeSpan.FromMilliseconds(200)),
                        AutoReverse = true,
                        FillBehavior = FillBehavior.Stop // Stop the animation when complete
                    };

                    // Apply the animation to the brush's Color property
                    animBrush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating flash animation: {ex.Message}");
            }
        }

        private void UpdateTtsServiceSpecificSettings(string selectedService)
        {
            try
            {
                bool isElevenLabsSelected = selectedService == "ElevenLabs";
                bool isGoogleTtsSelected = selectedService == "Google Cloud TTS";
                bool isWindowTtsSelected = selectedService == "Windows TTS";
                bool isSupertonicSelected = selectedService == "Supertonic";

                // Make sure the window is fully loaded and controls are initialized
                if (elevenLabsApiKeyLabel == null || elevenLabsApiKeyGrid == null ||
                    elevenLabsApiKeyHelpText == null || elevenLabsVoiceLabel == null ||
                    elevenLabsVoiceComboBox == null || googleTtsApiKeyLabel == null ||
                    googleTtsApiKeyGrid == null || googleTtsVoiceLabel == null ||
                    googleTtsVoiceComboBox == null || windowTTSVoiceLabel == null || windowTTSVoiceComboBox == null)
                {
                    Console.WriteLine("TTS UI elements not initialized yet. Skipping visibility update.");
                    return;
                }

                // Init combobox window TTS


                // Show/hide ElevenLabs-specific settings
                elevenLabsApiKeyLabel.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;
                elevenLabsApiKeyGrid.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;
                elevenLabsApiKeyHelpText.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;
                elevenLabsVoiceLabel.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;
                elevenLabsVoiceComboBox.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;
                elevenLabsModelLabel.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;
                elevenLabsModelComboBox.Visibility = isElevenLabsSelected ? Visibility.Visible : Visibility.Collapsed;

                // Hide custom voice controls when ElevenLabs is not selected
                if (!isElevenLabsSelected)
                {
                    elevenLabsCustomVoiceLabel.Visibility = Visibility.Collapsed;
                    elevenLabsCustomVoiceTextBox.Visibility = Visibility.Collapsed;
                }

                // Show/hide Google TTS-specific settings
                googleTtsApiKeyLabel.Visibility = isGoogleTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                googleTtsApiKeyGrid.Visibility = isGoogleTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                googleTtsVoiceLabel.Visibility = isGoogleTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                googleTtsVoiceComboBox.Visibility = isGoogleTtsSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Window TTS-specific settings
                windowTTSVoiceLabel.Visibility = isWindowTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                windowTTSVoiceComboBox.Visibility = isWindowTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                windowsTTSGuide.Visibility = isWindowTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                windowsTtsRateLabel.Visibility = isWindowTtsSelected ? Visibility.Visible : Visibility.Collapsed;
                windowsTtsRateGrid.Visibility = isWindowTtsSelected ? Visibility.Visible : Visibility.Collapsed;

                // Show/hide Supertonic TTS-specific settings
                if (supertonicSettingsGroupBox != null)
                {
                    supertonicSettingsGroupBox.Visibility = isSupertonicSelected ? Visibility.Visible : Visibility.Collapsed;
                }
                // Load service-specific settings if they're being shown
                if (isElevenLabsSelected)
                {
                    elevenLabsApiKeyPasswordBox.Password = ConfigManager.Instance.GetElevenLabsApiKey();

                    // Set selected voice - check if it's a preset or custom
                    string voiceId = ConfigManager.Instance.GetElevenLabsVoice();
                    bool foundPreset = false;
                    foreach (ComboBoxItem item in elevenLabsVoiceComboBox.Items)
                    {
                        if (item.Tag?.ToString() != "custom" && string.Equals(item.Tag?.ToString(), voiceId, StringComparison.OrdinalIgnoreCase))
                        {
                            elevenLabsVoiceComboBox.SelectedItem = item;
                            foundPreset = true;
                            elevenLabsCustomVoiceLabel.Visibility = Visibility.Collapsed;
                            elevenLabsCustomVoiceTextBox.Visibility = Visibility.Collapsed;
                            break;
                        }
                    }
                    // If not a preset voice, select "Custom" and show the textbox
                    if (!foundPreset && !string.IsNullOrWhiteSpace(voiceId))
                    {
                        foreach (ComboBoxItem item in elevenLabsVoiceComboBox.Items)
                        {
                            if (item.Tag?.ToString() == "custom")
                            {
                                elevenLabsVoiceComboBox.SelectedItem = item;
                                break;
                            }
                        }
                        elevenLabsCustomVoiceTextBox.Text = voiceId;
                        elevenLabsCustomVoiceLabel.Visibility = Visibility.Visible;
                        elevenLabsCustomVoiceTextBox.Visibility = Visibility.Visible;
                    }

                    // Set selected model
                    string modelId = ConfigManager.Instance.GetElevenLabsModel();
                    foreach (ComboBoxItem item in elevenLabsModelComboBox.Items)
                    {
                        if (string.Equals(item.Tag?.ToString(), modelId, StringComparison.OrdinalIgnoreCase))
                        {
                            elevenLabsModelComboBox.SelectedItem = item;
                            break;
                        }
                    }
                }
                else if (isGoogleTtsSelected)
                {
                    googleTtsApiKeyPasswordBox.Password = ConfigManager.Instance.GetGoogleTtsApiKey();

                    // Set selected voice
                    string voiceId = ConfigManager.Instance.GetGoogleTtsVoice();
                    foreach (ComboBoxItem item in googleTtsVoiceComboBox.Items)
                    {
                        if (string.Equals(item.Tag?.ToString(), voiceId, StringComparison.OrdinalIgnoreCase))
                        {
                            googleTtsVoiceComboBox.SelectedItem = item;
                            break;
                        }
                    }
                }
                else if (isWindowTtsSelected)
                {
                    // Set selected voice
                    string voiceId = ConfigManager.Instance.GetWindowsTtsVoice();
                    foreach (ComboBoxItem item in windowTTSVoiceComboBox.Items)
                    {
                        if (string.Equals(item.Content?.ToString(), voiceId, StringComparison.OrdinalIgnoreCase))
                        {
                            windowTTSVoiceComboBox.SelectedItem = item;
                            break;
                        }
                    }
                }
                else if (isSupertonicSelected)
                {
                    // Supertonic - on-device, no API key needed
                    RefreshSupertonicModelStatus();
                    LoadSupertonicVoiceStyles();
                    if (supertonicTotalStepsTextBox != null)
                        supertonicTotalStepsTextBox.Text =
                            ConfigManager.Instance.GetSupertonicTotalSteps()
                                .ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (supertonicSpeedTextBox != null)
                        supertonicSpeedTextBox.Text =
                            ConfigManager.Instance.GetSupertonicSpeed()
                                .ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating TTS service-specific settings: {ex.Message}");
            }
        }

        // Gemini API Key changed
        private void GeminiApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // string apiKey = geminiApiKeyPasswordBox.Password.Trim();

                // // Update the config
                // ConfigManager.Instance.SetGeminiApiKey(apiKey);
                Console.WriteLine("Gemini API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Gemini API key: {ex.Message}");
            }
        }

        // Custom API Key changed
        private void CustomApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // string apiKey = geminiApiKeyPasswordBox.Password.Trim();

                // // Update the config
                // ConfigManager.Instance.SetGeminiApiKey(apiKey);
                Console.WriteLine("Custom API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Custom API key: {ex.Message}");
            }
        }

        // Groq API Key changed
        private void GroqApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // string apiKey = geminiApiKeyPasswordBox.Password.Trim();

                // // Update the config
                // ConfigManager.Instance.SetGeminiApiKey(apiKey);
                Console.WriteLine("Groq API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Groq API key: {ex.Message}");
            }
        }

        // Microsoft legacy key changed
        private void MicrosoftLegacyKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                Console.WriteLine("Microsoft legacy API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Microsoft API key: {ex.Message}");
            }
        }

        private void MicrosoftLegacyModeCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                bool enabled = microsoftLegacyModeCheckBox.IsChecked ?? false;
                ConfigManager.Instance.SetMicrosoftLegacySignatureMode(enabled);
                Console.WriteLine($"Microsoft legacy signature mode changed: {enabled}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Microsoft legacy mode: {ex.Message}");
            }
        }

        // Mistral API Key changed
        private void MistralApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                Console.WriteLine("Mistral API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Mistral API key: {ex.Message}");
            }
        }

        // Ollama URL changed
        private void OllamaUrlTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string url = ollamaUrlTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(url))
            {
                ConfigManager.Instance.SetOllamaUrl(url);
            }
        }

        // LM Studio URL changed
        private void LMStudioUrlTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string url = lmstudioUrlTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(url))
            {
                ConfigManager.Instance.SetLMStudioUrl(url);
            }
        }

        // Ollama Port changed
        private void OllamaPortTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string port = ollamaPortTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(port))
            {
                // Validate that the port is a number
                if (int.TryParse(port, out _))
                {
                    ConfigManager.Instance.SetOllamaPort(port);
                }
                else
                {
                    // Reset to default if invalid
                    ollamaPortTextBox.Text = "11434";
                }
            }
        }

        // LMStudio Port changed
        private void LMStudioPortTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string port = lmstudioPortTextBox.Text.Trim();
            if (!string.IsNullOrEmpty(port))
            {
                // Validate that the port is a number
                if (int.TryParse(port, out _))
                {
                    ConfigManager.Instance.SetLMStudioPort(port);
                }
                else
                {
                    // Reset to default if invalid
                    lmstudioPortTextBox.Text = "1234";
                }
            }
        }

        // Ollama Model changed
        private void OllamaModelTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Skip if initializing or if the sender isn't the expected TextBox
            if (_isInitializing || sender != ollamaModelTextBox)
                return;

            string sanitizedModel = ollamaModelTextBox.Text.Trim();


            // Save valid model to config
            ConfigManager.Instance.SetOllamaModel(sanitizedModel);
            Console.WriteLine($"Ollama model set to: {sanitizedModel}");

            // Trigger retranslation if the current service is Ollama
            if (ConfigManager.Instance.GetCurrentTranslationService() == "Ollama")
            {
                Console.WriteLine("Ollama model changed. Triggering retranslation...");

                // Reset the hash to force a retranslation
                Logic.Instance.ResetHash();

                // Clear any existing text objects to refresh the display
                Logic.Instance.ClearAllTextObjects();
            }
        }

        // Ollama Temperature changed
        private void OllamaTemperatureTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isInitializing || sender != ollamaTemperatureTextBox)
                return;

            string text = ollamaTemperatureTextBox.Text.Trim();
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float temperature))
            {
                ConfigManager.Instance.SetOllamaTemperature(temperature);
                Console.WriteLine($"Ollama temperature set to: {temperature}");
            }
        }

        // Ollama Top P changed
        private void OllamaTopPTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isInitializing || sender != ollamaTopPTextBox)
                return;

            string text = ollamaTopPTextBox.Text.Trim();
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float topP))
            {
                ConfigManager.Instance.SetOllamaTopP(topP);
                Console.WriteLine($"Ollama top_p set to: {topP}");
            }
        }

        // Ollama Top K changed
        private void OllamaTopKTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isInitializing || sender != ollamaTopKTextBox)
                return;

            string text = ollamaTopKTextBox.Text.Trim();
            if (int.TryParse(text, out int topK))
            {
                ConfigManager.Instance.SetOllamaTopK(topK);
                Console.WriteLine($"Ollama top_k set to: {topK}");
            }
        }

        // LM Studio Model changed
        private void LMStudioModelTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Skip if initializing or if the sender isn't the expected TextBox
            if (_isInitializing || sender != lmstudioModelTextBox)
                return;

            string sanitizedModel = lmstudioModelTextBox.Text.Trim();


            // Save valid model to config
            ConfigManager.Instance.SetLMStudioModel(sanitizedModel);
            Console.WriteLine($"LM Studio model set to: {sanitizedModel}");

            // Trigger retranslation if the current service is LM Studio
            if (ConfigManager.Instance.GetCurrentTranslationService() == "LM Studio")
            {
                Console.WriteLine("LM Studio model changed. Triggering retranslation...");

                // Reset the hash to force a retranslation
                Logic.Instance.ResetHash();

                // Clear any existing text objects to refresh the display
                Logic.Instance.ClearAllTextObjects();
            }
        }

        // Model downloader instance
        private readonly OllamaModelDownloader _modelDownloader = new OllamaModelDownloader();

        private async void TestModelButton_Click(object sender, RoutedEventArgs e)
        {
            string model = ollamaModelTextBox.Text.Trim();
            await _modelDownloader.TestAndDownloadModel(model);
        }

        private void ViewModelsButton_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://ollama.com/search");
        }

        private void ViewModelsButtonLMStudio_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://lmstudio.ai/models");
        }

        private void GeminiApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://ai.google.dev/tutorials/setup");
        }

        private void GroqApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://console.groq.com/keys");
        }

        private void MistralApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://docs.mistral.ai/getting-started");
        }

        private void GeminiModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model;

                // Handle both dropdown selection and manually typed values
                if (geminiModelComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    model = selectedItem.Content?.ToString() ?? ConfigManager.DEFAULT_GEMINI_MODEL;
                }
                else
                {
                    // For manually entered text
                    model = geminiModelComboBox.Text?.Trim() ?? ConfigManager.DEFAULT_GEMINI_MODEL;
                }

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetGeminiModel(model);
                    Console.WriteLine($"Gemini model set to: {model}");

                    // Trigger retranslation if the current service is Gemini
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Gemini")
                    {
                        Console.WriteLine("Gemini model changed. Triggering retranslation...");

                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Gemini model: {ex.Message}");
            }
        }
        private void CustomApiUrlTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string url = customApiUrlTextBox.Text?.Trim() ?? "";

                // Save to config
                ConfigManager.Instance.SetCustomApiUrl(url);
                Console.WriteLine($"Custom API URL set to: {url}");

                // Trigger retranslation if the current service is Custom API
                if (ConfigManager.Instance.GetCurrentTranslationService() == "Custom API")
                {
                    Console.WriteLine("Custom API URL changed. Triggering retranslation...");

                    // Reset the hash to force a retranslation
                    Logic.Instance.ResetHash();

                    // Clear any existing text objects to refresh the display
                    Logic.Instance.ClearAllTextObjects();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Custom API URL: {ex.Message}");
            }
        }

        // Shows the URL requests are sent to, so a base URL turning into .../chat/completions is not a surprise
        private void UpdateCustomApiEndpointHint()
        {
            string url = customApiUrlTextBox.Text?.Trim() ?? "";
            customApiEndpointHint.Text = url.Length == 0
                ? LocalizationManager.Instance.Strings["Msg_CustomApiUrlExample"]
                : string.Format(LocalizationManager.Instance.Strings["Msg_CustomApiSendsTo"], CustomApiTranslationService.ResolveEndpoint(url));
        }

        private void CustomApiUrlTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCustomApiEndpointHint();
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string url = customApiUrlTextBox.Text?.Trim() ?? "";

                // Save to config
                ConfigManager.Instance.SetCustomApiUrl(url);
                Console.WriteLine($"Custom API URL set to: {url}");

                // Trigger retranslation if the current service is Custom API
                if (ConfigManager.Instance.GetCurrentTranslationService() == "Custom API")
                {
                    Console.WriteLine("Custom API URL changed. Triggering retranslation...");

                    // Reset the hash to force a retranslation
                    Logic.Instance.ResetHash();

                    // Clear any existing text objects to refresh the display
                    Logic.Instance.ClearAllTextObjects();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Custom API URL: {ex.Message}");
            }
        }

        private void CustomApiThinkingCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                bool? enabled = customApiThinkingCheckBox.IsChecked;
                ConfigManager.Instance.SetCustomApiThinking(enabled);
                string state = enabled.HasValue ? (enabled.Value ? "enabled" : "disabled") : "server default";
                Console.WriteLine($"Custom API thinking {state}");

                // Trigger retranslation so the new setting applies to what is on screen
                if (ConfigManager.Instance.GetCurrentTranslationService() == "Custom API")
                {
                    Logic.Instance.ResetHash();
                    Logic.Instance.ClearAllTextObjects();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Custom API thinking setting: {ex.Message}");
            }
        }

        private void CustomApiModelTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model = customApiModelTextBox.Text?.Trim() ?? "";

                // Save to config
                ConfigManager.Instance.SetCustomApiModel(model);
                Console.WriteLine($"Custom API model set to: {model}");

                // Trigger retranslation if the current service is Custom API
                if (ConfigManager.Instance.GetCurrentTranslationService() == "Custom API")
                {
                    Console.WriteLine("Custom API model changed. Triggering retranslation...");

                    // Reset the hash to force a retranslation
                    Logic.Instance.ResetHash();

                    // Clear any existing text objects to refresh the display
                    Logic.Instance.ClearAllTextObjects();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Custom API model: {ex.Message}");
            }
        }

        private void GroqModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model;

                // Handle both dropdown selection and manually typed values
                if (groqModelComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    model = selectedItem.Content?.ToString() ?? "openai/gpt-oss-120b";
                }
                else
                {
                    // For manually entered text
                    model = groqModelComboBox.Text?.Trim() ?? "openai/gpt-oss-120b";
                }

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetGroqModel(model);
                    Console.WriteLine($"Groq model set to: {model}");

                    // Trigger retranslation if the current service is Groq
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Groq")
                    {
                        Console.WriteLine("Groq model changed. Triggering retranslation...");

                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Groq model: {ex.Message}");
            }
        }

        private void MistralModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model;

                // Handle both dropdown selection and manually typed values
                if (mistralModelComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    model = selectedItem.Content?.ToString() ?? ConfigManager.DEFAULT_MISTRAL_MODEL;
                }
                else
                {
                    // For manually entered text
                    model = mistralModelComboBox.Text?.Trim() ?? ConfigManager.DEFAULT_MISTRAL_MODEL;
                }

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetMistralModel(model);
                    Console.WriteLine($"Mistral model set to: {model}");

                    // Trigger retranslation if the current service is Mistral
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Mistral")
                    {
                        Console.WriteLine("Mistral model changed. Triggering retranslation...");

                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Mistral model: {ex.Message}");
            }
        }

        private void ViewGeminiModelsButton_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://ai.google.dev/gemini-api/docs/models");
        }

        private void ViewGroqModelsButton_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://console.groq.com/docs/models");
        }

        private void ViewMistralModelsButton_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://docs.mistral.ai/getting-started/models/models_overview/");
        }

        private void GeminiModelComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model = geminiModelComboBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetGeminiModel(model);
                    Console.WriteLine($"Gemini model set from text input to: {model}");

                    // Trigger retranslation if the current service is Gemini
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Gemini")
                    {
                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Gemini model from text input: {ex.Message}");
            }
        }

        private async void AudioProcessingModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (localWhisperService.Instance.IsRunning)
                {
                   MessageBoxResult result = MessageBox.Show(
                        LocalizationManager.Instance.Strings["Msg_WhisperServiceRunning"],
                        LocalizationManager.Instance.Strings["Title_Confirm"],
                        MessageBoxButton.OKCancel,
                        MessageBoxImage.Warning
                    );
                    if (result == MessageBoxResult.Cancel)
                    {
                        if (e.RemovedItems.Count > 0)
                        {
                            _isInitializing = true; 
                            
                            audioProcessingModelComboBox.SelectedItem = e.RemovedItems[0];
                            
                            _isInitializing = false;
                        }
                        return;
                    }
                    else
                    {
                        await localWhisperService.Instance.StopAsync();
                        audioServiceAutoTranslateCheckBox.IsChecked = false;
                    }
                }

                string model = (audioProcessingModelComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString()
                               ?? audioProcessingModelComboBox.SelectedItem?.ToString()
                               ?? "ggml-tiny";

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config (provider-specific key)
                    if (string.Equals(ConfigManager.Instance.GetAudioProcessingProvider(), "FunASR", StringComparison.OrdinalIgnoreCase))
                    {
                        ConfigManager.Instance.SetFunAsrModel(model);
                        Console.WriteLine($"FunASR model set to: {model}");
                    }
                    else
                    {
                        ConfigManager.Instance.SetAudioProcessingModel(model);
                        Console.WriteLine($"Audio processing model set from text input to: {model}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating audio processing model from text input: {ex.Message}");
            }
        }

        private async void WhisperRuntimeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string newRuntime = (whisperRuntimeComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "cpu";
                string currentRuntime = ConfigManager.Instance.GetWhisperRuntime();

                // Update thread count visibility (only show for CPU)
                UpdateWhisperThreadCountVisibility(newRuntime);
                
                // if no change, do nothing
                if (string.Equals(newRuntime, currentRuntime, StringComparison.OrdinalIgnoreCase))
                    return;

                // Notify that changing runtime requires app restart
                MessageBoxResult result = MessageBox.Show(
                    LocalizationManager.Instance.Strings["Msg_WhisperRuntimeChangeRequiresRestart"],
                    LocalizationManager.Instance.Strings["Title_Confirm"],
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Information
                );
                
                if (result == MessageBoxResult.Cancel)
                {
                    // Revert selection
                    if (e.RemovedItems.Count > 0)
                    {
                        _isInitializing = true;
                        whisperRuntimeComboBox.SelectedItem = e.RemovedItems[0];
                        // Also revert visibility
                        string revertedRuntime = (e.RemovedItems[0] as ComboBoxItem)?.Tag?.ToString() ?? "cpu";
                        UpdateWhisperThreadCountVisibility(revertedRuntime);
                        _isInitializing = false;
                    }
                    return;
                }

                // If Whisper is running, stop it
                if (localWhisperService.Instance.IsRunning)
                {
                    await localWhisperService.Instance.StopAsync();
                    audioServiceAutoTranslateCheckBox.IsChecked = false;
                }

                // Save new runtime
                ConfigManager.Instance.SetWhisperRuntime(newRuntime);
                Console.WriteLine($"Whisper runtime set to: {newRuntime} (requires app restart to take effect)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Whisper runtime: {ex.Message}");
            }
        }

        /// <summary>
        /// Show/hide CPU thread count controls based on runtime selection.
        /// Thread count only applies to CPU mode, not GPU (CUDA/Vulkan).
        /// </summary>
        private void UpdateWhisperThreadCountVisibility(string runtime)
        {
            bool isCpu = string.Equals(runtime, "cpu", StringComparison.OrdinalIgnoreCase);
            Visibility visibility = isCpu ? Visibility.Visible : Visibility.Collapsed;
            
            whisperThreadCountLabel.Visibility = visibility;
            whisperThreadCountTextBox.Visibility = visibility;
            whisperThreadCountTip.Visibility = visibility;
        }

        /// <summary>
        /// Show/hide audio settings rows depending on the selected provider.
        /// - Whisper: shows runtime (CPU/CUDA/Vulkan) row; thread count per runtime.
        /// - FunASR: CPU-only, hides the whisper runtime row; thread count always visible
        ///   (reused as the sherpa-onnx thread count).
        /// </summary>
        private void UpdateProviderDependentVisibility()
        {
            bool isFunAsr = string.Equals(ConfigManager.Instance.GetAudioProcessingProvider(), "FunASR", StringComparison.OrdinalIgnoreCase);
            Visibility whisperOnly = isFunAsr ? Visibility.Collapsed : Visibility.Visible;

            whisperRuntimeLabel.Visibility = whisperOnly;
            whisperRuntimeComboBox.Visibility = whisperOnly;
            whisperRuntimeTip.Visibility = whisperOnly;

            if (isFunAsr)
            {
                whisperThreadCountLabel.Visibility = Visibility.Visible;
                whisperThreadCountTextBox.Visibility = Visibility.Visible;
                whisperThreadCountTip.Visibility = Visibility.Visible;
                if (funAsrDownloadButton != null) funAsrDownloadButton.Visibility = Visibility.Visible;
                if (whisperDownloadButton != null) whisperDownloadButton.Visibility = Visibility.Collapsed;
                if (funAsrLanguageLabel != null) funAsrLanguageLabel.Visibility = Visibility.Visible;
                if (funAsrLanguageComboBox != null) funAsrLanguageComboBox.Visibility = Visibility.Visible;
                if (funAsrPrecisionLabel != null) funAsrPrecisionLabel.Visibility = Visibility.Visible;
                if (funAsrPrecisionComboBox != null) funAsrPrecisionComboBox.Visibility = Visibility.Visible;
                RefreshFunAsrModelStatus();
            }
            else
            {
                UpdateWhisperThreadCountVisibility(ConfigManager.Instance.GetWhisperRuntime());
                if (funAsrDownloadButton != null) funAsrDownloadButton.Visibility = Visibility.Collapsed;
                if (whisperDownloadButton != null) whisperDownloadButton.Visibility = Visibility.Visible;
                if (funAsrLanguageLabel != null) funAsrLanguageLabel.Visibility = Visibility.Collapsed;
                if (funAsrLanguageComboBox != null) funAsrLanguageComboBox.Visibility = Visibility.Collapsed;
                if (funAsrPrecisionLabel != null) funAsrPrecisionLabel.Visibility = Visibility.Collapsed;
                if (funAsrPrecisionComboBox != null) funAsrPrecisionComboBox.Visibility = Visibility.Collapsed;
                RefreshWhisperModelStatus();
            }
        }

        /// <summary>
        /// Show the "no model installed" hint only while app/AudioModel has no *.bin at all.
        /// Mirrors RefreshFunAsrModelStatus().
        /// </summary>
        private void RefreshWhisperModelStatus()
        {
            if (audioModelDownloadTextBlock == null) return;
            try
            {
                bool installed = WhisperModelDownloader.IsAnyModelInstalled();
                audioModelDownloadTextBlock.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"RefreshWhisperModelStatus error: {ex.Message}");
            }
        }

        /// <summary>
        /// Update the FunASR download button label and download hint visibility
        /// based on whether a SenseVoice model is already installed.
        /// Mirrors RefreshSupertonicModelStatus().
        /// </summary>
        private void RefreshFunAsrModelStatus()
        {
            if (funAsrDownloadButton == null || audioModelDownloadTextBlock == null) return;
            try
            {
                bool installed = FunAsrModelDownloader.IsModelInstalled();
                funAsrDownloadButton.Content = installed
                    ? LocalizationManager.Instance.Strings["Btn_RedownloadFunAsrModel"]
                    : LocalizationManager.Instance.Strings["Btn_DownloadFunAsrModel"];
                // Hide the "download from URL" hint once a model is installed; show it when missing
                audioModelDownloadTextBlock.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"RefreshFunAsrModelStatus error: {ex.Message}");
            }
        }

        // FunASR language hint selection
        private async void FunAsrLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            try
            {
                if (funAsrLanguageComboBox?.SelectedItem is ComboBoxItem item)
                {
                    string lang = item.Tag?.ToString() ?? "auto";
                    ConfigManager.Instance.SetFunAsrLanguage(lang);
                    // If the audio service is running, it must be restarted to pick up the new language
                    if (localWhisperService.Instance.IsRunning)
                    {
                        await localWhisperService.Instance.StopAsync();
                        audioServiceAutoTranslateCheckBox.IsChecked = false;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating FunASR language: {ex.Message}");
            }
        }

        // FunASR model precision (fp32 / int8) selection
        private async void FunAsrPrecisionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            try
            {
                if (funAsrPrecisionComboBox?.SelectedItem is ComboBoxItem item)
                {
                    string precision = item.Tag?.ToString() ?? "fp32";
                    ConfigManager.Instance.SetFunAsrModelPrecision(precision);
                    // If the audio service is running, it must be restarted to load the other model file
                    if (localWhisperService.Instance.IsRunning)
                    {
                        await localWhisperService.Instance.StopAsync();
                        audioServiceAutoTranslateCheckBox.IsChecked = false;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating FunASR precision: {ex.Message}");
            }
        }

        private void CustomApiModelTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model = customApiModelTextBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetCustomApiModel(model);
                    Console.WriteLine($"Custom API model set from text input to: {model}");

                    // Trigger retranslation if the current service is Custom API
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Custom API")
                    {
                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Custom API model from text input: {ex.Message}");
            }
        }

        private void GroqModelComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model = groqModelComboBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetGroqModel(model);
                    Console.WriteLine($"Groq model set from text input to: {model}");

                    // Trigger retranslation if the current service is Groq
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Groq")
                    {
                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Groq model from text input: {ex.Message}");
            }
        }

        private void MistralModelComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model = mistralModelComboBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetMistralModel(model);
                    Console.WriteLine($"Mistral model set from text input to: {model}");

                    // Trigger retranslation if the current service is Mistral
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "Mistral")
                    {
                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Mistral model from text input: {ex.Message}");
            }
        }

        private void OllamaDownloadLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://ollama.com");
        }

        private void LMStudioDownloadLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://lmstudio.ai/download");
        }

        private void ChatGptApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://platform.openai.com/api-keys");
        }

        private void ViewChatGptModelsButton_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://platform.openai.com/docs/models");
        }

        // ChatGPT API Key changed
        private void ChatGptApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                // string apiKey = chatGptApiKeyPasswordBox.Password.Trim();

                // // Update the config
                // ConfigManager.Instance.SetChatGptApiKey(apiKey);
                Console.WriteLine("ChatGPT API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ChatGPT API key: {ex.Message}");
            }
        }

        // ChatGPT Model changed
        private void ChatGptModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model;

                // Handle both dropdown selection and manually typed values
                if (chatGptModelComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    model = selectedItem.Content?.ToString() ?? ConfigManager.DEFAULT_CHATGPT_MODEL;
                }
                else
                {
                    // For manually entered text
                    model = chatGptModelComboBox.Text?.Trim() ?? ConfigManager.DEFAULT_CHATGPT_MODEL;
                }

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetChatGptModel(model);
                    Console.WriteLine($"ChatGPT model set to: {model}");

                    // Trigger retranslation if the current service is ChatGPT
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "ChatGPT")
                    {
                        Console.WriteLine("ChatGPT model changed. Triggering retranslation...");

                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ChatGPT model: {ex.Message}");
            }
        }

        private void ChatGptModelComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string model = chatGptModelComboBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(model))
                {
                    // Save to config
                    ConfigManager.Instance.SetChatGptModel(model);
                    Console.WriteLine($"ChatGPT model set from text input to: {model}");

                    // Trigger retranslation if the current service is ChatGPT
                    if (ConfigManager.Instance.GetCurrentTranslationService() == "ChatGPT")
                    {
                        // Reset the hash to force a retranslation
                        Logic.Instance.ResetHash();

                        // Clear any existing text objects to refresh the display
                        Logic.Instance.ClearAllTextObjects();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ChatGPT model from text input: {ex.Message}");
            }
        }

        private void ElevenLabsApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://elevenlabs.io/app/api-key");
        }

        private void GoogleTtsApiLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://cloud.google.com/text-to-speech");
        }
        private void NaturalVoiceSAPIAdapterLink_Click(object sender, RoutedEventArgs e)
        {
            OpenUrl("https://github.com/gexgd0419/NaturalVoiceSAPIAdapter");
        }

        private void OpenUrl(string url)
        {
            try
            {
                var processStartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(processStartInfo);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening URL: {ex.Message}");
                MessageBox.Show($"Unable to open URL: {url}\n\nError: {ex.Message}",
                    "Error Opening URL", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Text-to-Speech settings handlers

        private void TtsEnabledCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                bool isEnabled = ttsEnabledCheckBox.IsChecked ?? false;
                if (isEnabled && MainWindow.Instance != null && !MainWindow.Instance.CanEnableTts())
                {
                    // Put the checkbox back to off without re-running this handler
                    SyncTtsEnabled();
                    return;
                }
                ConfigManager.Instance.SetTtsEnabled(isEnabled);
                Console.WriteLine($"TTS enabled: {isEnabled}");
                if (!isEnabled) MainWindow.StopAllSpeech();
                MainWindow.Instance?.UpdateTtsButtonUI();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating TTS enabled state: {ex.Message}");
            }
        }

        private void TtsServiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (ttsServiceComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string service = selectedItem.Content.ToString() ?? "Supertonic";
                    ConfigManager.Instance.SetTtsService(service);
                    Console.WriteLine($"TTS service set to: {service}");

                    // Update UI for the selected service
                    UpdateTtsServiceSpecificSettings(service);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating TTS service: {ex.Message}");
            }
        }

        // ==================== Supertonic TTS handlers ====================

        private void RefreshSupertonicModelStatus()
        {
            if (supertonicModelStatusText == null) return;
            try
            {
                bool installed = SupertonicTTSService.IsModelInstalled();
                if (installed)
                {
                    supertonicModelStatusText.Text = "✓ Installed";
                    supertonicModelStatusText.Foreground =
                        System.Windows.Media.Brushes.Green;
                    if (supertonicDownloadButton != null)
                    {
                        supertonicDownloadButton.Content = "Re-download";
                    }
                }
                else
                {
                    supertonicModelStatusText.Text = "✗ Not installed (≈400 MB required)";
                    supertonicModelStatusText.Foreground =
                        System.Windows.Media.Brushes.Red;
                    if (supertonicDownloadButton != null)
                    {
                        supertonicDownloadButton.Content = "Download model";
                    }
                }
            }
            catch (Exception ex)
            {
                supertonicModelStatusText.Text = "Error: " + ex.Message;
                supertonicModelStatusText.Foreground =
                    System.Windows.Media.Brushes.Red;
            }
        }

        private void LoadSupertonicVoiceStyles()
        {
            if (supertonicVoiceStyleComboBox == null) return;
            try
            {
                supertonicVoiceStyleComboBox.Items.Clear();
                var styles = SupertonicTTSService.GetInstalledVoiceStyles();
                if (styles.Count == 0)
                {
                    var noItem = new ComboBoxItem
                    {
                        Content = "(download model first)",
                        IsEnabled = false
                    };
                    supertonicVoiceStyleComboBox.Items.Add(noItem);
                    return;
                }
                foreach (var name in styles)
                {
                    supertonicVoiceStyleComboBox.Items.Add(new ComboBoxItem { Content = name });
                }
                // Select current
                string current = ConfigManager.Instance.GetSupertonicVoiceStyle();
                foreach (ComboBoxItem item in supertonicVoiceStyleComboBox.Items)
                {
                    if (string.Equals(item.Content?.ToString(), current, StringComparison.OrdinalIgnoreCase))
                    {
                        supertonicVoiceStyleComboBox.SelectedItem = item;
                        return;
                    }
                }
                if (supertonicVoiceStyleComboBox.Items.Count > 0)
                    supertonicVoiceStyleComboBox.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"LoadSupertonicVoiceStyles error: {ex.Message}");
            }
        }

        private async void SupertonicDownloadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (supertonicDownloadButton != null) supertonicDownloadButton.IsEnabled = false;
                var downloader = new SupertonicModelDownloader();
                bool ok = await downloader.DownloadAsync();
                if (ok)
                {
                    // Re-enable the "model missing" notice so any future
                    // SpeakText error after the install will be reported.
                    SupertonicTTSService.ResetMissingModelNotice();

                    MessageBox.Show(
                        "Supertonic model downloaded successfully.\n\nYou can now use Supertonic as a TTS service.",
                        "Download complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                RefreshSupertonicModelStatus();
                LoadSupertonicVoiceStyles();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error: {ex.Message}", "Download error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (supertonicDownloadButton != null) supertonicDownloadButton.IsEnabled = true;
            }
        }

        // ==================== Whisper model download ====================

        /// <summary>
        /// Open the model picker, then select whatever was downloaded so the user does not have to
        /// find it in the dropdown afterwards.
        /// </summary>
        private void WhisperDownloadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (whisperDownloadButton != null) whisperDownloadButton.IsEnabled = false;

                var picker = new WhisperModelPickerWindow { Owner = this };
                picker.ShowDialog();

                string? downloaded = picker.DownloadedModelBaseName;
                if (!string.IsNullOrEmpty(downloaded))
                {
                    // Rebuild the dropdown so the new *.bin shows up, then select it.
                    LoadAllAudioProcessingModel();

                    foreach (var item in audioProcessingModelComboBox.Items)
                    {
                        if (item is ComboBoxItem cb &&
                            string.Equals(cb.Content?.ToString(), downloaded, StringComparison.OrdinalIgnoreCase))
                        {
                            audioProcessingModelComboBox.SelectedItem = cb;
                            break;
                        }
                    }
                    if (audioProcessingModelComboBox.SelectedItem == null &&
                        audioProcessingModelComboBox.Items.Count > 0)
                    {
                        audioProcessingModelComboBox.SelectedIndex = 0;
                    }
                }

                RefreshWhisperModelStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error: {ex.Message}", "Download error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (whisperDownloadButton != null) whisperDownloadButton.IsEnabled = true;
            }
        }

        // ==================== FunASR model download ====================

        private async void FunAsrDownloadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (funAsrDownloadButton != null) funAsrDownloadButton.IsEnabled = false;
                var downloader = new FunAsrModelDownloader();
                bool ok = await downloader.DownloadAsync();
                if (ok)
                {
                    // Auto-select the freshly downloaded model
                    ConfigManager.Instance.SetFunAsrModel("(FunASR root)");
                    LoadAllAudioProcessingModel();
                    // Select the root item if present
                    foreach (var item in audioProcessingModelComboBox.Items)
                    {
                        if (item is ComboBoxItem cb && (cb.Content?.ToString() ?? "") == "(FunASR root)")
                        {
                            audioProcessingModelComboBox.SelectedItem = cb;
                            break;
                        }
                    }
                    if (audioProcessingModelComboBox.SelectedItem == null && audioProcessingModelComboBox.Items.Count > 0)
                    {
                        audioProcessingModelComboBox.SelectedIndex = 0;
                    }

                    MessageBox.Show(
                        LocalizationManager.Instance.Strings["Msg_FunAsrDownloadComplete"],
                        LocalizationManager.Instance.Strings["Msg_DownloadComplete"], MessageBoxButton.OK, MessageBoxImage.Information);
                }
                RefreshFunAsrModelStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error: {ex.Message}", "Download error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (funAsrDownloadButton != null) funAsrDownloadButton.IsEnabled = true;
            }
        }

        private void SupertonicVoiceStyleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (_isInitializing) return;
                if (supertonicVoiceStyleComboBox?.SelectedItem is ComboBoxItem item)
                {
                    string name = item.Content?.ToString() ?? "M1";
                    if (!string.IsNullOrWhiteSpace(name) && name != "(download model first)")
                    {
                        ConfigManager.Instance.SetSupertonicVoiceStyle(name);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SupertonicVoiceStyleComboBox_SelectionChanged: {ex.Message}");
            }
        }

        private void SupertonicTotalStepsTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                if (supertonicTotalStepsTextBox == null) return;
                if (int.TryParse(supertonicTotalStepsTextBox.Text, out int v))
                {
                    ConfigManager.Instance.SetSupertonicTotalSteps(v);
                    supertonicTotalStepsTextBox.Text =
                        ConfigManager.Instance.GetSupertonicTotalSteps()
                            .ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else
                {
                    // restore
                    supertonicTotalStepsTextBox.Text =
                        ConfigManager.Instance.GetSupertonicTotalSteps()
                            .ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SupertonicTotalStepsTextBox_LostFocus: {ex.Message}");
            }
        }

        private void SupertonicSpeedTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                if (supertonicSpeedTextBox == null) return;
                if (float.TryParse(supertonicSpeedTextBox.Text,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float v))
                {
                    ConfigManager.Instance.SetSupertonicSpeed(v);
                    supertonicSpeedTextBox.Text =
                        ConfigManager.Instance.GetSupertonicSpeed()
                            .ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                }
                else
                {
                    supertonicSpeedTextBox.Text =
                        ConfigManager.Instance.GetSupertonicSpeed()
                            .ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SupertonicSpeedTextBox_LostFocus: {ex.Message}");
            }
        }

        private void SupertonicHomepageLink_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "https://github.com/supertone-inc/supertonic",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"SupertonicHomepageLink_Click: {ex.Message}");
            }
        }

        private void GoogleTtsApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string apiKey = googleTtsApiKeyPasswordBox.Password.Trim();
                ConfigManager.Instance.SetGoogleTtsApiKey(apiKey);
                Console.WriteLine("Google TTS API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Google TTS API key: {ex.Message}");
            }
        }

        private void GoogleTtsVoiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (googleTtsVoiceComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string voiceId = selectedItem.Tag?.ToString() ?? "ja-JP-Neural2-B"; // Default to Female A
                    ConfigManager.Instance.SetGoogleTtsVoice(voiceId);
                    Console.WriteLine($"Google TTS voice set to: {selectedItem.Content} (ID: {voiceId})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Google TTS voice: {ex.Message}");
            }
        }

        private void ElevenLabsApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string apiKey = elevenLabsApiKeyPasswordBox.Password.Trim();
                ConfigManager.Instance.SetElevenLabsApiKey(apiKey);
                Console.WriteLine("ElevenLabs API key updated");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ElevenLabs API key: {ex.Message}");
            }
        }

        private void ElevenLabsVoiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (elevenLabsVoiceComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string tag = selectedItem.Tag?.ToString() ?? "";

                    // Handle custom voice selection
                    if (tag == "custom")
                    {
                        // Show custom voice input
                        elevenLabsCustomVoiceLabel.Visibility = Visibility.Visible;
                        elevenLabsCustomVoiceTextBox.Visibility = Visibility.Visible;
                        // Don't save "custom" as voice ID - the textbox handler will save the actual ID
                        Console.WriteLine("Custom voice selected - enter voice ID in the textbox");
                    }
                    else
                    {
                        // Hide custom voice input and save the preset voice ID
                        elevenLabsCustomVoiceLabel.Visibility = Visibility.Collapsed;
                        elevenLabsCustomVoiceTextBox.Visibility = Visibility.Collapsed;
                        ConfigManager.Instance.SetElevenLabsVoice(tag);
                        Console.WriteLine($"ElevenLabs voice set to: {selectedItem.Content} (ID: {tag})");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ElevenLabs voice: {ex.Message}");
            }
        }

        private void ElevenLabsCustomVoiceTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string voiceId = elevenLabsCustomVoiceTextBox.Text.Trim();
                if (!string.IsNullOrWhiteSpace(voiceId))
                {
                    ConfigManager.Instance.SetElevenLabsVoice(voiceId);
                    Console.WriteLine($"ElevenLabs custom voice ID set to: {voiceId}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ElevenLabs custom voice: {ex.Message}");
            }
        }

        private void ElevenLabsModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (elevenLabsModelComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string modelId = selectedItem.Tag?.ToString() ?? "eleven_flash_v2_5";
                    ConfigManager.Instance.SetElevenLabsModel(modelId);
                    Console.WriteLine($"ElevenLabs model set to: {selectedItem.Content} (ID: {modelId})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ElevenLabs model: {ex.Message}");
            }
        }

        private void WindowTTSVoiceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (windowTTSVoiceComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string voiceId = selectedItem.Content?.ToString() ?? "Microsoft David (en-US, Male)";
                    ConfigManager.Instance.SetWindowsTtsVoice(voiceId);
                    Console.WriteLine($"Windows TTS voice set to: {selectedItem.Content} (ID: {voiceId})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating Windows TTS voice: {ex.Message}");
            }
        }

        // Context settings handlers
        private void MaxContextPiecesTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (int.TryParse(maxContextPiecesTextBox.Text, out int maxContextPieces) && maxContextPieces >= 0)
                {
                    ConfigManager.Instance.SetMaxContextPieces(maxContextPieces);
                    Console.WriteLine($"Max context pieces set to: {maxContextPieces}");
                }
                else
                {
                    // Reset to current value from config if invalid
                    maxContextPiecesTextBox.Text = ConfigManager.Instance.GetMaxContextPieces().ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating max context pieces: {ex.Message}");
            }
        }

        private void MinContextSizeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (int.TryParse(minContextSizeTextBox.Text, out int minContextSize) && minContextSize >= 0)
                {
                    ConfigManager.Instance.SetMinContextSize(minContextSize);
                    Console.WriteLine($"Min context size set to: {minContextSize}");
                }
                else
                {
                    // Reset to current value from config if invalid
                    minContextSizeTextBox.Text = ConfigManager.Instance.GetMinContextSize().ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating min context size: {ex.Message}");
            }
        }

        private void MinChatBoxTextSizeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (int.TryParse(minChatBoxTextSizeTextBox.Text, out int minChatBoxTextSize) && minChatBoxTextSize >= 0)
                {
                    ConfigManager.Instance.SetChatBoxMinTextSize(minChatBoxTextSize);
                    Console.WriteLine($"Min ChatBox text size set to: {minChatBoxTextSize}");
                }
                else
                {
                    // Reset to current value from config if invalid
                    minChatBoxTextSizeTextBox.Text = ConfigManager.Instance.GetChatBoxMinTextSize().ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating min ChatBox text size: {ex.Message}");
            }
        }

        private void GameInfoTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string gameInfo = gameInfoTextBox.Text.Trim();
                ConfigManager.Instance.SetGameInfo(gameInfo);
                Console.WriteLine($"Game info updated: {gameInfo}");

                // Reset the hash to force a retranslation when game info changes
                Logic.Instance.ResetHash();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating game info: {ex.Message}");
            }
        }

        private void MinTextFragmentSizeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (int.TryParse(minTextFragmentSizeTextBox.Text, out int minSize) && minSize >= 0)
                {
                    ConfigManager.Instance.SetMinTextFragmentSize(minSize);
                    Console.WriteLine($"Minimum text fragment size set to: {minSize}");

                    // Reset the hash to force new OCR processing
                    Logic.Instance.ResetHash();
                }
                else
                {
                    // Reset to current value from config if invalid
                    minTextFragmentSizeTextBox.Text = ConfigManager.Instance.GetMinTextFragmentSize().ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating minimum text fragment size: {ex.Message}");
            }
        }

        private void TextSimilarThresholdTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                // Get last threshold value from config
                string lastThreshold = ConfigManager.Instance.GetTextSimilarThreshold().ToString(CultureInfo.InvariantCulture);

                // Validate input is a valid number
                if (!double.TryParse(textSimilarThresholdTextBox.Text, System.Globalization.CultureInfo.InvariantCulture, out double similarThreshold))
                {
                    MessageBox.Show(
                        LocalizationManager.Instance.Strings["Msg_InvalidNumber"],
                        LocalizationManager.Instance.Strings["Title_Error"],
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );

                    // Reset textbox to last valid value
                    textSimilarThresholdTextBox.Text = lastThreshold;
                    return;
                }

                // Check range
                if (similarThreshold > 1.0 || similarThreshold < 0.5)
                {
                    // Show warning message
                    MessageBox.Show(
                        LocalizationManager.Instance.Strings["Msg_ValueBetween"],
                        LocalizationManager.Instance.Strings["Title_Error"],
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );

                    // Reset to current value from config
                    textSimilarThresholdTextBox.Text = lastThreshold;
                    Console.WriteLine($"Text similar threshold reset to default value: {lastThreshold}");
                    return;
                }

                // If we get here, the value is valid, so save it
                ConfigManager.Instance.SetTextSimilarThreshold(similarThreshold.ToString(CultureInfo.InvariantCulture));
                Console.WriteLine($"Text similar threshold updated to: {similarThreshold}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating text similar threshold: {ex}");

                // Restore last known good value in case of any error
                textSimilarThresholdTextBox.Text = ConfigManager.Instance.GetTextSimilarThreshold().ToString(CultureInfo.InvariantCulture);
            }
        }

        private void MinLetterConfidenceTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (double.TryParse(minLetterConfidenceTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double confidence) && confidence >= 0 && confidence <= 1)
                {
                    ConfigManager.Instance.SetMinLetterConfidence(confidence);
                    Console.WriteLine($"Minimum letter confidence set to: {confidence}");

                    // Reset the hash to force new OCR processing
                    Logic.Instance.ResetHash();
                }
                else
                {
                    // Reset to current value from config if invalid
                    minLetterConfidenceTextBox.Text = ConfigManager.Instance.GetMinLetterConfidence().ToString(CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating minimum letter confidence: {ex.Message}");
            }
        }

        private void MinLineConfidenceTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                if (double.TryParse(minLineConfidenceTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double confidence) && confidence >= 0 && confidence <= 1)
                {
                    ConfigManager.Instance.SetMinLineConfidence(confidence);
                    Console.WriteLine($"Minimum line confidence set to: {confidence}");

                    // Reset the hash to force new OCR processing
                    Logic.Instance.ResetHash();
                }
                else
                {
                    // Reset to current value from config if invalid
                    minLineConfidenceTextBox.Text = ConfigManager.Instance.GetMinLineConfidence().ToString(CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating minimum line confidence: {ex.Message}");
            }
        }

        private void LineSpacingFactorTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_isInitializing)
                    return;

                if (double.TryParse(lineSpacingFactorTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double factor) && factor > 0)
                {
                    ConfigManager.Instance.SetLineSpacingFactor(factor);
                    Console.WriteLine($"Line spacing factor set to: {factor:F2}");
                }
                else
                {
                    lineSpacingFactorTextBox.Text = ConfigManager.Instance.GetLineSpacingFactor().ToString(CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating line spacing factor: {ex.Message}");
            }
        }

        private void CheckLanguagePackButton_Click(object sender, RoutedEventArgs e)
        {
            string? sourceLanguage = null;

            if (sourceLanguageComboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                sourceLanguage = selectedItem.Content.ToString();
            }
            if (string.IsNullOrEmpty(sourceLanguage))
            {
                _isLanguagePackInstall = false;

                MessageBox.Show(
                    LocalizationManager.Instance.Strings["Msg_NoLanguageSelected"],
                    LocalizationManager.Instance.Strings["Title_LanguagePackCheck"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
            else
            {
                Console.WriteLine($"Checking language pack for: {sourceLanguage}");

                _isLanguagePackInstall = WindowsOCRManager.Instance.CheckLanguagePackInstall(sourceLanguage);

                if (_isLanguagePackInstall)
                {
                    MessageBox.Show(
                        LocalizationManager.Instance.Strings["Msg_LanguagePackInstalled"],
                        LocalizationManager.Instance.Strings["Title_LanguagePackCheck"],
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                }
                else
                {
                    if (!string.IsNullOrEmpty(WindowsOCRManager.Instance._currentLanguageCode))
                    {
                        string message = string.Format(
                            LocalizationManager.Instance.Strings["Msg_LanguagePackInstallGuide"],
                            WindowsOCRManager.Instance._currentLanguageCode
                        );

                        MessageBox.Show(
                            message,
                            LocalizationManager.Instance.Strings["Title_LanguagePackCheck"],
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                    }
                    else
                    {
                        MessageBox.Show(
                            LocalizationManager.Instance.Strings["Msg_LanguageNotSupported"],
                            LocalizationManager.Instance.Strings["Title_LanguagePackCheck"],
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                    }
                }
            }

        }

        // ===== Game profiles =====

        private bool _refreshingProfiles;
        private System.Windows.Threading.DispatcherTimer? _profileStatusTimer;

        private static string L(string key) => LocalizationManager.Instance.Strings[key];

        private string? SelectedProfileName => profileComboBox.SelectedItem as string;

        // Open Settings on the game profile page (from the MainWindow toolbar)
        public void ShowGameProfileTab()
        {
            settingsTabControl.SelectedItem = gameProfileTab;
        }

        // Settings shows values read when it opened: refresh them after a profile was loaded elsewhere
        public static void RefreshIfOpen()
        {
            var window = _instance;
            if (window != null && IsWindowValid(window) && window.IsVisible)
                window.ReloadSetting();
        }

        // Refresh the profile list and everything shown about it
        private void LoadAllProfile()
        {
            _refreshingProfiles = true;
            try
            {
                string? keep = SelectedProfileName;
                string active = ConfigManager.Instance.GetActiveProfile();
                List<string> names = ConfigManager.Instance.GetProfileNames();

                profileComboBox.Items.Clear();
                foreach (string name in names)
                    profileComboBox.Items.Add(name);

                profileComboBox.SelectedItem =
                    names.FirstOrDefault(n => string.Equals(n, keep, StringComparison.OrdinalIgnoreCase)) ??
                    names.FirstOrDefault(n => string.Equals(n, active, StringComparison.OrdinalIgnoreCase)) ??
                    names.FirstOrDefault();

                bool hasProfiles = names.Count > 0;
                noProfilesText.Visibility = hasProfiles ? Visibility.Collapsed : Visibility.Visible;
                profilePickerPanel.Visibility = hasProfiles ? Visibility.Visible : Visibility.Collapsed;

                activeProfileText.Text = active.Length > 0 ? active : L("Lbl_NoActiveProfile");
                activeProfileText.SetResourceReference(TextBlock.ForegroundProperty, active.Length > 0 ? "TextBrush" : "MutedBrush");

                if (string.IsNullOrWhiteSpace(profileNameTextBox.Text))
                    profileNameTextBox.Text = SuggestProfileName();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading game profiles: {ex.Message}");
            }
            finally
            {
                _refreshingProfiles = false;
            }

            UpdateSelectedProfileDetails();
            HideRenameProfilePanel();
        }

        // The captured game window's title is a good default name for a new profile
        private static string SuggestProfileName()
        {
            string title = MainWindow.Instance.CapturedWindowTitle ?? "";
            var invalid = Path.GetInvalidFileNameChars();
            string name = new string(title.Where(c => !invalid.Contains(c)).ToArray()).Trim().Trim('.');
            if (name.Length > 40)
                name = name.Substring(0, 40).Trim();
            if (ConfigManager.ValidateProfileName(name) != null || ConfigManager.Instance.ProfileExists(name))
                return "";
            return name;
        }

        private void UpdateSelectedProfileDetails()
        {
            string? name = SelectedProfileName;
            bool selected = name != null;
            loadProfileButton.IsEnabled = selected;
            updateProfileButton.IsEnabled = selected;
            renameProfileButton.IsEnabled = selected;
            removeProfileButton.IsEnabled = selected;

            if (name == null)
            {
                profileSummaryText.Text = "";
                return;
            }

            var summary = ConfigManager.Instance.GetProfileSummary(name);
            if (summary == null)
            {
                profileSummaryText.Text = L("Msg_ProfileUnreadable");
                return;
            }

            // "2 areas · Japanese → Vietnamese · OneOCR · saved 11/20 12:18"; parts the profile doesn't have are left out
            var parts = new List<string> { string.Format(L("Msg_ProfileAreaCount"), summary.AreaCount) };
            if (summary.SourceLanguage.Length > 0 && summary.TargetLanguage.Length > 0)
                parts.Add($"{LanguageDisplay.GetShortName(summary.SourceLanguage)} → {LanguageDisplay.GetShortName(summary.TargetLanguage)}");
            if (summary.OcrMethod.Length > 0)
                parts.Add(summary.OcrMethod);
            parts.Add(string.Format(L("Msg_ProfileSavedAt"), summary.LastSaved.ToString("g", CultureInfo.CurrentCulture)));
            profileSummaryText.Text = string.Join(" · ", parts);
        }

        private void ShowProfileStatus(string message, bool isError = false)
        {
            statusUpdateGameProfile.Text = message;
            statusUpdateGameProfile.SetResourceReference(TextBlock.ForegroundProperty, isError ? "DangerBrush" : "SuccessBrush");
            statusUpdateGameProfile.Visibility = Visibility.Visible;

            _profileStatusTimer?.Stop();
            _profileStatusTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(isError ? 8 : 4) };
            _profileStatusTimer.Tick += (s, e) =>
            {
                statusUpdateGameProfile.Visibility = Visibility.Collapsed;
                _profileStatusTimer?.Stop();
            };
            _profileStatusTimer.Start();
        }

        private static void ShowFieldError(TextBlock target, string? messageKey)
        {
            target.Text = messageKey == null ? "" : L(messageKey);
            target.Visibility = messageKey == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void SelectProfileInList(string name)
        {
            foreach (var item in profileComboBox.Items)
            {
                if (item is string text && string.Equals(text, name, StringComparison.OrdinalIgnoreCase))
                {
                    profileComboBox.SelectedItem = item;
                    return;
                }
            }
        }

        private void ProfileComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_refreshingProfiles)
                return;
            UpdateSelectedProfileDetails();
            HideRenameProfilePanel();
        }

        private void ProfileNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Point out a bad name while typing, but don't complain about an empty box
            string text = profileNameTextBox.Text.Trim();
            ShowFieldError(profileNameError, text.Length == 0 ? null : ConfigManager.ValidateProfileName(text));
        }

        private void ProfileNameTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                CreateProfileButton_Click(sender, e);
                e.Handled = true;
            }
        }

        private void CreateProfileButton_Click(object sender, RoutedEventArgs e)
        {
            string name = profileNameTextBox.Text.Trim();
            string? error = ConfigManager.ValidateProfileName(name);
            if (error != null)
            {
                ShowFieldError(profileNameError, error);
                profileNameTextBox.Focus();
                return;
            }

            if (ConfigManager.Instance.ProfileExists(name) &&
                MessageBox.Show(string.Format(L("Msg_ConfirmOverwriteProfile"), name), L("Title_Confirm"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            if (MainWindow.Instance.savedTranslationAreas.Count == 0 &&
                MessageBox.Show(L("Msg_ProfileNoAreas"), L("Title_Confirm"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                ConfigManager.Instance.SaveProfile(name, new List<TranslationAreaInfo>(MainWindow.Instance.savedTranslationAreas));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating profile '{name}': {ex}");
                ShowProfileStatus(string.Format(L("Msg_ProfileSaveFailed"), name, ex.Message), isError: true);
                return;
            }

            profileNameTextBox.Text = "";
            SelectProfileInList(name);
            ShowProfileStatus(string.Format(L("Msg_ProfileCreated"), name));
        }

        private void UpdateProfileButton_Click(object sender, RoutedEventArgs e)
        {
            string? name = SelectedProfileName;
            if (name == null)
                return;

            if (MessageBox.Show(string.Format(L("Msg_ConfirmUpdateProfileNamed"), name), L("Title_Confirm"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                ConfigManager.Instance.SaveProfile(name, new List<TranslationAreaInfo>(MainWindow.Instance.savedTranslationAreas));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating profile '{name}': {ex}");
                ShowProfileStatus(string.Format(L("Msg_ProfileSaveFailed"), name, ex.Message), isError: true);
                return;
            }

            SelectProfileInList(name);
            ShowProfileStatus(string.Format(L("Msg_ProfileUpdated"), name));
        }

        private void LoadProfileButton_Click(object sender, RoutedEventArgs e)
        {
            string? name = SelectedProfileName;
            if (name == null)
                return;

            if (MainWindow.Instance.LoadGameProfile(name))
            {
                SelectProfileInList(name);
                ShowProfileStatus(string.Format(L("Msg_ProfileLoaded"), name));
            }
            else
            {
                ShowProfileStatus(string.Format(L("Msg_ProfileLoadFailed"), name), isError: true);
            }
        }

        private void RemoveProfileButton_Click(object sender, RoutedEventArgs e)
        {
            string? name = SelectedProfileName;
            if (name == null)
                return;

            if (MessageBox.Show(string.Format(L("Msg_ConfirmRemoveProfileNamed"), name), L("Title_Confirm"),
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                ConfigManager.Instance.DeleteProfile(name);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deleting profile '{name}': {ex}");
                ShowProfileStatus(string.Format(L("Msg_ProfileDeleteFailed"), name, ex.Message), isError: true);
                return;
            }

            ShowProfileStatus(string.Format(L("Msg_ProfileRemoved"), name));
        }

        private void RenameProfileButton_Click(object sender, RoutedEventArgs e)
        {
            string? name = SelectedProfileName;
            if (name == null)
                return;

            renameProfileTextBox.Text = name;
            ShowFieldError(renameProfileError, null);
            renameProfilePanel.Visibility = Visibility.Visible;
            renameProfileTextBox.Focus();
            renameProfileTextBox.SelectAll();
        }

        private void HideRenameProfilePanel()
        {
            renameProfilePanel.Visibility = Visibility.Collapsed;
            ShowFieldError(renameProfileError, null);
        }

        private void RenameProfileTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string text = renameProfileTextBox.Text.Trim();
            string? error = text.Length == 0 ? null : ConfigManager.ValidateProfileName(text);
            if (error == null && text.Length > 0 && SelectedProfileName is string current &&
                !string.Equals(text, current, StringComparison.OrdinalIgnoreCase) && ConfigManager.Instance.ProfileExists(text))
            {
                error = "Msg_ProfileNameExists";
            }
            ShowFieldError(renameProfileError, error);
        }

        private void RenameProfileTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                ConfirmRenameProfileButton_Click(sender, e);
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Escape)
            {
                HideRenameProfilePanel();
                e.Handled = true;
            }
        }

        private void CancelRenameProfileButton_Click(object sender, RoutedEventArgs e)
        {
            HideRenameProfilePanel();
        }

        private void ConfirmRenameProfileButton_Click(object sender, RoutedEventArgs e)
        {
            string? oldName = SelectedProfileName;
            if (oldName == null)
                return;

            string newName = renameProfileTextBox.Text.Trim();
            if (newName == oldName)
            {
                HideRenameProfilePanel();
                return;
            }

            string? error = ConfigManager.ValidateProfileName(newName);
            if (error == null && !string.Equals(newName, oldName, StringComparison.OrdinalIgnoreCase) &&
                ConfigManager.Instance.ProfileExists(newName))
            {
                error = "Msg_ProfileNameExists";
            }
            if (error != null)
            {
                ShowFieldError(renameProfileError, error);
                renameProfileTextBox.Focus();
                return;
            }

            try
            {
                ConfigManager.Instance.RenameProfile(oldName, newName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error renaming profile '{oldName}' to '{newName}': {ex}");
                ShowProfileStatus(string.Format(L("Msg_ProfileRenameFailed"), oldName, ex.Message), isError: true);
                return;
            }

            SelectProfileInList(newName);
            HideRenameProfilePanel();
            ShowProfileStatus(string.Format(L("Msg_ProfileRenamed"), oldName, newName));
        }

        private void OpenProfileFolderButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string folder = ConfigManager.Instance.ProfileFolderPath;
                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening profile folder: {ex.Message}");
            }
        }

        private void LoadAllAudioProcessingModel()
        {
            audioProcessingModelComboBox.Items.Clear();

            HashSet<string> uniqueNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool isFunAsr = string.Equals(ConfigManager.Instance.GetAudioProcessingProvider(), "FunASR", StringComparison.OrdinalIgnoreCase);

            if (isFunAsr)
            {
                // FunASR: model files can sit directly in AudioModel/FunASR (root) or in a subfolder
                string root = ConfigManager.Instance._funAsrModelFolderPath;
                if (Directory.Exists(root))
                {
                    bool RootHasModel(string dir) =>
                        File.Exists(Path.Combine(dir, "tokens.txt")) &&
                        (File.Exists(Path.Combine(dir, "model.int8.onnx")) ||
                         File.Exists(Path.Combine(dir, "model.onnx")));

                    // Case 1: files placed directly in the FunASR root
                    if (RootHasModel(root))
                    {
                        audioProcessingModelComboBox.Items.Add(new ComboBoxItem { Content = "(FunASR root)" });
                    }

                    // Case 2: model subfolders (e.g. extracted release folder)
                    List<string> dirNames = Directory.GetDirectories(root)
                        .Where(dir => RootHasModel(dir))
                        .Select(dir => Path.GetFileName(dir))
                        .Where(name => !string.IsNullOrEmpty(name))
                        .OrderBy(name => name)
                        .ToList()!;

                    foreach (string name in dirNames)
                    {
                        if (uniqueNames.Add(name))
                        {
                            audioProcessingModelComboBox.Items.Add(new ComboBoxItem { Content = name });
                        }
                    }
                }
            }
            else
            {
                // Whisper: *.bin files directly under AudioModel.
                // The extra EndsWith filter is not redundant: a 3-character extension in a search
                // pattern also matches longer extensions via 8.3 name aliasing, so "*.bin" alone
                // would list unrelated files such as "notes.binary" as selectable models.
                List<string?> fileNames = Directory.GetFiles(ConfigManager.Instance._audioProcessingModelFolderPath, "*.bin")
                    .Where(path => path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(name => !string.IsNullOrEmpty(name))
                    .OrderBy(name => name)
                    .ToList();

                foreach (string? name in fileNames)
                {
                    if (!string.IsNullOrEmpty(name) && uniqueNames.Add(name))
                    {
                        audioProcessingModelComboBox.Items.Add(new ComboBoxItem { Content = name });
                    }
                }
            }
        }

        // Handle Clear Context button click
        private void ClearContextButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Console.WriteLine("Clearing translation context and history");

                // Clear translation history in MainWindow
                MainWindow.Instance.ClearTranslationHistory();

                // Reset hash to force new translation on next capture
                Logic.Instance.ResetHash();

                // Clear any existing text objects
                Logic.Instance.ClearAllTextObjects();

                // Show success message
                MessageBox.Show(
                    LocalizationManager.Instance.Strings["Msg_ContextCleared"],
                    LocalizationManager.Instance.Strings["Title_Success"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                Console.WriteLine("Translation context cleared successfully");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error clearing translation context: {ex.Message}");
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_ErrorClearingContext"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        // Ignore Phrases methods

        // Load ignore phrases from ConfigManager
        private void LoadIgnorePhrases()
        {
            try
            {
                _ignorePhrases.Clear();

                var phrases = ConfigManager.Instance.GetIgnorePhrases();

                foreach (var (phrase, matchType) in phrases)
                {
                    if (!string.IsNullOrEmpty(phrase))
                    {
                        _ignorePhrases.Add(new IgnorePhrase(phrase, matchType));
                    }
                }

                ignorePhraseListView.ItemsSource = _ignorePhrases;
                newMatchTypeComboBox.ItemsSource = MatchTypeOptions;
                newMatchTypeComboBox.SelectedIndex = 0;
                newMatchTypeComboBox.DisplayMemberPath = "Label";
                newMatchTypeComboBox.SelectedValuePath = "Value";

                Console.WriteLine($"Loaded {_ignorePhrases.Count} ignore phrases");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading ignore phrases: {ex.Message}");
            }
        }

        // Save all ignore phrases to ConfigManager
        private void SaveIgnorePhrases()
        {
            try
            {
                if (_isInitializing)
                    return;

                var phrases = _ignorePhrases.Select(p => (p.Phrase, p.MatchType)).ToList();

                ConfigManager.Instance.SaveIgnorePhrases(phrases);

                Logic.Instance.ResetHash();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving ignore phrases: {ex.Message}");
            }
        }

        // An invalid pattern used to be saved silently and then never matched (the compile error
        // only reached the console). Tell the user instead.
        private static bool ValidateIgnoreRegex(string pattern)
        {
            try
            {
                _ = new System.Text.RegularExpressions.Regex(pattern);
                return true;
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_InvalidRegex"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
                return false;
            }
        }

        // Check a new or edited phrase; shows the reason and returns false when it can't be used.
        // Matching ignores case, so duplicates do too.
        private bool ValidateIgnorePhrase(string phrase, IgnorePhraseMatchType matchType, IgnorePhrase? editing)
        {
            if (string.IsNullOrEmpty(phrase))
            {
                MessageBox.Show(
                    LocalizationManager.Instance.Strings["Msg_PleaseEnterPhrase"],
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
                return false;
            }

            if (_ignorePhrases.Any(p => p != editing && string.Equals(p.Phrase, phrase, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_PhraseAlreadyExists"], phrase),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
                return false;
            }

            return matchType != IgnorePhraseMatchType.RegularExpression || ValidateIgnoreRegex(phrase);
        }

        // Add a new ignore phrase
        private void AddIgnorePhraseButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string phrase = newIgnorePhraseTextBox.Text.Trim();
                var matchType = newMatchTypeComboBox.SelectedValue is IgnorePhraseMatchType mt
                    ? mt
                    : IgnorePhraseMatchType.ExactMatch;

                if (!ValidateIgnorePhrase(phrase, matchType, editing: null))
                    return;

                _ignorePhrases.Add(new IgnorePhrase(phrase, matchType));

                SaveIgnorePhrases();

                newIgnorePhraseTextBox.Text = "";
                newMatchTypeComboBox.SelectedIndex = 0;

                Console.WriteLine($"Added ignore phrase: '{phrase}' (Match Type: {matchType})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error adding ignore phrase: {ex.Message}");
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_ErrorAddingPhrase"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void NewIgnorePhraseTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                e.Handled = true;
                AddIgnorePhraseButton_Click(sender, e);
            }
        }

        // ----- In-place editing of a phrase in the list -----

        private void IgnorePhraseTextBox_GotKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
        {
            // Clicking into the text box doesn't select the row by itself; select it so Remove works
            if ((sender as FrameworkElement)?.DataContext is IgnorePhrase row)
            {
                ignorePhraseListView.SelectedItem = row;
            }
        }

        private void IgnorePhraseTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (sender is not System.Windows.Controls.TextBox textBox || textBox.DataContext is not IgnorePhrase row)
                return;

            if (e.Key == System.Windows.Input.Key.Enter)
            {
                e.Handled = true;
                CommitIgnorePhraseEdit(textBox, row);
            }
            else if (e.Key == System.Windows.Input.Key.Escape)
            {
                e.Handled = true;
                textBox.Text = row.Phrase;
                textBox.SelectAll();
            }
        }

        private void IgnorePhraseTextBox_LostKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
        {
            if (sender is System.Windows.Controls.TextBox textBox && textBox.DataContext is IgnorePhrase row)
            {
                CommitIgnorePhraseEdit(textBox, row);
            }
        }

        private bool _committingIgnorePhraseEdit;

        private void CommitIgnorePhraseEdit(System.Windows.Controls.TextBox textBox, IgnorePhrase row)
        {
            // A validation MessageBox takes the focus and would re-enter through LostKeyboardFocus
            if (_committingIgnorePhraseEdit)
                return;

            string phrase = textBox.Text.Trim();
            if (phrase == row.Phrase)
            {
                textBox.Text = row.Phrase;
                return;
            }

            _committingIgnorePhraseEdit = true;
            try
            {
                if (!ValidateIgnorePhrase(phrase, row.MatchType, editing: row))
                {
                    textBox.Text = row.Phrase;
                    return;
                }

                Console.WriteLine($"Edited ignore phrase: '{row.Phrase}' -> '{phrase}'");
                row.Phrase = phrase;
                textBox.Text = phrase;
                SaveIgnorePhrases();
            }
            finally
            {
                _committingIgnorePhraseEdit = false;
            }
        }

        // Remove a selected ignore phrase
        private void RemoveIgnorePhraseButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ignorePhraseListView.SelectedItem is IgnorePhrase selectedPhrase)
                {
                    string phrase = selectedPhrase.Phrase;

                    // Ask for confirmation
                    MessageBoxResult result = MessageBox.Show(
                        string.Format(LocalizationManager.Instance.Strings["Msg_ConfirmRemovePhrase"], phrase),
                        LocalizationManager.Instance.Strings["Title_Confirm"],
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );

                    if (result == MessageBoxResult.Yes)
                    {
                        // Remove from the collection
                        _ignorePhrases.Remove(selectedPhrase);

                        // Save to ConfigManager
                        SaveIgnorePhrases();

                        Console.WriteLine($"Removed ignore phrase: '{phrase}'");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error removing ignore phrase: {ex.Message}");
                MessageBox.Show(
                    string.Format(LocalizationManager.Instance.Strings["Msg_ErrorRemovingPhrase"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_Error"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        // Handle selection changed event
        private void IgnorePhraseListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Enable or disable the Remove button based on selection
            removeIgnorePhraseButton.IsEnabled = ignorePhraseListView.SelectedItem != null;
        }

        // Handle checkbox changed event
        private void IgnorePhraseMatchType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (_isInitializing)
                    return;

                // The first selection when a row's combo box is created is not a user change
                if (e.RemovedItems.Count == 0)
                    return;

                if (sender is System.Windows.Controls.ComboBox comboBox && comboBox.DataContext is IgnorePhrase ignorePhrase)
                {
                    var matchType = comboBox.SelectedValue is IgnorePhraseMatchType mt
                        ? mt
                        : IgnorePhraseMatchType.ExactMatch;

                    if (matchType == IgnorePhraseMatchType.RegularExpression && !ValidateIgnoreRegex(ignorePhrase.Phrase))
                    {
                        // Keep the previous match type for a phrase that is not a valid regex.
                        // SelectedValue is two-way bound, so MatchType already holds the new
                        // value; the previous one comes from the removed item.
                        var previous = e.RemovedItems.Count > 0 && e.RemovedItems[0] is MatchTypeOption removed
                            ? removed.Value
                            : IgnorePhraseMatchType.ExactMatch;
                        ignorePhrase.MatchType = previous;
                        _isInitializing = true;
                        try { comboBox.SelectedValue = previous; }
                        finally { _isInitializing = false; }
                        return;
                    }

                    ignorePhrase.MatchType = matchType;

                    SaveIgnorePhrases();

                    Console.WriteLine($"Updated ignore phrase: '{ignorePhrase.Phrase}' (Match Type: {matchType})");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating ignore phrase: {ex.Message}");
            }
        }

        // Load exclude regions from MainWindow (which loads them from ConfigManager)
        private void LoadExcludeRegions()
        {
            try
            {
                var regions = MainWindow.Instance.excludeRegions;
                excludeRegionsListView.ItemsSource = regions
                    .Select((region, index) => new ExcludeRegionItem(index, string.Format(
                        LocalizationManager.Instance["Lbl_ExcludeRegionItem"],
                        index + 1,
                        (int)Math.Round(region.Width), (int)Math.Round(region.Height),
                        (int)Math.Round(region.X), (int)Math.Round(region.Y))))
                    .ToList();

                // Set the checkbox without saving the value back
                bool wasInitializing = _isInitializing;
                _isInitializing = true;
                showExcludeRegionsCheckBox.IsChecked = MainWindow.Instance.GetShowExcludeRegions();
                _isInitializing = wasInitializing;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading exclude regions: {ex.Message}");
            }
        }

        // Add a new exclude region
        private void AddExcludeRegionButton_Click(object sender, RoutedEventArgs e)
        {
            // Hide settings window; the list updates through ExcludeRegionsChanged once the region is drawn
            this.Hide();
            MainWindow.Instance.ToggleExcludeRegionSelector();
        }

        private void RemoveExcludeRegionButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is ExcludeRegionItem item)
            {
                MainWindow.Instance.RemoveExcludeRegion(item.Index);
            }
        }

        // Clear all exclude regions
        private void ClearExcludeRegionsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                MainWindow.Instance.ClearExcludeRegions();
                Console.WriteLine("All exclude regions cleared from settings");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error clearing exclude regions: {ex.Message}");
            }
        }

        // Show exclude regions checkbox checked
        private void ShowExcludeRegionsCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool show = showExcludeRegionsCheckBox.IsChecked ?? true;
            MainWindow.Instance.SetShowExcludeRegions(show);
        }

        // Show exclude regions checkbox unchecked
        private void ShowExcludeRegionsCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            bool show = showExcludeRegionsCheckBox.IsChecked ?? true;
            MainWindow.Instance.SetShowExcludeRegions(show);
        }

        private void ShowIconSignal_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = showIconSignalCheckBox.IsChecked ?? false;
            ConfigManager.Instance.SetShowIconSignal(enabled);
            Console.WriteLine($"Show icon signal set to {enabled}");
        }

        private async void AudioProcessingProviderComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;

            try
            {
                // If the audio service is running, confirm before switching provider
                if (localWhisperService.Instance.IsRunning)
                {
                    MessageBoxResult result = MessageBox.Show(
                        LocalizationManager.Instance.Strings["Msg_WhisperServiceRunning"],
                        LocalizationManager.Instance.Strings["Title_Confirm"],
                        MessageBoxButton.OKCancel,
                        MessageBoxImage.Warning
                    );
                    if (result == MessageBoxResult.Cancel)
                    {
                        if (e.RemovedItems.Count > 0)
                        {
                            _isInitializing = true;
                            audioProcessingProviderComboBox.SelectedItem = e.RemovedItems[0];
                            _isInitializing = false;
                        }
                        return;
                    }
                    else
                    {
                        await localWhisperService.Instance.StopAsync();
                        audioServiceAutoTranslateCheckBox.IsChecked = false;
                    }
                }

                if (audioProcessingProviderComboBox.SelectedItem is ComboBoxItem selectedItem)
                {
                    string provider = selectedItem.Content?.ToString() ?? "Whisper";
                    ConfigManager.Instance.SetAudioProcessingProvider(provider);
                    Console.WriteLine($"Audio processing provider set to: {provider}");
                }

                // Refresh provider-dependent UI: model list, whisper runtime row, download hint
                LoadAllAudioProcessingModel();
                UpdateProviderDependentVisibility();
                UpdateAudioModelDownloadText(audioModelDownloadTextBlock);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating audio processing provider: {ex.Message}");
            }
        }

        // private void OpenAiRealtimeApiKeyPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        // {
        //     if (_isInitializing) return;
        //     ConfigManager.Instance.SetOpenAiRealtimeApiKey(openAiRealtimeApiKeyPasswordBox.Password.Trim());
        // }

        //Handle Auto-translate checkbox change for audio service
        private async void AudioServiceAutoTranslateCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = audioServiceAutoTranslateCheckBox.IsChecked ?? false;
            // ConfigManager.Instance.SetAudioServiceAutoTranslateEnabled(enabled);
            Console.WriteLine($"Settings window: Audio service auto-translate set to {enabled}");
            if (enabled && !localWhisperService.Instance.IsRunning)
            {
                // Start the local Whisper service if not already running
                try
                {
                    await localWhisperService.Instance.StartServiceAsync((original, translated) =>
                    {
                        Console.WriteLine($"Whisper detected: {original}");
                    });
                    Console.WriteLine("Local Whisper Service started");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error starting Whisper service: {ex.Message}");
                    audioServiceAutoTranslateCheckBox.IsChecked = false;
                    MessageBox.Show(
                        string.Format(LocalizationManager.Instance.Strings["Msg_ErrorStartingAudioService"], ex.Message),
                        LocalizationManager.Instance.Strings["Title_Error"],
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
            else if (!enabled)
            {
                // Stop unconditionally: a start may still be loading its model (IsRunning is
                // false until capture begins) and must be cancelled.
                await localWhisperService.Instance.StopAsync();
                Console.WriteLine("Local Whisper Service stopped");
            }
        }

        // Handle Multi selection area checkbox change for multi selection area
        private void MultiSelectionAreaCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = multiSelectionAreaCheckBox.IsChecked ?? false;
            ConfigManager.Instance.SetUseMultiSelectionArea(enabled);
            Console.WriteLine($"Settings window: Multi selection area set to {enabled}");
            if (isNeedShowMessage)
            {
                // Show notification
                MessageBox.Show(
                    LocalizationManager.Instance.Strings["Msg_MultiSelectionGuide"],
                    LocalizationManager.Instance.Strings["Title_MultiSelectionGuide"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            isNeedShowMessage = !enabled;
            multiAreaModeComboBox.IsEnabled = enabled;
            if (!_isInitializing) MainWindow.Instance?.OnMultiAreaModeChanged();
        }

        private bool _loadingMultiAreaMode;

        // Show the multi area mode from config; it only matters while multi area is on
        private void LoadMultiAreaMode()
        {
            _loadingMultiAreaMode = true;
            try
            {
                multiAreaModeComboBox.SelectedIndex = ConfigManager.Instance.IsMultiAreaSwitchMode() ? 1 : 0;
                multiAreaModeComboBox.IsEnabled = ConfigManager.Instance.IsMultiSelectionAreaEnabled();
            }
            finally
            {
                _loadingMultiAreaMode = false;
            }
        }

        // Translate all areas together, or one at a time switched with the Area 1..5 hotkeys
        private void MultiAreaModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing || _loadingMultiAreaMode)
                return;
            if (multiAreaModeComboBox.SelectedItem is not ComboBoxItem { Tag: string mode })
                return;

            bool switchMode = mode == ConfigManager.MULTI_AREA_MODE_SWITCH;
            if (switchMode == ConfigManager.Instance.IsMultiAreaSwitchMode())
                return;

            ConfigManager.Instance.SetMultiAreaSwitchMode(switchMode);
            Console.WriteLine($"Settings window: Multi area mode set to {mode}");
            MainWindow.Instance?.OnMultiAreaModeChanged();
        }

        // Mirror a multi-area on/off change made on the MainWindow toolbar without re-running the change handler
        public static void SyncMultiSelectionArea()
        {
            var window = _instance;
            if (window == null)
                return;

            window.multiSelectionAreaCheckBox.Checked -= window.MultiSelectionAreaCheckBox_CheckedChanged;
            window.multiSelectionAreaCheckBox.Unchecked -= window.MultiSelectionAreaCheckBox_CheckedChanged;
            window.multiSelectionAreaCheckBox.IsChecked = ConfigManager.Instance.IsMultiSelectionAreaEnabled();
            window.isNeedShowMessage = !ConfigManager.Instance.IsMultiSelectionAreaEnabled();
            window.LoadMultiAreaMode();
            window.multiSelectionAreaCheckBox.Checked += window.MultiSelectionAreaCheckBox_CheckedChanged;
            window.multiSelectionAreaCheckBox.Unchecked += window.MultiSelectionAreaCheckBox_CheckedChanged;
        }

        private void WindowSelectorAtStartupCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetWindowSelectorAtStartupEnabled(windowSelectorAtStartupCheckBox.IsChecked == true);
        }

        private void TranslateAfterSelectAreaCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetTranslateAfterSelectAreaEnabled(translateAfterSelectAreaCheckBox.IsChecked == true);
        }

        private void MinimizeOnSelectAreaCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetMinimizeOnSelectAreaEnabled(minimizeOnSelectAreaCheckBox.IsChecked == true);
        }

        private void HideStaleTranslationCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetHideStaleTranslationEnabled(hideStaleTranslationCheckBox.IsChecked == true);
        }

        // Mirror "don't ask again" ticked in the startup window picker
        public static void SyncWindowSelectorAtStartup()
        {
            var window = _instance;
            if (window == null)
                return;

            window.windowSelectorAtStartupCheckBox.Checked -= window.WindowSelectorAtStartupCheckBox_CheckedChanged;
            window.windowSelectorAtStartupCheckBox.Unchecked -= window.WindowSelectorAtStartupCheckBox_CheckedChanged;
            window.windowSelectorAtStartupCheckBox.IsChecked = ConfigManager.Instance.IsWindowSelectorAtStartupEnabled();
            window.windowSelectorAtStartupCheckBox.Checked += window.WindowSelectorAtStartupCheckBox_CheckedChanged;
            window.windowSelectorAtStartupCheckBox.Unchecked += window.WindowSelectorAtStartupCheckBox_CheckedChanged;
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Uri.AbsoluteUri,
                    UseShellExecute = true
                });
                e.Handled = true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening URL: {ex.Message}");
            }
        }

        private void AudioModelDownloadTextBlock_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is TextBlock textBlock)
                {
                    UpdateAudioModelDownloadText(textBlock);
                    
                    LocalizationManager.Instance.PropertyChanged += (s, args) =>
                    {
                        if (args.PropertyName == "Strings")
                        {
                            UpdateAudioModelDownloadText(textBlock);
                        }
                    };
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading audio model download text: {ex.Message}");
            }
        }

        private void UpdateAudioModelDownloadText(TextBlock textBlock)
        {
            try
            {
                textBlock.Inlines.Clear();

                bool isFunAsr = string.Equals(ConfigManager.Instance.GetAudioProcessingProvider(), "FunASR", StringComparison.OrdinalIgnoreCase);

                if (isFunAsr)
                {
                    textBlock.Inlines.Add(new Run(LocalizationManager.Instance.Strings["Tip_FunAsrModelDownload_Part1"]));

                    var funAsrHyperlink = new Hyperlink(new Run("https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models"))
                    {
                        NavigateUri = new Uri("https://github.com/k2-fsa/sherpa-onnx/releases/tag/asr-models"),
                        Foreground = System.Windows.Media.Brushes.Blue
                    };
                    funAsrHyperlink.RequestNavigate += Hyperlink_RequestNavigate;
                    textBlock.Inlines.Add(funAsrHyperlink);

                    textBlock.Inlines.Add(new Run(LocalizationManager.Instance.Strings["Tip_FunAsrModelDownload_Part2"]));
                    return;
                }

                textBlock.Inlines.Add(new Run(LocalizationManager.Instance.Strings["Tip_AudioModelDownload_Part1"]));
                
                // Hyperlink
                var hyperlink = new Hyperlink(new Run("https://huggingface.co/ggerganov/whisper.cpp/tree/main"))
                {
                    NavigateUri = new Uri("https://huggingface.co/ggerganov/whisper.cpp/tree/main"),
                    Foreground = System.Windows.Media.Brushes.Blue
                };
                hyperlink.RequestNavigate += Hyperlink_RequestNavigate;
                textBlock.Inlines.Add(hyperlink);
                
                textBlock.Inlines.Add(new Run(LocalizationManager.Instance.Strings["Tip_AudioModelDownload_Part2"]));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating audio model download text: {ex.Message}");
            }
        }

        private void AutoOCRCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = AutoOCRCheckBox.IsChecked ?? true;
            ConfigManager.Instance.SetAutoOCR(enabled);
            Console.WriteLine($"Auto OCR set to {enabled}");
            if (isNeedShowWarningAutoOCR && !enabled)
            {
                // Show notification
                MessageBox.Show(
                    LocalizationManager.Instance.Strings["Msg_AutoOCRDisabled"],
                    LocalizationManager.Instance.Strings["Title_AutoOCRDisabled"],
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            isNeedShowWarningAutoOCR = enabled;
        }

        private void ExcludeCharacterNameCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = excludeCharacterNameCheckBox.IsChecked ?? false;
            ConfigManager.Instance.SetExcludeCharacterName(enabled);
            Console.WriteLine($"Exclude character name set to {enabled}");
        }

        private void AutoSetOverlayBackgroundColorcheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = autoSetOverlayBackgroundColorcheckBox.IsChecked ?? true;
            ConfigManager.Instance.SetAutoSetOverlayBackground(enabled);
            Console.WriteLine($"Auto set overlay background color set to {enabled}");
        }

        private void AutoMergeOverlappingTextCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = autoMergeOverlappingTextCheckBox.IsChecked ?? true;
            ConfigManager.Instance.SetAutoMergeOverlappingText(enabled);
            Console.WriteLine($"Auto merge overlapping text set to {enabled}");
        }

        private void LlmPreferSpeedCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetLlmPreferSpeedEnabled(llmPreferSpeedCheckBox.IsChecked == true);
        }

        private void TranslationPrefetchCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetTranslationPrefetchEnabled(translationPrefetchCheckBox.IsChecked == true);
        }

        private void TranslationCacheCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetTranslationCacheEnabled(translationCacheCheckBox.IsChecked == true);
        }

        private void SetHotKeyEnableCheckBox_CheckChange(object sender, RoutedEventArgs e)
        {
            bool enabled = hotKeyEnableCheckBox.IsChecked ?? true;
            ConfigManager.Instance.SetHotKeyEnable(enabled);
            Console.WriteLine($"Hot key enable set to {enabled}");
        }

        private void HDRSupportCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = hdrSupportCheckBox.IsChecked ?? true;
            ConfigManager.Instance.SetHDRSupportEnabled(enabled);
            Console.WriteLine($"HDR support set to {enabled}");
        }

        private void StartWithWindowsCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;

            bool enable = startWithWindowsCheckBox.IsChecked == true;
            string? error = enable ? StartupManager.Enable() : StartupManager.Disable();
            if (error == null)
                return;

            Console.WriteLine($"Start with Windows ({enable}) failed: {error}");
            // Show what Windows actually has
            startWithWindowsCheckBox.Checked -= StartWithWindowsCheckBox_CheckedChanged;
            startWithWindowsCheckBox.Unchecked -= StartWithWindowsCheckBox_CheckedChanged;
            startWithWindowsCheckBox.IsChecked = StartupManager.IsEnabled();
            startWithWindowsCheckBox.Checked += StartWithWindowsCheckBox_CheckedChanged;
            startWithWindowsCheckBox.Unchecked += StartWithWindowsCheckBox_CheckedChanged;

            System.Windows.MessageBox.Show(this,
                string.Format(LocalizationManager.Instance.Strings["Msg_StartWithWindowsFailed"], error),
                LocalizationManager.Instance.Strings["Title_Error"],
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void AutostartMinimizedCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetAutostartMinimizedEnabled(autostartMinimizedCheckBox.IsChecked == true);
        }

        private void CloseButtonActionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (closeButtonActionComboBox.SelectedItem is not ComboBoxItem { Tag: string tag })
                return;

            CloseButtonAction action = tag switch
            {
                "tray" => CloseButtonAction.MinimizeToTray,
                "exit" => CloseButtonAction.Exit,
                _ => CloseButtonAction.Ask,
            };
            if (action != ConfigManager.Instance.GetCloseButtonAction())
                ConfigManager.Instance.SetCloseButtonAction(action);
        }

        private void TextColorFilterCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool enabled = textColorFilterCheckBox.IsChecked ?? false;
            if (enabled == ConfigManager.Instance.IsTextColorFilterEnabled())
                return;
            ConfigManager.Instance.SetTextColorFilterEnabled(enabled);
            Logic.Instance.ResetHash();
        }

        private void ShowTextColorFilterColor(System.Drawing.Color color)
        {
            textColorFilterColorTextBox.Text = TextColorFilter.ToHex(color);
            textColorFilterColorButton.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(color.R, color.G, color.B));
        }

        private void SetTextColorFilterColor(System.Drawing.Color color)
        {
            ShowTextColorFilterColor(color);
            if (color.ToArgb() == ConfigManager.Instance.GetTextColorFilterColor().ToArgb())
                return;
            ConfigManager.Instance.SetTextColorFilterColor(color);
            Logic.Instance.ResetHash();
        }

        private void TextColorFilterColorButton_Click(object sender, RoutedEventArgs e)
        {
            var current = ConfigManager.Instance.GetTextColorFilterColor();
            using var colorDialog = new System.Windows.Forms.ColorDialog
            {
                Color = current,
                FullOpen = true
            };
            if (colorDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                SetTextColorFilterColor(System.Drawing.Color.FromArgb(colorDialog.Color.R, colorDialog.Color.G, colorDialog.Color.B));
            }
        }

        private void TextColorFilterColorTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_isInitializing)
                return;

            if (TextColorFilter.TryParseColor(textColorFilterColorTextBox.Text, out var color))
                SetTextColorFilterColor(color);
            else
                ShowTextColorFilterColor(ConfigManager.Instance.GetTextColorFilterColor());
        }

        private void TextColorFilterToleranceTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_isInitializing)
                return;

            if (int.TryParse(textColorFilterToleranceTextBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int tolerance)
                && tolerance >= 0 && tolerance <= 255)
            {
                if (tolerance != ConfigManager.Instance.GetTextColorFilterTolerance())
                {
                    ConfigManager.Instance.SetTextColorFilterTolerance(tolerance);
                    Logic.Instance.ResetHash();
                }
            }
            else
            {
                textColorFilterToleranceTextBox.Text = ConfigManager.Instance.GetTextColorFilterTolerance().ToString(CultureInfo.InvariantCulture);
            }
        }

        private void TextColorFilterPreviewButton_Click(object sender, RoutedEventArgs e)
        {
            if (!ConfigManager.Instance.IsTextColorFilterEnabled())
            {
                textColorFilterCheckBox.IsChecked = true;
            }
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RSTGameTranslation", "text_color_filter_preview.png");
            TextColorFilter.RequestPreview(path);
            // Make the next captured frame go through OCR even if the screen hasn't changed
            Logic.Instance.ResetHash();
            MainWindow.Instance.SetOCRCheckIsWanted(true);
        }

        private void SilenceThresholdTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string silenceThreshold = silenceThresholdTextBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(silenceThreshold))
                {
                    // Save to config
                    ConfigManager.Instance.SetSilenceThreshold(silenceThreshold);
                    Console.WriteLine($"Silence threshold set to: {silenceThreshold}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating silence threshold: {ex.Message}");
            }
        }

        // Select the item whose Tag matches (case-insensitive); falls back to the first item
        private static void SelectComboBoxItemByTag(ComboBox comboBox, string tag)
        {
            foreach (var item in comboBox.Items)
            {
                if (item is ComboBoxItem cbItem && string.Equals(cbItem.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
                {
                    comboBox.SelectedItem = cbItem;
                    return;
                }
            }
            if (comboBox.Items.Count > 0) comboBox.SelectedIndex = 0;
        }

        private static string? SelectedTag(ComboBox comboBox) =>
            (comboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();

        private void AudioCaptureModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            string? mode = SelectedTag(audioCaptureModeComboBox);
            if (mode == null) return;
            ConfigManager.Instance.SetAudioCaptureMode(mode);
            Console.WriteLine($"Audio capture mode set to: {mode} (applies the next time audio translation starts)");
        }

        private void VadModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            string? mode = SelectedTag(vadModeComboBox);
            if (mode == null) return;
            ConfigManager.Instance.SetAudioVadMode(mode);
            Console.WriteLine($"Speech detection set to: {mode} (applies the next time audio translation starts)");
        }

        private void SileroThresholdTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            if (float.TryParse(sileroThresholdTextBox.Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float threshold))
            {
                ConfigManager.Instance.SetSileroVadThreshold(threshold);
            }
            // Show the stored (clamped) value, or restore it after invalid input
            sileroThresholdTextBox.Text = ConfigManager.Instance.GetSileroVadThreshold().ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void WhisperReducedContextCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetWhisperReducedAudioContext(whisperReducedContextCheckBox.IsChecked ?? true);
        }

        private void WindowsTtsRateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int rate = (int)Math.Round(e.NewValue);
            if (windowsTtsRateValueText != null)
                windowsTtsRateValueText.Text = rate.ToString(CultureInfo.InvariantCulture);
            if (_isInitializing) return;
            WindowsTTSService.SetSpeechRate(rate);
        }

        private void TtsVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int volume = (int)Math.Round(e.NewValue);
            if (ttsVolumeValueText != null)
                ttsVolumeValueText.Text = $"{volume}%";
            if (_isInitializing) return;
            TtsPlaybackQueue.SetVolumePercent(volume);
            ConfigManager.Instance.SetTtsVolume(volume);
        }

        private void TtsAutoSpeedUpCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            ConfigManager.Instance.SetTtsAutoSpeedUpEnabled(ttsAutoSpeedUpCheckBox.IsChecked ?? true);
        }

        private void GoogleFreeFallbackComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            string? service = SelectedTag(googleFreeFallbackComboBox);
            if (service == null) return;
            ConfigManager.Instance.SetGoogleFreeFallbackService(service);
            Console.WriteLine($"Google Translate (free) fallback set to: {service}");
        }

        private void SilenceDurationTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string silenceDuration = silenceDurationTextBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(silenceDuration))
                {
                    // Save to config
                    ConfigManager.Instance.SetSilenceDurationMs(silenceDuration);
                    Console.WriteLine($"Silence duration set to: {silenceDuration}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating silence duration: {ex.Message}");
            }
        }

        private void MaxBufferSamplesTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string maxBufferSamples = maxBufferSamplesTextBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(maxBufferSamples))
                {
                    // Save to config
                    ConfigManager.Instance.SetMaxBufferSamples(maxBufferSamples);
                    Console.WriteLine($"Max buffer samples set to: {maxBufferSamples}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating max buffer samples: {ex.Message}");
            }
        }

        private async void WhisperThreadCountTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            try
            {
                // Skip if initializing
                if (_isInitializing)
                    return;

                string threadCount = whisperThreadCountTextBox.Text?.Trim() ?? "";

                if (!string.IsNullOrWhiteSpace(threadCount))
                {
                    // Validate: must be 0 or positive integer
                    if (int.TryParse(threadCount, out int count) && count >= 0)
                    {
                        int oldValue = ConfigManager.Instance.GetWhisperThreadCount();
                        if (oldValue != count)
                        {
                            // Check if service is running
                            if (localWhisperService.Instance.IsRunning)
                            {
                                MessageBoxResult result = MessageBox.Show(
                                    LocalizationManager.Instance.Strings["Msg_WhisperServiceRunning"],
                                    LocalizationManager.Instance.Strings["Title_Confirm"],
                                    MessageBoxButton.OKCancel,
                                    MessageBoxImage.Warning
                                );
                                if (result == MessageBoxResult.Cancel)
                                {
                                    // Revert to old value
                                    whisperThreadCountTextBox.Text = oldValue.ToString();
                                    return;
                                }
                                else
                                {
                                    await localWhisperService.Instance.StopAsync();
                                    audioServiceAutoTranslateCheckBox.IsChecked = false;
                                }
                            }

                            ConfigManager.Instance.SetWhisperThreadCount(threadCount);
                            Console.WriteLine($"Whisper thread count set to: {threadCount}");
                        }
                    }
                    else
                    {
                        // Reset to default if invalid
                        whisperThreadCountTextBox.Text = "0";
                        ConfigManager.Instance.SetWhisperThreadCount("0");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating whisper thread count: {ex.Message}");
            }
        }

        #region Clipboard Auto-Translate Event Handlers

        private void ClipboardAutoTranslateCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            // Skip if initializing
            if (_isInitializing) return;

            try
            {
                bool enabled = clipboardAutoTranslateCheckBox.IsChecked ?? false;
                ConfigManager.Instance.SetClipboardAutoTranslateEnabled(enabled);
                Console.WriteLine($"Clipboard auto-translate enabled: {enabled}");

                // Update MainWindow clipboard monitor state
                MainWindow.Instance?.UpdateClipboardMonitorState();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating clipboard auto-translate: {ex.Message}");
            }
        }

        private void ClipboardCopyResultCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            // Skip if initializing
            if (_isInitializing) return;

            try
            {
                bool enabled = clipboardCopyResultCheckBox.IsChecked ?? true;
                ConfigManager.Instance.SetClipboardCopyResultEnabled(enabled);
                Console.WriteLine($"Clipboard copy result enabled: {enabled}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating clipboard copy result: {ex.Message}");
            }
        }

        private void ClipboardDebounceTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // Skip if initializing
            if (_isInitializing) return;

            try
            {
                string debounceText = clipboardDebounceTextBox.Text?.Trim() ?? "";
                
                if (int.TryParse(debounceText, out int debounceMs))
                {
                    ConfigManager.Instance.SetClipboardDebounceMs(debounceMs);
                    Console.WriteLine($"Clipboard debounce set to: {debounceMs}ms");

                    // Update MainWindow clipboard monitor
                    MainWindow.Instance?.UpdateClipboardMonitorState();
                }
                else
                {
                    // Reset to current config value
                    clipboardDebounceTextBox.Text = ConfigManager.Instance.GetClipboardDebounceMs().ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating clipboard debounce: {ex.Message}");
            }
        }

        private void ClipboardMaxCharsTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            // Skip if initializing
            if (_isInitializing) return;

            try
            {
                string maxCharsText = clipboardMaxCharsTextBox.Text?.Trim() ?? "";
                
                if (int.TryParse(maxCharsText, out int maxChars))
                {
                    ConfigManager.Instance.SetClipboardMaxChars(maxChars);
                    Console.WriteLine($"Clipboard max chars set to: {maxChars}");

                    // Update MainWindow clipboard monitor
                    MainWindow.Instance?.UpdateClipboardMonitorState();
                }
                else
                {
                    // Reset to current config value
                    clipboardMaxCharsTextBox.Text = ConfigManager.Instance.GetClipboardMaxChars().ToString();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating clipboard max chars: {ex.Message}");
            }
        }

        #endregion

        private void MangaModeCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isInitializing)
            {
                return;
            }

            bool enabled = MangaModeCheckBox.IsChecked ?? false;
            ConfigManager.Instance.SetMangaMode(enabled);
            Console.WriteLine($"Manga mode set to {enabled}");

            Logic.Instance.ResetHash();
            Logic.Instance.ClearAllTextObjects();
            MainWindow.Instance.SetOCRCheckIsWanted(true);
        }
    }
}