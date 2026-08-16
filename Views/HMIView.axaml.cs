using Avalonia.Controls;
using MySocketApp.ViewModels;

namespace MySocketApp.Views;

public partial class HMIView : UserControl
{
    public HMIView()
    {
        InitializeComponent();
        DataContext = new HMIViewModel();
    }
}
