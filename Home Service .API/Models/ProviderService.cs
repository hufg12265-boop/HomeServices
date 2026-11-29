using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class ProviderService
{
    public int Id { get; set; }

    public int ProviderId { get; set; }

    public int CategoryId { get; set; }

    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual ServiceCategory Category { get; set; } = null!;

    public virtual ProviderProfile Provider { get; set; } = null!;

    public virtual ICollection<ServicePrice> ServicePrices { get; set; } = new List<ServicePrice>();
}
