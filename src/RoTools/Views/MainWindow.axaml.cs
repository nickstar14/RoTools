using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace RoTools.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Ask for the nicest window material the platform can give us and let
        // Avalonia walk down the list: Mica and acrylic on Windows 11, vibrancy
        // on macOS, a plain opaque window anywhere else.
        TransparencyLevelHint = new[]
        {
            WindowTransparencyLevel.Mica,
            WindowTransparencyLevel.AcrylicBlur,
            WindowTransparencyLevel.Blur,
            WindowTransparencyLevel.None,
        };

        LogoImage.Apply(SidebarLogo, "avares://RoTools/Assets/logo-wordmark.png", 46);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnTitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
    }
}
