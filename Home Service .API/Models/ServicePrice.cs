using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class ServicePrice
{
    public int Id { get; set; }

    public int ProviderServiceId { get; set; }

    public string BookingType { get; set; } = null!;

    public decimal Price { get; set; }

    public virtual ProviderService ProviderService { get; set; } = null!;
}
