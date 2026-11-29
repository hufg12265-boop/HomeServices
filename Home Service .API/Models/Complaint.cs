using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class Complaint
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int? BookingId { get; set; }

    public string Subject { get; set; } = null!;

    public string Description { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string? AdminResponse { get; set; }

    public int? ResolvedByAdminId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public virtual Booking? Booking { get; set; }

    public virtual User? ResolvedByAdmin { get; set; }

    public virtual User User { get; set; } = null!;
}
