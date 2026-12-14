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

public static class BookingCodes
{
    // Booking id 1 -> BK1001
    public static string From(int id) => $"BK{1000 + id}";
}

public static class PriceCalculator
{
    public record Quote(decimal UnitPrice, int Quantity, decimal Total, DateTime End);

    // Total = unit price x quantity. The end time is calculated from the start and the quantity.
    public static (Quote? Result, string? Error) Calculate(
        string bookingType, DateTime start, int quantity, decimal unitPrice)
    {
        var (max, label) = bookingType switch
        {
            "Hourly" => (24, "hours"),
            "Daily" => (31, "days"),
            "Monthly" => (24, "months"),
            "Yearly" => (5, "years"),
            "PerSession" or "PerVisit" or "PerRequest" => (10, "units"),
            _ => (0, "")
        };

        if (max == 0)
            return (null, $"Unknown booking type '{bookingType}'.");
        if (quantity < 1 || quantity > max)
            return (null, $"Quantity must be between 1 and {max} {label} for {bookingType} bookings.");

        var end = bookingType switch
        {
            "Daily" => start.AddDays(quantity),
            "Monthly" => start.AddMonths(quantity),
            "Yearly" => start.AddYears(quantity),
            _ => start.AddHours(quantity) // Hourly, and 1 hour per unit for session/visit/request types
        };

        var total = Math.Round(unitPrice * quantity, 2, MidpointRounding.AwayFromZero);
        return (new Quote(unitPrice, quantity, total, end), null);
    }
}
