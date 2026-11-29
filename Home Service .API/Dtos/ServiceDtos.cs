using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public static class BookingTypes
{
    public static readonly string[] All =
        { "Hourly", "Daily", "Monthly", "Yearly", "PerSession", "PerVisit", "PerRequest" };
}

public class PriceDto
{
    [Required] public string BookingType { get; set; } = "";
    [Range(0.01, 1000000)] public decimal Price { get; set; }
}

public class CreateServiceDto
{
    public int CategoryId { get; set; }
    [Required, StringLength(150)] public string Title { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    [Required, MinLength(1)] public List<PriceDto> Prices { get; set; } = new();
}

public class UpdateServiceDto
{
    public int CategoryId { get; set; }
    [Required, StringLength(150)] public string Title { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SetPricesDto
{
    [Required, MinLength(1)] public List<PriceDto> Prices { get; set; } = new();
}

public class AvailabilitySlotDto
{
    [Range(0, 6)] public int DayOfWeek { get; set; }          // 0 = Sunday ... 6 = Saturday
    [Required] public string StartTime { get; set; } = "";    // "HH:mm"
    [Required] public string EndTime { get; set; } = "";      // "HH:mm"
}

public class SetAvailabilityDto
{
    public List<AvailabilitySlotDto> Slots { get; set; } = new();
}
