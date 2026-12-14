using System.ComponentModel.DataAnnotations;

namespace HomeServices.Api.Dtos;

public class CategoryDto
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateProviderProfileDto
{
    [StringLength(150)] public string? Headline { get; set; }        // e.g. "Private Family Driver"
    [StringLength(1000)] public string? Bio { get; set; }
    [Range(0, 60)] public int ExperienceYears { get; set; }
}

public class AddDocumentDto
{
    [Required, StringLength(50)] public string DocumentType { get; set; } = "";
    [Required, StringLength(500)] public string FileUrl { get; set; } = "";
}

public class RejectProviderDto
{
    [Required, StringLength(500)] public string Reason { get; set; } = "";
}

public class UserStatusDto
{
    public bool IsActive { get; set; }
}

public class AvailabilityStatusDto
{
    public bool IsAvailable { get; set; }                            // "Available for new requests"
}
