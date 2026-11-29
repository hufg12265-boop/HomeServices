using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class ProviderAvailability
{
    public int Id { get; set; }

    public int ProviderId { get; set; }

    public byte DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public virtual ProviderProfile Provider { get; set; } = null!;
}
