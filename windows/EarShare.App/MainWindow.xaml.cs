using System.Windows;
using EarShare.App.ViewModels;

namespace EarShare.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => (DataContext as MainViewModel)?.NotifyWindowLoaded();
    }
}
