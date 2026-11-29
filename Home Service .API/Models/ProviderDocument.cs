using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class ProviderDocument
{
    public int Id { get; set; }

    public int ProviderId { get; set; }

    public string DocumentType { get; set; } = null!;

    public string FileUrl { get; set; } = null!;

    public DateTime UploadedAt { get; set; }

    public virtual ProviderProfile Provider { get; set; } = null!;
}
