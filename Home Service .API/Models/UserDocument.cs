using System;
using System.Collections.Generic;

namespace HomeServices.Api.Models;

public partial class UserDocument
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string DocumentType { get; set; } = null!;

    public string FileName { get; set; } = null!;

    public string StoredPath { get; set; } = null!;

    public string ContentType { get; set; } = null!;

    public int SizeBytes { get; set; }

    public DateTime UploadedAt { get; set; }

    public virtual User User { get; set; } = null!;
}
