using Avalonia.Controls;
using Tempo.ViewModels;

namespace Tempo.Views;

public partial class ConfirmDialog : UserControl
{
    public ConfirmDialog()
    {
        InitializeComponent();
    }

    private void HoldPressed(object? sender, EventArgs e) => ((MainViewModel)DataContext!).IsConfirmPressed = true;
}
