namespace HomeServices.Api.Services;

public static class BookingStatuses
{
    public const string Pending = "Pending";
    public const string Accepted = "Accepted";
    public const string Confirmed = "Confirmed";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Disputed = "Disputed";

    // Statuses that occupy the provider's time (same list as the database trigger)
    public static readonly string[] Blocking = { Accepted, Confirmed, InProgress };
}

public static class PriceCalculator
{
    // Total price = unit price x number of units (hours / days / months / years).
    // PerSession / PerVisit / PerRequest are a flat price.
    public static (decimal? Total, string? Error) Calculate(
        string bookingType, DateTime start, DateTime end, decimal unitPrice)
    {
        if (end <= start) return (null, "End must be after start.");

        switch (bookingType)
        {
            case "Hourly":
            {
                var minutes = (end - start).TotalMinutes;
                if (minutes < 60) return (null, "Hourly bookings must be at least 1 hour.");
                var hours = (int)Math.Ceiling(minutes / 60.0);
                if (hours > 24) return (null, "Hourly bookings cannot exceed 24 hours. Use Daily instead.");
                return (Round(hours * unitPrice), null);
            }
            case "Daily":
            {
                var days = (int)Math.Ceiling((end - start).TotalDays);
                if (days > 31) return (null, "Daily bookings cannot exceed 31 days. Use Monthly instead.");
                return (Round(days * unitPrice), null);
            }
            case "Monthly":
            {
                var months = CountPeriods(start, end, (d, n) => d.AddMonths(n), 24);
                if (months > 24) return (null, "Monthly bookings cannot exceed 24 months. Use Yearly instead.");
                return (Round(months * unitPrice), null);
            }
            case "Yearly":
            {
                var years = CountPeriods(start, end, (d, n) => d.AddYears(n), 5);
                if (years > 5) return (null, "Yearly bookings cannot exceed 5 years.");
                return (Round(years * unitPrice), null);
            }
            case "PerSession":
            case "PerVisit":
            case "PerRequest":
                return (Round(unitPrice), null);
            default:
                return (null, $"Unknown booking type '{bookingType}'.");
        }
    }

    // Number of whole periods needed to cover [start, end] (rounded up)
    private static int CountPeriods(DateTime start, DateTime end, Func<DateTime, int, DateTime> add, int max)
    {
        var n = 0;
        while (n <= max && add(start, n) < end) n++;
        return n;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
