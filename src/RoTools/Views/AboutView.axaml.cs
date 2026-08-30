using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RoTools.Views;

public partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
        LogoImage.Apply(AboutLogo, "avares://RoTools/Assets/logo-icon.png", 76);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
