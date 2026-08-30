using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace RoTools.Views;

public partial class ClickerView : UserControl
{
    public ClickerView() => InitializeComponent();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
