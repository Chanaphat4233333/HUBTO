using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MySocketApp.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHomeVisible))]
    [NotifyPropertyChangedFor(nameof(IsObjectDetectVisible))]
    [NotifyPropertyChangedFor(nameof(IsSegmentationVisible))]
    private string _currentPage = "Home";

    public bool IsHomeVisible => CurrentPage == "Home";
    public bool IsObjectDetectVisible => CurrentPage == "Object-Detect";
    public bool IsSegmentationVisible => CurrentPage == "Segmentation";

    [RelayCommand]
    private void Navigate(string page)
    {
        CurrentPage = page;
    }
}
