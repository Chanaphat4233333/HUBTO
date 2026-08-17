using Avalonia.Controls;
using Avalonia.Interactivity;
using System;

namespace MySocketApp.Views;

public partial class PlcZoomWindow : Window
{
    public PlcZoomWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnZoomInClicked(object? sender, RoutedEventArgs e)
    {
        ZoomSlider.Value = Math.Min(ZoomSlider.Maximum, ZoomSlider.Value + 0.1);
    }

    private void OnZoomOutClicked(object? sender, RoutedEventArgs e)
    {
        ZoomSlider.Value = Math.Max(ZoomSlider.Minimum, ZoomSlider.Value - 0.1);
    }

    private void OnZoomResetClicked(object? sender, RoutedEventArgs e)
    {
        ZoomSlider.Value = 1.0;
    }
}
