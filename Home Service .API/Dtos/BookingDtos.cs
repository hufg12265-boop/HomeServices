using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public class CreateBookingDto
{
    public int ProviderServiceId { get; set; }
    [Required] public string BookingType { get; set; } = "";         // Hourly / Monthly / Yearly ...
    public DateTime StartDateTime { get; set; }                       // booking date + time
    [Range(1, 100)] public int Quantity { get; set; } = 1;            // hours / months / years / units
    [Required, StringLength(300)] public string Address { get; set; } = "";
    [StringLength(500)] public string? Notes { get; set; }
}

public class ReasonDto
{
    [Required, StringLength(500)] public string Reason { get; set; } = "";
}
