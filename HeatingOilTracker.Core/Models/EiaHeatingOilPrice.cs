namespace HeatingOilTracker.Core.Models;

/// <summary>
/// A single weekly residential heating oil price data point from the EIA API.
/// </summary>
public record EiaHeatingOilPrice(
    DateOnly Period,
    string RegionCode,
    string RegionName,
    decimal PricePerGallon
)
{
    /// <summary>
    /// Finds the price closest to one year before the newest entry, or null if there is none
    /// within 10 days of it. Goes by date because EIA skips most weeks outside heating season.
    /// </summary>
    public static EiaHeatingOilPrice? FindYearAgo(IReadOnlyList<EiaHeatingOilPrice> prices)
    {
        if (prices.Count == 0) return null;

        var target = prices.Max(p => p.Period).AddDays(-364).DayNumber;
        var closest = prices.MinBy(p => Math.Abs(p.Period.DayNumber - target))!; // non-null: list isn't empty
        return Math.Abs(closest.Period.DayNumber - target) <= 10 ? closest : null;
    }
}
