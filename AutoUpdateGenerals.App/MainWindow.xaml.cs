using System.Windows;

namespace AutoUpdateGenerals.App;

public partial class MainWindow : Window
{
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
}
