using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class CustomerProfile
{
    public int UserId { get; set; }

    public string? DefaultAddress { get; set; }

    public string? City { get; set; }

    public virtual User User { get; set; } = null!;
}
