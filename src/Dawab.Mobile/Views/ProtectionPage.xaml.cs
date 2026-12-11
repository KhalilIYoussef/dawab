using Dawab.Mobile.ViewModels;

namespace Dawab.Mobile.Views;

public partial class ProtectionPage : ContentPage
{
    public ProtectionPage(ProtectionViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
