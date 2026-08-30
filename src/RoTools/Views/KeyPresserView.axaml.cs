using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RoTools.Views;

public partial class KeyPresserView : UserControl
{
    public KeyPresserView() => InitializeComponent();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
