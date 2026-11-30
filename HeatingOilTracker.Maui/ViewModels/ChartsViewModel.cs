using HeatingOilTracker.Core.Interfaces;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HeatingOilTracker.Maui.ViewModels;

public class ChartsViewModel : INotifyPropertyChanged
{
    private readonly IDataService _dataService;
    private readonly IWeatherService _weatherService;

    private static readonly SolidColorPaint CrosshairPaint = new(SKColor.Parse("#94a3b8"))
    {
        StrokeThickness = 1,
        PathEffect = new DashEffect([4, 4])
    };

    private bool _hasData;
    private bool _hasKFactorData;
    private bool _hasDeliveryComparisonData;
    private ObservableCollection<ISeries> _burnRateSeries = new();
    private ObservableCollection<ISeries> _priceSeries = new();
    private ObservableCollection<ISeries> _kFactorSeries = new();
    private ObservableCollection<ISeries> _deliveryComparisonSeries = new();
    private Axis[] _burnRateXAxes = [];
    private Axis[] _burnRateYAxes = [];
    private Axis[] _priceXAxes = [];
    private Axis[] _priceYAxes = [];
    private Axis[] _kFactorXAxes = [];
    private Axis[] _kFactorYAxes = [];
    private Axis[] _deliveryComparisonXAxes = [];
    private Axis[] _deliveryComparisonYAxes = [];

    public bool HasData { get => _hasData; set => SetProperty(ref _hasData, value); }
    public bool HasKFactorData { get => _hasKFactorData; set => SetProperty(ref _hasKFactorData, value); }
    public bool HasDeliveryComparisonData { get => _hasDeliveryComparisonData; set => SetProperty(ref _hasDeliveryComparisonData, value); }
    public ObservableCollection<ISeries> BurnRateSeries { get => _burnRateSeries; set => SetProperty(ref _burnRateSeries, value); }
    public ObservableCollection<ISeries> PriceSeries { get => _priceSeries; set => SetProperty(ref _priceSeries, value); }
    public ObservableCollection<ISeries> KFactorSeries { get => _kFactorSeries; set => SetProperty(ref _kFactorSeries, value); }
    public ObservableCollection<ISeries> DeliveryComparisonSeries { get => _deliveryComparisonSeries; set => SetProperty(ref _deliveryComparisonSeries, value); }
    public Axis[] BurnRateXAxes { get => _burnRateXAxes; set => SetProperty(ref _burnRateXAxes, value); }
    public Axis[] BurnRateYAxes { get => _burnRateYAxes; set => SetProperty(ref _burnRateYAxes, value); }
    public Axis[] PriceXAxes { get => _priceXAxes; set => SetProperty(ref _priceXAxes, value); }
    public Axis[] PriceYAxes { get => _priceYAxes; set => SetProperty(ref _priceYAxes, value); }
    public Axis[] KFactorXAxes { get => _kFactorXAxes; set => SetProperty(ref _kFactorXAxes, value); }
    public Axis[] KFactorYAxes { get => _kFactorYAxes; set => SetProperty(ref _kFactorYAxes, value); }
    public Axis[] DeliveryComparisonXAxes { get => _deliveryComparisonXAxes; set => SetProperty(ref _deliveryComparisonXAxes, value); }
    public Axis[] DeliveryComparisonYAxes { get => _deliveryComparisonYAxes; set => SetProperty(ref _deliveryComparisonYAxes, value); }

    public ChartsViewModel(IDataService dataService, IWeatherService weatherService)
    {
        _dataService = dataService;
        _weatherService = weatherService;
        _syncZoom = Preferences.Default.Get(SyncZoomPreferenceKey, false);
        InitializeAxes();

        foreach (var axis in AllXAxes)
            axis.PropertyChanged += OnXAxisPropertyChanged;
    }

    private const string SyncZoomPreferenceKey = "ChartsSyncZoom";
    private bool _syncZoom;
    private bool _propagatingLimits;

    /// <summary>
    /// When true, zooming or panning any chart applies the same date range to every chart.
    /// All X axes are <see cref="DateTimeAxis"/> instances, so their limits share units (ticks).
    /// </summary>
    public bool SyncZoom
    {
        get => _syncZoom;
        set
        {
            if (!SetProperty(ref _syncZoom, value)) return;
            Preferences.Default.Set(SyncZoomPreferenceKey, value);
            // Start from a common view so the charts don't snap to whichever one moves next.
            if (value) ResetZoom();
        }
    }

    public IEnumerable<Axis> AllXAxes =>
        new[] { BurnRateXAxes, PriceXAxes, KFactorXAxes, DeliveryComparisonXAxes }.SelectMany(a => a);

    public void ResetZoom()
    {
        _propagatingLimits = true;
        try
        {
            foreach (var axis in AllXAxes)
                axis.MinLimit = axis.MaxLimit = null;
        }
        finally { _propagatingLimits = false; }
    }

    private void OnXAxisPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_syncZoom || _propagatingLimits || sender is not Axis source) return;
        if (e.PropertyName is not (nameof(Axis.MinLimit) or nameof(Axis.MaxLimit))) return;

        _propagatingLimits = true;
        try
        {
            foreach (var axis in AllXAxes.Where(a => !ReferenceEquals(a, source)))
            {
                axis.MinLimit = source.MinLimit;
                axis.MaxLimit = source.MaxLimit;
            }
        }
        finally { _propagatingLimits = false; }
    }

    private void InitializeAxes()
    {
        BurnRateXAxes =
        [
            new DateTimeAxis(TimeSpan.FromDays(30), date => date.ToString("MMM yyyy"))
            {
                Name = "Date",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                CrosshairPaint = CrosshairPaint,
                CrosshairSnapEnabled = true
            }
        ];
        BurnRateYAxes =
        [
            new Axis
            {
                Name = "Gallons per Day",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                MinLimit = 0
            }
        ];
        PriceXAxes =
        [
            new DateTimeAxis(TimeSpan.FromDays(30), date => date.ToString("MMM yyyy"))
            {
                Name = "Date",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                CrosshairPaint = CrosshairPaint,
                CrosshairSnapEnabled = true
            }
        ];
        PriceYAxes =
        [
            new Axis
            {
                Name = "Price per Gallon ($)",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                Labeler = value => value.ToString("C2"),
                MinLimit = 0
            }
        ];
        KFactorXAxes =
        [
            new DateTimeAxis(TimeSpan.FromDays(30), date => date.ToString("MMM yyyy"))
            {
                Name = "Date",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                CrosshairPaint = CrosshairPaint,
                CrosshairSnapEnabled = true
            }
        ];
        KFactorYAxes =
        [
            new Axis
            {
                Name = "K-Factor (HDD/gal)",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                Labeler = value => value.ToString("F1"),
                MinLimit = 0
            }
        ];
        DeliveryComparisonXAxes =
        [
            new DateTimeAxis(TimeSpan.FromDays(30), date => date.ToString("MMM yyyy"))
            {
                Name = "Date",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                CrosshairPaint = CrosshairPaint,
                CrosshairSnapEnabled = true
            }
        ];
        DeliveryComparisonYAxes =
        [
            new Axis
            {
                Name = "Gallons",
                NamePaint = new SolidColorPaint(SKColors.Gray),
                LabelsPaint = new SolidColorPaint(SKColors.Gray),
                Labeler = value => value.ToString("F0")
            }
        ];
    }

    public async Task LoadChartsAsync()
    {
        var deliveries = await _dataService.GetDeliveriesAsync();
        var weatherData = await _dataService.GetWeatherHistoryAsync();
        var sorted = deliveries.OrderBy(d => d.Date).ToList();

        HasData = sorted.Count > 0;

        if (!HasData)
        {
            BurnRateSeries = new();
            PriceSeries = new();
            KFactorSeries = new();
            DeliveryComparisonSeries = new();
            HasKFactorData = false;
            HasDeliveryComparisonData = false;
            return;
        }

        var burnRatePoints = new List<DateTimePoint>();
        var kFactorPoints = new List<DateTimePoint>();

        for (int i = 1; i < sorted.Count; i++)
        {
            var days = (sorted[i].Date - sorted[i - 1].Date).TotalDays;
            if (days > 0)
            {
                var gallonsPerDay = (double)(sorted[i].Gallons / (decimal)days);
                burnRatePoints.Add(new DateTimePoint(sorted[i].Date, gallonsPerDay));

                if (weatherData.Count > 0)
                {
                    var hdd = _weatherService.CalculateHDD(weatherData, sorted[i - 1].Date, sorted[i].Date);
                    if (hdd > 200)
                    {
                        var kFactor = (double)_weatherService.CalculateKFactor(sorted[i].Gallons, hdd);
                        kFactorPoints.Add(new DateTimePoint(sorted[i].Date, kFactor));
                    }
                }
            }
        }

        var pricePoints = sorted
            .Select(d => new DateTimePoint(d.Date, (double)d.PricePerGallon))
            .ToList();

        BurnRateSeries = new ObservableCollection<ISeries>
        {
            new LineSeries<DateTimePoint>
            {
                Values = burnRatePoints,
                Name = "Gallons/Day",
                Fill = null,
                GeometrySize = 7,
                GeometryStroke = new SolidColorPaint(SKColor.Parse("#2563eb")) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(SKColors.White),
                Stroke = new SolidColorPaint(SKColor.Parse("#2563eb")) { StrokeThickness = 3 },
                LineSmoothness = 0,
                YToolTipLabelFormatter = point => $"{point.Model?.Value:F1} gal/day"
            }
        };

        PriceSeries = new ObservableCollection<ISeries>
        {
            new LineSeries<DateTimePoint>
            {
                Values = pricePoints,
                Name = "$/Gallon",
                Fill = null,
                GeometrySize = 7,
                GeometryStroke = new SolidColorPaint(SKColor.Parse("#16a34a")) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(SKColors.White),
                Stroke = new SolidColorPaint(SKColor.Parse("#16a34a")) { StrokeThickness = 3 },
                LineSmoothness = 0,
                YToolTipLabelFormatter = point => $"{point.Model?.Value:C3}/gal"
            }
        };

        HasKFactorData = kFactorPoints.Count > 0;

        KFactorSeries = new ObservableCollection<ISeries>
        {
            new LineSeries<DateTimePoint>
            {
                Values = kFactorPoints,
                Name = "K-Factor",
                Fill = null,
                GeometrySize = 7,
                GeometryStroke = new SolidColorPaint(SKColor.Parse("#dc2626")) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(SKColors.White),
                Stroke = new SolidColorPaint(SKColor.Parse("#dc2626")) { StrokeThickness = 3 },
                LineSmoothness = 0,
                YToolTipLabelFormatter = point => $"{point.Model?.Value:F3} gal/HDD"
            }
        };

        var actualDeliveredPoints = new List<DateTimePoint>();
        var estimatedHddPoints = new List<DateTimePoint>();
        var estimatedBurnRatePoints = new List<DateTimePoint>();

        var offSeasonRates = new List<double>();
        var heatingSeasonRates = new List<double>();

        for (int i = 1; i < sorted.Count; i++)
        {
            var days = (sorted[i].Date - sorted[i - 1].Date).TotalDays;
            if (days > 0)
            {
                var rate = (double)sorted[i].Gallons / days;
                var month = sorted[i].Date.Month;
                var prevMonth = sorted[i - 1].Date.Month;
                var isOffSeasonDelivery = month >= 4 && month <= 9 && prevMonth >= 4 && prevMonth <= 9 && days >= 60;
                if (isOffSeasonDelivery) offSeasonRates.Add(rate);
                else if (month >= 10 || month <= 3) heatingSeasonRates.Add(rate);
            }
        }

        var avgOffSeasonBurnRate = offSeasonRates.Count > 0 ? offSeasonRates.Average() : 0;
        var avgHeatingSeasonBurnRate = heatingSeasonRates.Count > 0 ? heatingSeasonRates.Average() : 0;

        if (weatherData.Count > 0 && kFactorPoints.Count > 0)
        {
            var avgKFactor = kFactorPoints.Average(p => p.Value ?? 0);

            for (int i = 1; i < sorted.Count; i++)
            {
                var hdd = _weatherService.CalculateHDD(weatherData, sorted[i - 1].Date, sorted[i].Date);
                var days = (sorted[i].Date - sorted[i - 1].Date).TotalDays;

                actualDeliveredPoints.Add(new DateTimePoint(sorted[i].Date, (double)sorted[i].Gallons));

                if (avgKFactor > 0 && hdd > 0)
                    estimatedHddPoints.Add(new DateTimePoint(sorted[i].Date, (double)hdd / avgKFactor));
                else
                    estimatedHddPoints.Add(new DateTimePoint(sorted[i].Date, null));

                var offSeasonDays = 0;
                var heatingSeasonDays = 0;
                var current = sorted[i - 1].Date.AddDays(1);
                while (current <= sorted[i].Date)
                {
                    var m = current.Month;
                    if (m >= 4 && m <= 9) offSeasonDays++;
                    else heatingSeasonDays++;
                    current = current.AddDays(1);
                }

                if ((avgOffSeasonBurnRate > 0 || avgHeatingSeasonBurnRate > 0) && days > 0)
                    estimatedBurnRatePoints.Add(new DateTimePoint(sorted[i].Date,
                        (avgOffSeasonBurnRate * offSeasonDays) + (avgHeatingSeasonBurnRate * heatingSeasonDays)));
                else
                    estimatedBurnRatePoints.Add(new DateTimePoint(sorted[i].Date, null));
            }
        }

        HasDeliveryComparisonData = actualDeliveredPoints.Count > 0;

        DeliveryComparisonSeries = new ObservableCollection<ISeries>
        {
            new ColumnSeries<DateTimePoint>
            {
                Values = actualDeliveredPoints,
                Name = "Actual Delivered",
                Fill = new SolidColorPaint(SKColor.Parse("#2563eb")),
                MaxBarWidth = 6,
                YToolTipLabelFormatter = point => $"{point.Model?.Value:F1} gal"
            },
            new ColumnSeries<DateTimePoint>
            {
                Values = estimatedHddPoints,
                Name = "Est. (HDD)",
                Fill = new SolidColorPaint(SKColor.Parse("#f97316")),
                MaxBarWidth = 6,
                YToolTipLabelFormatter = point => $"{point.Model?.Value:F1} gal"
            },
            new ColumnSeries<DateTimePoint>
            {
                Values = estimatedBurnRatePoints,
                Name = "Est. (Burn Rate)",
                Fill = new SolidColorPaint(SKColor.Parse("#10b981")),
                MaxBarWidth = 6,
                YToolTipLabelFormatter = point => $"{point.Model?.Value:F1} gal"
            }
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}