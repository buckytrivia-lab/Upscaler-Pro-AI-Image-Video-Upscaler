using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI;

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

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            AppWindow.SetIcon("Assets/AppIcon.ico");

            // Navigate the root frame to the main page on startup.
            RootFrame.Navigate(typeof(MainPage), this);
            Shell.Loaded += (_, _) => UpdateCaption();
            Shell.ActualThemeChanged += (_, _) => UpdateCaption();
        }

        private void UpdateCaption()
        {
            var bar = AppWindow.TitleBar;
            bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = Colors.Transparent;
            bar.ButtonForegroundColor = Shell.ActualTheme == ElementTheme.Dark ? Colors.White : Colors.Black;
        }

        private async void Settings(object sender, RoutedEventArgs e)
        {
            if (Shell.XamlRoot is not { } root || root.Content is null) return;
            var button = (Button)sender;
            button.IsEnabled = false;
            var previous = Shell.RequestedTheme;
            var themes = new ComboBox { Header = "Appearance", ItemsSource = new[] { "System", "Light", "Dark" },
                SelectedIndex = (int)previous, HorizontalAlignment = HorizontalAlignment.Stretch };
            var content = new StackPanel { Spacing = 12 };
            content.Children.Add(themes);
            content.Children.Add(new TextBlock { Text = "Applies until you close Upscaler Pro." });
            var dialog = new ContentDialog { XamlRoot = root, RequestedTheme = previous, Title = "Settings",
                Content = content, PrimaryButtonText = "Save", SecondaryButtonText = "Reset to defaults", CloseButtonText = "Cancel" };
            themes.SelectionChanged += (_, _) => Shell.RequestedTheme = dialog.RequestedTheme = (ElementTheme)themes.SelectedIndex;
            dialog.SecondaryButtonClick += (_, args) => { args.Cancel = true; themes.SelectedIndex = 0; };
            try
            {
                if (await dialog.ShowAsync() != ContentDialogResult.Primary) Shell.RequestedTheme = previous;
            }
            finally { button.IsEnabled = true; }
        }
    }
}
