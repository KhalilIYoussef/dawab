using System.Windows.Input;

namespace Dawab.Mobile.Views.Controls;

public partial class CycleOpportunityCard : ContentView
{
    public static readonly BindableProperty TapCommandProperty =
        BindableProperty.Create(nameof(TapCommand), typeof(ICommand), typeof(CycleOpportunityCard));

    public CycleOpportunityCard()
    {
        InitializeComponent();
    }

    public ICommand? TapCommand
    {
        get => (ICommand?)GetValue(TapCommandProperty);
        set => SetValue(TapCommandProperty, value);
    }
}
