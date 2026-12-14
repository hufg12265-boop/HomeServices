using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class ProviderProfile
{
    public int UserId { get; set; }

    public string? Bio { get; set; }

    public byte ExperienceYears { get; set; }

    public string VerificationStatus { get; set; } = null!;

    public string? RejectionReason { get; set; }

    public decimal AverageRating { get; set; }

    public int RatingsCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? Headline { get; set; }

    public bool IsAvailable { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();

    public virtual ICollection<ProviderAvailability> ProviderAvailabilities { get; set; } = new List<ProviderAvailability>();

    public virtual ICollection<ProviderDocument> ProviderDocuments { get; set; } = new List<ProviderDocument>();

    public virtual ICollection<ProviderService> ProviderServices { get; set; } = new List<ProviderService>();

    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();

    public virtual User User { get; set; } = null!;
}
