using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class ServiceCategory
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<ProviderService> ProviderServices { get; set; } = new List<ProviderService>();
}
