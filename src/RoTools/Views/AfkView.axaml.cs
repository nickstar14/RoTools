using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RoTools.Views;

public partial class AfkView : UserControl
{
    public AfkView() => InitializeComponent();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
