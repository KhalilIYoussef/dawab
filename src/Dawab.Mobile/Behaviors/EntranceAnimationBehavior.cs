namespace Dawab.Mobile.Behaviors;

/// <summary>
/// Applies a subtle fade and vertical entrance transition when a visual element loads.
/// </summary>
public sealed class EntranceAnimationBehavior : Behavior<VisualElement>
{
    public static readonly BindableProperty DelayMsProperty =
        BindableProperty.Create(nameof(DelayMs), typeof(int), typeof(EntranceAnimationBehavior), 0);

    public static readonly BindableProperty DurationMsProperty =
        BindableProperty.Create(nameof(DurationMs), typeof(uint), typeof(EntranceAnimationBehavior), (uint)380);

    public static readonly BindableProperty TranslateOffsetProperty =
        BindableProperty.Create(nameof(TranslateOffset), typeof(double), typeof(EntranceAnimationBehavior), 18d);

    private bool _hasAnimated;

    public int DelayMs
    {
        get => (int)GetValue(DelayMsProperty);
        set => SetValue(DelayMsProperty, value);
    }

    public uint DurationMs
    {
        get => (uint)GetValue(DurationMsProperty);
        set => SetValue(DurationMsProperty, value);
    }

    public double TranslateOffset
    {
        get => (double)GetValue(TranslateOffsetProperty);
        set => SetValue(TranslateOffsetProperty, value);
    }

    protected override void OnAttachedTo(VisualElement bindable)
    {
        base.OnAttachedTo(bindable);
        bindable.Opacity = 0;
        bindable.TranslationY = TranslateOffset;
        bindable.Loaded += OnElementLoaded;
    }

    protected override void OnDetachingFrom(VisualElement bindable)
    {
        bindable.Loaded -= OnElementLoaded;
        base.OnDetachingFrom(bindable);
    }

    private async void OnElementLoaded(object? sender, EventArgs e)
    {
        if (_hasAnimated || sender is not VisualElement element)
        {
            return;
        }

        _hasAnimated = true;
        if (DelayMs > 0)
        {
            await Task.Delay(DelayMs);
        }

        await Task.WhenAll(
            element.FadeToAsync(1, DurationMs, Easing.CubicOut),
            element.TranslateToAsync(0, 0, DurationMs, Easing.CubicOut));
    }
}
