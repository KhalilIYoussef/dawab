using Dawab.Mobile.ViewModels;

namespace Dawab.Mobile.Views;

public partial class OpportunitiesPage : ContentPage
{
    public OpportunitiesPage(OpportunitiesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
