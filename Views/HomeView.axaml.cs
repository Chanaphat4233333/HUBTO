using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MySocketApp.Views;

public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
    }

    public void OnGoClicked(object? sender, RoutedEventArgs e)
    {
        OpenUrl("https://uat-ekyc-platform.one.th/th");
    }

    public void OnSharepointClicked(object? sender, RoutedEventArgs e)
    {
        OpenUrl("https://kkumail.sharepoint.com/sites/ChanaphatResume/SitePages/EventPlanHome.aspx");
    }

    public void OnPlcClicked(object? sender, RoutedEventArgs e)
    {
        ImageOverlayPanel.IsVisible = true;
    }

    public void OnCloseOverlayClicked(object? sender, RoutedEventArgs e)
    {
        ImageOverlayPanel.IsVisible = false;
    }

    public void OnOverlayBackgroundPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source == ImageOverlayPanel)
        {
            ImageOverlayPanel.IsVisible = false;
        }
    }

    private void OpenUrl(string url)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", url);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to open URL: {ex.Message}");
        }
    }
}
