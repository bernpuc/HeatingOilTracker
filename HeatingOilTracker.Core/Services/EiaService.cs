using HeatingOilTracker.Core.Interfaces;
using HeatingOilTracker.Core.Models;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace HeatingOilTracker.Core.Services;

/// <summary>
/// Fetches No. 2 heating oil retail prices from the EIA API v2.
/// API docs: https://www.eia.gov/opendata/documentation.php
/// Series: petroleum/pri/wfr — Weekly Heating Oil and Propane Prices
/// Product: EPD2F — No. 2 Heating Oil
/// Process: PRS — Price Delivered to Residential Consumers (PWR, wholesale, is excluded)
/// Residential prices are weekly from October to March, with at most a few points in between.
/// </summary>
public class EiaService : IEiaService
{
    private const string BaseUrl = "https://api.eia.gov/v2/petroleum/pri/wfr/data/";
    private const string HeatingOilProduct = "EPD2F";
    private const string ResidentialProcess = "PRS";

    // The project URL is required: since 2026-12-18 EIA's firewall answers 403 to a bare name/version.
    private const string UserAgent = "HeatingOilTracker/1.0 (+https://github.com/bernpuc/HeatingOilTracker)";

    private readonly HttpClient _httpClient;
    private readonly Func<string> _getApiKey;

    public EiaService(string apiKey) : this(() => apiKey, new HttpClient()) { }
    public EiaService(Func<string> getApiKey) : this(getApiKey, new HttpClient()) { }

    public EiaService(Func<string> getApiKey, HttpClient httpClient)
    {
        _getApiKey = getApiKey;
        _httpClient = httpClient;
        _httpClient.DefaultRequestHeaders.Add("User-Agent", UserAgent);
    }

    public async Task<List<EiaHeatingOilPrice>> GetWeeklyPricesAsync(string regionCode, int weeks = 52)
    {
        var url = BuildUrl(regionCode, weeks, DateOnly.FromDateTime(DateTime.Today).AddDays(-7 * weeks));
        return await FetchPricesAsync(url);
    }

    public async Task<EiaHeatingOilPrice?> GetLatestPriceAsync(string regionCode)
    {
        var url = BuildUrl(regionCode, length: 1);
        var results = await FetchPricesAsync(url);
        return results.Count > 0 ? results[0] : null;
    }

    public async Task<List<EiaHeatingOilPrice>> GetLatestPricesAllRegionsAsync()
    {
        // Fetch one data point per region concurrently
        var tasks = EiaRegion.All.Select(r => GetLatestPriceAsync(r.Code));
        var results = await Task.WhenAll(tasks);
        return results.OfType<EiaHeatingOilPrice>().ToList();
    }

    // ── Private helpers ──────────────────────────────────────────────────────

    private string BuildUrl(string regionCode, int length, DateOnly? start = null) =>
        $"{BaseUrl}?api_key={Uri.EscapeDataString(_getApiKey())}" +
        $"&frequency=weekly" +
        $"&data[0]=value" +
        $"&facets[product][]={HeatingOilProduct}" +
        $"&facets[process][]={ResidentialProcess}" +
        $"&facets[duoarea][]={regionCode}" +
        (start is { } s ? $"&start={s:yyyy-MM-dd}" : "") +
        $"&sort[0][column]=period" +
        $"&sort[0][direction]=desc" +
        $"&length={length}";

    private async Task<string> GetJsonAsync(string url)
    {
        // Checked before sending: a firewall block would otherwise hide a missing key.
        if (string.IsNullOrWhiteSpace(_getApiKey()))
            throw new EiaApiException(EiaFailure.ApiKeyMissing);

        try
        {
            using var response = await _httpClient.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();

            return response.IsSuccessStatusCode
                ? body
                : throw new EiaApiException(ClassifyFailure(response.StatusCode, body), response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new EiaApiException(EiaFailure.Network, innerException: ex);
        }
    }

    private static EiaFailure ClassifyFailure(HttpStatusCode status, string body)
    {
        var code = ReadErrorCode(body);

        if (status == HttpStatusCode.TooManyRequests || code == "OVER_RATE_LIMIT")
            return EiaFailure.RateLimited;
        if (code?.StartsWith("API_KEY_", StringComparison.Ordinal) == true)
            return EiaFailure.ApiKeyRejected;

        // EIA reports key problems as JSON; its firewall returns an HTML "Access Denied" page.
        return status == HttpStatusCode.Forbidden && code is null
            ? EiaFailure.Blocked
            : EiaFailure.HttpError;
    }

    /// <summary>Reads error.code from an EIA JSON error body; null when the body isn't one.</summary>
    private static string? ReadErrorCode(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("code", out var code)
                && code.ValueKind == JsonValueKind.String
                    ? code.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<List<EiaHeatingOilPrice>> FetchPricesAsync(string url)
    {
        var json = await GetJsonAsync(url);
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("response", out var response) ||
            !response.TryGetProperty("data", out var dataArray))
            return [];

        var results = new List<EiaHeatingOilPrice>();

        foreach (var item in dataArray.EnumerateArray())
        {
            var periodStr  = item.GetProperty("period").GetString();
            var regionCode = item.GetProperty("duoarea").GetString() ?? string.Empty;
            var regionName = item.GetProperty("area-name").GetString() ?? string.Empty;
            var valueStr   = item.GetProperty("value").GetString();

            if (!DateOnly.TryParse(periodStr, out var period))
                continue;

            // EIA returns value as string; null/"" means data not available for that week
            if (!decimal.TryParse(valueStr, NumberStyles.Number, CultureInfo.InvariantCulture, out var price))
                continue;

            results.Add(new EiaHeatingOilPrice(period, regionCode, regionName, price));
        }

        return results.OrderByDescending(r => r.Period).ToList();
    }
}
