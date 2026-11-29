using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class BookingStatusHistory
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public string Status { get; set; } = null!;

    public int? ChangedByUserId { get; set; }

    public string? Note { get; set; }

    public DateTime ChangedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual User? ChangedByUser { get; set; }
}
