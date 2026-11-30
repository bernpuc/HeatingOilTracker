using HeatingOilTracker.Maui.ViewModels;
using LiveChartsCore.Drawing;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Maui;

namespace HeatingOilTracker.Maui.Views;

public partial class ChartsPage : ContentPage
{
    private readonly ChartsViewModel _viewModel;

#if WINDOWS
    // Stores the full-data X range for each chart, captured on the first zoom interaction
    // while limits are still null. Used to prevent zooming out past the natural extent.
    private readonly Dictionary<CartesianChart, (double Min, double Max)> _naturalRanges = new();
#endif

    public ChartsPage(ChartsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;

#if WINDOWS
        BurnRateOverlay.HandlerChanged           += (_, _) => AttachWindowsZoom(BurnRateOverlay,           BurnRateChart);
        PriceOverlay.HandlerChanged              += (_, _) => AttachWindowsZoom(PriceOverlay,              PriceChart);
        KFactorOverlay.HandlerChanged            += (_, _) => AttachWindowsZoom(KFactorOverlay,            KFactorChart);
        DeliveryComparisonOverlay.HandlerChanged += (_, _) => AttachWindowsZoom(DeliveryComparisonOverlay, DeliveryComparisonChart);
#endif
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
#if WINDOWS
        // Clear cached ranges so a data reload captures fresh extents.
        _naturalRanges.Clear();
#endif
        _ = _viewModel.LoadChartsAsync();
    }

    private void OnSyncZoomLabelTapped(object? sender, TappedEventArgs e) =>
        _viewModel.SyncZoom = !_viewModel.SyncZoom;

#if WINDOWS
    private void AttachWindowsZoom(Grid overlay, CartesianChart chart)
    {
        if (overlay.Handler?.PlatformView is not Microsoft.UI.Xaml.FrameworkElement platformView)
            return;

        platformView.PointerWheelChanged += (_, args) =>
        {
            var point = args.GetCurrentPoint(platformView);
            var delta = point.Properties.MouseWheelDelta;

            if (args.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
            {
                args.Handled = true;
                ZoomChartX(chart, point.Position.X, delta > 0);
            }
            // No Ctrl: don't mark handled — bubbles to ScrollViewer → normal scroll.
        };

        platformView.PointerWheelChanged += (_, args) =>
        {
            var point = args.GetCurrentPoint(platformView);
            if (args.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
                return; // handled by the zoom handler above

            // Horizontal wheel (tilt wheel / touchpad) or Shift+wheel scrolls a zoomed chart sideways.
            var horizontal = point.Properties.IsHorizontalMouseWheel;
            var shift = args.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Shift);
            if (!horizontal && !shift) return; // plain wheel bubbles to the page ScrollView
            if (!IsZoomed(chart)) return;

            var delta = point.Properties.MouseWheelDelta;
            // Wheel-up / tilt-left moves toward earlier data; one notch ≈ 10% of the visible width.
            var pixels = (horizontal ? delta : -delta) / 120.0 * chart.Width * 0.1;
            PanChartX(chart, pixels);
            args.Handled = true;
        };

        // Click-and-drag pans the chart when zoomed in.
        double? dragLastX = null;

        platformView.PointerPressed += (_, args) =>
        {
            var point = args.GetCurrentPoint(platformView);
            if (!point.Properties.IsLeftButtonPressed || !IsZoomed(chart)) return;
            dragLastX = point.Position.X;
            platformView.CapturePointer(args.Pointer);
            args.Handled = true;
        };

        platformView.PointerMoved += (_, args) =>
        {
            if (dragLastX is not { } lastX) return;
            var x = args.GetCurrentPoint(platformView).Position.X;
            PanChartX(chart, x - lastX);
            dragLastX = x;
            args.Handled = true;
        };

        void EndDrag(object _, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs args)
        {
            if (dragLastX == null) return;
            dragLastX = null;
            platformView.ReleasePointerCapture(args.Pointer);
        }

        platformView.PointerReleased     += EndDrag;
        platformView.PointerCaptureLost  += EndDrag;
        platformView.PointerCanceled     += EndDrag;

        platformView.DoubleTapped += (_, _) =>
        {
            if (_viewModel.SyncZoom)
            {
                _viewModel.ResetZoom();
                return;
            }
            foreach (var axis in chart.XAxes.OfType<Axis>())
                axis.MinLimit = axis.MaxLimit = null;
        };
    }

    private static bool IsZoomed(CartesianChart chart) =>
        chart.XAxes?.OfType<Axis>().FirstOrDefault() is { MinLimit: not null, MaxLimit: not null };

    /// <summary>
    /// Shifts the visible X window by a pixel distance. Positive <paramref name="pixelDelta"/>
    /// moves the content right (revealing earlier data), matching drag direction.
    /// Clamped to the natural full-data range captured on first zoom.
    /// </summary>
    private void PanChartX(CartesianChart chart, double pixelDelta)
    {
        var axis = chart.XAxes?.OfType<Axis>().FirstOrDefault();
        if (axis is not { MinLimit: { } min, MaxLimit: { } max }) return;

        var dataDelta = chart.ScalePixelsToData(new LvcPointD(0, 0)).X
                      - chart.ScalePixelsToData(new LvcPointD(pixelDelta, 0)).X;

        var newMin = min + dataDelta;
        var newMax = max + dataDelta;

        if (TryGetPanBounds(chart, out var nat))
        {
            if (newMin < nat.Min) { newMax += nat.Min - newMin; newMin = nat.Min; }
            if (newMax > nat.Max) { newMin -= newMax - nat.Max; newMax = nat.Max; }
        }

        axis.MinLimit = newMin;
        axis.MaxLimit = newMax;
    }

    private void ZoomChartX(CartesianChart chart, double pivotPixelX, bool zoomIn)
    {
        var axis = chart.XAxes?.OfType<Axis>().FirstOrDefault();
        if (axis == null) return;

        var w = chart.Width;
        if (w <= 0) return;

        // Capture the natural full-data range the first time we zoom while at auto-fit.
        // In sync mode every chart's range is captured, since they all move together.
        foreach (var c in _viewModel.SyncZoom ? AllCharts : [chart])
            CaptureNaturalRange(c);

        if (!zoomIn)
        {
            if (TryGetPanBounds(chart, out var nat))
            {
                // If the next zoom-out step would meet or exceed the full data range, reset instead.
                var currentRange = chart.ScalePixelsToData(new LvcPointD(w, 0)).X
                                 - chart.ScalePixelsToData(new LvcPointD(0, 0)).X;
                if (currentRange * 1.333 >= nat.Max - nat.Min)
                {
                    axis.MinLimit = null;
                    axis.MaxLimit = null;
                    return;
                }
            }
            else if (axis.MinLimit == null)
            {
                return; // already at full view, no natural range stored yet
            }
        }

        var leftData  = chart.ScalePixelsToData(new LvcPointD(0, 0)).X;
        var rightData = chart.ScalePixelsToData(new LvcPointD(w, 0)).X;
        var pivotData = chart.ScalePixelsToData(new LvcPointD(pivotPixelX, 0)).X;

        var range      = rightData - leftData;
        if (range <= 0) return;

        var factor     = zoomIn ? 0.75 : 1.333;
        var newRange   = range * factor;
        var pivotRatio = (pivotData - leftData) / range;
        axis.MinLimit  = pivotData - newRange * pivotRatio;
        axis.MaxLimit  = pivotData + newRange * (1 - pivotRatio);
    }

    private CartesianChart[] AllCharts =>
        [BurnRateChart, PriceChart, KFactorChart, DeliveryComparisonChart];

    private void CaptureNaturalRange(CartesianChart chart)
    {
        if (_naturalRanges.ContainsKey(chart)) return;
        var axis = chart.XAxes?.OfType<Axis>().FirstOrDefault();
        if (axis is not { MinLimit: null, MaxLimit: null }) return;
        var w = chart.Width;
        if (w <= 0) return; // hidden chart (e.g. no K-Factor data)
        var nl = chart.ScalePixelsToData(new LvcPointD(0, 0)).X;
        var nr = chart.ScalePixelsToData(new LvcPointD(w, 0)).X;
        if (nr > nl) _naturalRanges[chart] = (nl, nr);
    }

    /// <summary>
    /// The range a chart may be zoomed/panned within: its own data extent, or in sync mode
    /// the union of all charts' extents so no chart's data becomes unreachable.
    /// </summary>
    private bool TryGetPanBounds(CartesianChart chart, out (double Min, double Max) bounds)
    {
        if (!_viewModel.SyncZoom)
            return _naturalRanges.TryGetValue(chart, out bounds);

        bounds = default;
        if (_naturalRanges.Count == 0) return false;
        bounds = (_naturalRanges.Values.Min(r => r.Min), _naturalRanges.Values.Max(r => r.Max));
        return true;
    }
#endif
}
