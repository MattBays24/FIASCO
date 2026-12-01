using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FIASCO.Animations;

/// <summary>
/// Reusable animations you can switch on from XAML, so pages and controls
/// don't each need their own storyboards.
///
/// Example: fade and slide a panel in whenever it becomes visible.
/// <code>
/// xmlns:anim="clr-namespace:FIASCO.Animations"
/// &lt;Grid anim:Animate.FadeIn="True" anim:Animate.Delay="0:0:0.1"/&gt;
/// </code>
///
/// Animations are skipped when Windows has "Show animations" turned off,
/// so the app respects people who prefer less motion.
/// </summary>
public static class Animate
{
    /// <summary>The standard length of an animation in Fiasco.</summary>
    public static readonly Duration Normal = new(TimeSpan.FromMilliseconds(250));

    /// <summary>For small things like hover and selection changes.</summary>
    public static readonly Duration Fast = new(TimeSpan.FromMilliseconds(150));

    /// <summary>Starts fast and settles gently. Used by every Fiasco animation.</summary>
    public static readonly IEasingFunction EaseOut = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });

    /// <summary>True when Windows allows animations (Settings, Accessibility, Visual effects).</summary>
    public static bool IsEnabled => SystemParameters.ClientAreaAnimation;

    // ---- FadeIn ------------------------------------------------------------

    /// <summary>Fades the element in and slides it up into place each time it becomes visible.</summary>
    public static readonly DependencyProperty FadeInProperty = DependencyProperty.RegisterAttached(
        "FadeIn", typeof(bool), typeof(Animate), new PropertyMetadata(false, OnFadeInChanged));

    public static bool GetFadeIn(DependencyObject element) => (bool)element.GetValue(FadeInProperty);

    public static void SetFadeIn(DependencyObject element, bool value) => element.SetValue(FadeInProperty, value);

    /// <summary>How long to wait before the fade starts. Use it to stagger several elements.</summary>
    public static readonly DependencyProperty DelayProperty = DependencyProperty.RegisterAttached(
        "Delay", typeof(TimeSpan), typeof(Animate), new PropertyMetadata(TimeSpan.Zero));

    public static TimeSpan GetDelay(DependencyObject element) => (TimeSpan)element.GetValue(DelayProperty);

    public static void SetDelay(DependencyObject element, TimeSpan value) => element.SetValue(DelayProperty, value);

    /// <summary>How far below its place the element starts, in pixels. Default 12.</summary>
    public static readonly DependencyProperty OffsetProperty = DependencyProperty.RegisterAttached(
        "Offset", typeof(double), typeof(Animate), new PropertyMetadata(12.0));

    public static double GetOffset(DependencyObject element) => (double)element.GetValue(OffsetProperty);

    public static void SetOffset(DependencyObject element, double value) => element.SetValue(OffsetProperty, value);

    private static void OnFadeInChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
            return;

        element.IsVisibleChanged -= OnIsVisibleChanged;

        if ((bool)e.NewValue)
            element.IsVisibleChanged += OnIsVisibleChanged;
    }

    private static void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement element && (bool)e.NewValue)
            PlayFadeIn(element);
    }

    /// <summary>Runs the fade-and-slide on any element. Can also be called from code.</summary>
    public static void PlayFadeIn(FrameworkElement element)
    {
        if (!IsEnabled)
            return;

        // Use our own TranslateTransform so we never overwrite one the element already has.
        if (element.RenderTransform is not TranslateTransform slide)
        {
            slide = new TranslateTransform();
            element.RenderTransform = slide;
        }

        TimeSpan delay = GetDelay(element);

        var fade = new DoubleAnimation(0, 1, Normal) { BeginTime = delay, EasingFunction = EaseOut };
        var move = new DoubleAnimation(GetOffset(element), 0, Normal) { BeginTime = delay, EasingFunction = EaseOut };

        // Start hidden so nothing flickers during the delay.
        element.Opacity = 0;

        element.BeginAnimation(UIElement.OpacityProperty, fade);
        slide.BeginAnimation(TranslateTransform.YProperty, move);
    }

    // ---- Spin --------------------------------------------------------------

    /// <summary>
    /// Turns the element round and round while it's visible, for "working on it" icons.
    /// Set RenderTransformOrigin="0.5,0.5" on it so it spins about its middle.
    /// </summary>
    public static readonly DependencyProperty SpinProperty = DependencyProperty.RegisterAttached(
        "Spin", typeof(bool), typeof(Animate), new PropertyMetadata(false, OnSpinChanged));

    public static bool GetSpin(DependencyObject element) => (bool)element.GetValue(SpinProperty);

    public static void SetSpin(DependencyObject element, bool value) => element.SetValue(SpinProperty, value);

    private static void OnSpinChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
            return;

        element.IsVisibleChanged -= OnSpinVisibleChanged;

        if ((bool)e.NewValue)
        {
            element.IsVisibleChanged += OnSpinVisibleChanged;
            UpdateSpin(element);
        }
    }

    private static void OnSpinVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement element)
            UpdateSpin(element);
    }

    private static void UpdateSpin(FrameworkElement element)
    {
        if (element.RenderTransform is not RotateTransform rotate)
        {
            rotate = new RotateTransform();
            element.RenderTransform = rotate;
        }

        // Only spin while it can be seen, so a hidden spinner costs nothing.
        if (element.IsVisible && IsEnabled)
        {
            var turn = new DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(1.1)))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            rotate.BeginAnimation(RotateTransform.AngleProperty, turn);
        }
        else
        {
            rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        }
    }

    // ---- GrowIn ------------------------------------------------------------

    /// <summary>
    /// Grows the element out from its left edge each time it appears, for bars that show an
    /// amount (like a folder's share of the disk). Uses <see cref="DelayProperty"/> too.
    /// Put it on a wrapper if the element's own RenderTransform is bound to something.
    /// </summary>
    public static readonly DependencyProperty GrowInProperty = DependencyProperty.RegisterAttached(
        "GrowIn", typeof(bool), typeof(Animate), new PropertyMetadata(false, OnGrowInChanged));

    public static bool GetGrowIn(DependencyObject element) => (bool)element.GetValue(GrowInProperty);

    public static void SetGrowIn(DependencyObject element, bool value) => element.SetValue(GrowInProperty, value);

    private static void OnGrowInChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
            return;

        element.Loaded -= OnGrowInLoaded;
        element.IsVisibleChanged -= OnGrowInVisibleChanged;

        if ((bool)e.NewValue)
        {
            element.Loaded += OnGrowInLoaded;
            element.IsVisibleChanged += OnGrowInVisibleChanged;
        }
    }

    private static void OnGrowInLoaded(object sender, RoutedEventArgs e) => PlayGrowIn((FrameworkElement)sender);

    private static void OnGrowInVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if ((bool)e.NewValue)
            PlayGrowIn((FrameworkElement)sender);
    }

    /// <summary>Runs the grow-from-the-left on any element. Can also be called from code.</summary>
    public static void PlayGrowIn(FrameworkElement element)
    {
        if (!IsEnabled || !element.IsVisible)
            return;

        if (element.RenderTransform is not ScaleTransform grow)
        {
            grow = new ScaleTransform();
            element.RenderTransform = grow;
        }

        element.RenderTransformOrigin = new Point(0, 0.5);
        grow.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(450))) { BeginTime = GetDelay(element), EasingFunction = EaseOut });
    }

    // ---- PulseOnChange -----------------------------------------------------

    /// <summary>
    /// Makes a TextBlock pulse gently each time its text changes, for live counters
    /// (like files counted while measuring) so they feel alive without being distracting.
    /// </summary>
    public static readonly DependencyProperty PulseOnChangeProperty = DependencyProperty.RegisterAttached(
        "PulseOnChange", typeof(bool), typeof(Animate), new PropertyMetadata(false, OnPulseChanged));

    public static bool GetPulseOnChange(DependencyObject element) => (bool)element.GetValue(PulseOnChangeProperty);

    public static void SetPulseOnChange(DependencyObject element, bool value) => element.SetValue(PulseOnChangeProperty, value);

    private static void OnPulseChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not System.Windows.Controls.TextBlock text)
            return;

        var descriptor = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(
            System.Windows.Controls.TextBlock.TextProperty, typeof(System.Windows.Controls.TextBlock));

        descriptor.RemoveValueChanged(text, OnPulseTextChanged);
        if ((bool)e.NewValue)
            descriptor.AddValueChanged(text, OnPulseTextChanged);
    }

    private static void OnPulseTextChanged(object? sender, EventArgs e)
    {
        if (sender is not FrameworkElement element || !IsEnabled || !element.IsVisible)
            return;

        // Only start a new pulse once the last one has mostly finished, so fast counters don't jitter.
        if (element.Opacity < 0.95)
            return;

        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0.55, 1, Fast) { EasingFunction = EaseOut });
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
