using System.ComponentModel;
using System.Windows;

namespace AutoUpdateGenerals.App;

public partial class MainWindow : Window
{
    private bool _closing;
    private bool _readyToClose;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>The height fits the rows; once measured it is fixed, so only the width can be resized.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        MinHeight = ActualHeight;
        MaxHeight = ActualHeight;
    }

    /// <summary>
    /// Cancels downloads and keeps the window open until every running operation has ended (an install takes a few
    /// seconds), then closes it.
    /// </summary>
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_readyToClose || DataContext is not MainViewModel main)
        {
            return;
        }

        if (!main.BeginShutdown())
        {
            return;
        }

        e.Cancel = true;
        if (_closing)
        {
            return;
        }

        _closing = true;
        do
        {
            await main.WhenIdleAsync();
        }
        while (main.IsAnyOperationRunning);

        _readyToClose = true;
        Close();
    }
}
