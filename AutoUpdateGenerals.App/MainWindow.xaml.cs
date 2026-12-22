using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace AutoUpdateGenerals.App;

public partial class MainWindow : Window
{
    private bool _closing;
    private bool _readyToClose;

    private const int BorderColorAttribute = 34;
    private const int CaptionColorAttribute = 35;
    private const int TextColorAttribute = 36;

    public MainWindow()
    {
        InitializeComponent();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    /// <summary>Colours the title bar and the window border to match the window where Windows 11 allows it; elsewhere they stay as they are.</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            int caption = 0x00332B23; // #232B33 as a COLORREF (0x00BBGGRR)
            int text = 0x00EEEBE8; // #E8EBEE
            int border = 0x0067594B; // #4B5967
            _ = DwmSetWindowAttribute(handle, CaptionColorAttribute, ref caption, sizeof(int));
            _ = DwmSetWindowAttribute(handle, TextColorAttribute, ref text, sizeof(int));
            _ = DwmSetWindowAttribute(handle, BorderColorAttribute, ref border, sizeof(int));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Without the call the title bar and border keep the system colours.
        }
    }

    private const string SuperHackersAddress = "https://github.com/TheSuperHackers";

    /// <summary>Opens the community builders' GitHub page in the default browser, off the window's thread.</summary>
    private void OnSuperHackersClick(object sender, RoutedEventArgs e) => _ = Task.Run(() =>
    {
        try
        {
            Process.Start(new ProcessStartInfo(SuperHackersAddress) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            // No browser is registered: the link does nothing.
        }
    });

    /// <summary>The height fits the rows; once measured it is fixed, so only the width can be resized.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        FixHeight();
        if (DataContext is MainViewModel main)
        {
            main.AppUpdate.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(AppUpdateViewModel.IsVisible))
                {
                    RefitHeight();
                }
            };
        }
    }

    private void FixHeight()
    {
        MinHeight = ActualHeight;
        MaxHeight = ActualHeight;
    }

    /// <summary>The update strip appeared or went away: let the height fit the content again, then fix it.</summary>
    private void RefitHeight()
    {
        MinHeight = 0;
        MaxHeight = double.PositiveInfinity;
        SizeToContent = SizeToContent.Manual;
        SizeToContent = SizeToContent.Height;
        Dispatcher.InvokeAsync(FixHeight, DispatcherPriority.Loaded);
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
