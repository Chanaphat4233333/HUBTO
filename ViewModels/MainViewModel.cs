using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MySocketApp.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAuthVisible))]
    [NotifyPropertyChangedFor(nameof(IsHomeVisible))]
    [NotifyPropertyChangedFor(nameof(IsObjectDetectVisible))]
    [NotifyPropertyChangedFor(nameof(IsSegmentationVisible))]
    [NotifyPropertyChangedFor(nameof(IsHmiVisible))]
    private bool _isAuthorized = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAuthVisible))]
    [NotifyPropertyChangedFor(nameof(IsHomeVisible))]
    [NotifyPropertyChangedFor(nameof(IsObjectDetectVisible))]
    [NotifyPropertyChangedFor(nameof(IsSegmentationVisible))]
    [NotifyPropertyChangedFor(nameof(IsHmiVisible))]
    private string _currentPage = "Auth";

    public bool IsAuthVisible => !IsAuthorized || CurrentPage == "Auth";
    public bool IsHomeVisible => IsAuthorized && CurrentPage == "Home";
    public bool IsObjectDetectVisible => IsAuthorized && CurrentPage == "Object-Detect";
    public bool IsSegmentationVisible => IsAuthorized && CurrentPage == "Segmentation";
    public bool IsHmiVisible => IsAuthorized && CurrentPage == "HMI";

    [RelayCommand]
    private void Navigate(string page)
    {
        if (IsAuthorized)
        {
            CurrentPage = page;
        }
    }
}
