using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI;
using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Upscaler_Pro___AI_Image___Video_Upscaler
{
    /// <summary>
    /// The application window. This hosts a Frame that displays pages. Add your
    /// UI and logic to MainPage.xaml / MainPage.xaml.cs instead of here so you
    /// can use Page features such as navigation events and the Loaded lifecycle.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            var settingsPath = Path.Combine(ApplicationData.Current.LocalFolder.Path, "settings.json");
            SelectTestSettings(ref settingsPath);
            _store = new(settingsPath);
            Preferences = _store.Load();
            Shell.RequestedTheme = (ElementTheme)Preferences.Theme;

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            AppWindow.SetIcon("Assets/AppIcon.ico");

            // Navigate the root frame to the main page on startup.
            RootFrame.Navigate(typeof(MainPage), this);
            Activated += (_, _) => UpdateCaption();
            Shell.Loaded += (_, _) => UpdateCaption();
            Shell.ActualThemeChanged += (_, _) => UpdateCaption();
        }

        private readonly Windows.UI.ViewManagement.AccessibilitySettings accessibility = new();

        private void UpdateCaption()
        {
            var bar = AppWindow.TitleBar;
            if (accessibility.HighContrast)
            {
                bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = bar.ButtonForegroundColor = null;
                return;
            }
            bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = Colors.Transparent;
            bar.ButtonForegroundColor = Shell.ActualTheme == ElementTheme.Dark ? Colors.White : Colors.Black;
        }

        private readonly SettingsStore _store;
        partial void SelectTestSettings(ref string path);
        partial void ObserveSettings(ContentDialog dialog, ComboBox themes, TextBox folder);
        internal OutputSettings Preferences { get; private set; }
        internal string DefaultFolder { get; } = OutputFolder.Default();
        internal string Destination => _store.Unreadable ? "" : Preferences.Folder == "" ? DefaultFolder : Preferences.Folder;

        internal async Task<string?> BrowseAsync()
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }

        internal async Task<bool> SettingsAsync()
        {
            if (Shell.XamlRoot is not { } root || root.Content is null) return false;
            var previous = Shell.RequestedTheme;
            var themes = new ComboBox { Header = "Appearance", ItemsSource = new[] { "System", "Light", "Dark" },
                SelectedIndex = (int)previous, HorizontalAlignment = HorizontalAlignment.Stretch };
            var path = new TextBox { Header = "Default output folder", Text = Preferences.Folder,
                PlaceholderText = DefaultFolder, HorizontalAlignment = HorizontalAlignment.Stretch };
            var browse = new Button { Content = "Browse…" };
            var clear = new Button { Content = "Clear" };
            var reset = new Button { Content = "Reset to defaults" };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { browse, clear } };
            var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            void Warn(string text) { error.Text = text; error.Visibility = Visibility.Visible; }
            var content = new StackPanel { Spacing = 12, Children = {
                new TextBlock { Text = "General", FontSize = 18 }, themes, path, buttons,
                new TextBlock { Text = "Applies to images and videos. Clear to use Downloads → Upscaled.", TextWrapping = TextWrapping.Wrap },
                reset, error } };
            var dialog = new ContentDialog { XamlRoot = root, RequestedTheme = previous, Title = "Settings",
                PrimaryButtonStyle = (Style)Application.Current.Resources["DialogAccent"],
                Content = content, PrimaryButtonText = "Save", CloseButtonText = "Cancel", IsPrimaryButtonEnabled = !_store.Unreadable };
            if (_store.Unreadable) Warn("Saved settings are unreadable or incompatible. The file is preserved. Select a destination in each workspace.");
            themes.SelectionChanged += (_, _) => Shell.RequestedTheme = dialog.RequestedTheme = (ElementTheme)themes.SelectedIndex;
            path.TextChanged += (_, _) =>
            {
                if (!_store.Unreadable) error.Visibility = Visibility.Collapsed;
                ToolTipService.SetToolTip(path, path.Text.Length == 0 ? DefaultFolder : path.Text);
            };
            ToolTipService.SetToolTip(path, Destination);
            clear.Click += (_, _) => path.Text = "";
            reset.Click += (_, _) => { themes.SelectedIndex = 0; path.Text = ""; };
            browse.Click += async (_, _) =>
            {
                try { if (await BrowseAsync() is string selected) path.Text = selected; }
                catch (Exception) { Warn("Could not open the folder picker. Enter a folder path instead."); }
            };
            bool saving = false;
            dialog.Closing += (_, args) => args.Cancel = saving;
            dialog.PrimaryButtonClick += async (_, args) =>
            {
                var deferral = args.GetDeferral();
                saving = true;
                content.IsHitTestVisible = dialog.IsPrimaryButtonEnabled = false;
                try
                {
                    string entered = path.Text.Trim();
                    int theme = themes.SelectedIndex;
                    Preferences = await Task.Run(() =>
                    {
                        string validated = OutputFolder.Validate(entered == "" ? DefaultFolder : entered, entered == "");
                        var next = new OutputSettings(Theme: theme, Folder: entered == "" ? "" : validated);
                        _store.Save(next);
                        return next;
                    });
                }
                catch (Exception ex)
                {
                    args.Cancel = true;
                    Warn(ex is NotSupportedException ? ex.Message : "Could not save settings. Check disk space and permissions.");
                }
                finally
                {
                    saving = false;
                    content.IsHitTestVisible = dialog.IsPrimaryButtonEnabled = true;
                    deferral.Complete();
                }
            };
            ObserveSettings(dialog, themes, path);
            try { return await dialog.ShowAsync() == ContentDialogResult.Primary; }
            finally { Shell.RequestedTheme = (ElementTheme)Preferences.Theme; }
        }
    }
}
