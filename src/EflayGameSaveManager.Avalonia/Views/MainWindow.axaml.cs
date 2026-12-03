using Avalonia.Controls;
using Avalonia.Interactivity;
using EflayGameSaveManager.Avalonia.ViewModels;

namespace EflayGameSaveManager.Avalonia.Views;

public partial class MainWindow : Window
{
    private DmcTrainerWindow? _dmcTrainerWindow;

    public MainWindow()
    {
        InitializeComponent();
    }
    private void OpenDmcTrainer(object? sender, RoutedEventArgs e)
    {
        if (_dmcTrainerWindow is not null) { _dmcTrainerWindow.Activate(); return; }
        if (DataContext is not MainWindowViewModel vm) return;
        _dmcTrainerWindow = new DmcTrainerWindow(() =>
        {
            if (!vm.IsDmcSelected)
                throw new System.InvalidOperationException(vm.IsEnglish ? "Select DmC in the save manager first." : "请先在存档工具中选择 DmC。");
            return vm.CurrentDeviceGamePath;
        }, vm.IsEnglish);
        _dmcTrainerWindow.Closed += (_, _) => _dmcTrainerWindow = null;
        _dmcTrainerWindow.Show();
    }
}