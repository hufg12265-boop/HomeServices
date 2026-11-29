using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public class CreateBookingDto
{
    public int ProviderServiceId { get; set; }
    [Required] public string BookingType { get; set; } = "";
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    [Required, StringLength(300)] public string Address { get; set; } = "";
    [StringLength(500)] public string? Notes { get; set; }
}

public class ReasonDto
{
    [Required, StringLength(500)] public string Reason { get; set; } = "";
}
