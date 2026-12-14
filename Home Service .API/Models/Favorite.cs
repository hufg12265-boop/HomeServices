using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class Favorite
{
    public int CustomerId { get; set; }

    public int ProviderId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual User Customer { get; set; } = null!;

    public virtual ProviderProfile Provider { get; set; } = null!;
}
