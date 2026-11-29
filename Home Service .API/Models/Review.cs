using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class Review
{
    public int Id { get; set; }

    public int BookingId { get; set; }

    public int CustomerId { get; set; }

    public int ProviderId { get; set; }

    public byte Rating { get; set; }

    public string? Comment { get; set; }

    public bool IsHidden { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual User Customer { get; set; } = null!;

    public virtual ProviderProfile Provider { get; set; } = null!;
}
