using System.ComponentModel.DataAnnotations;

namespace DisasterRescueSystem.Models;

public class Agency : IValidatableObject
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    [Required, StringLength(50)] public string Category { get; set; } = string.Empty;
    [Required, StringLength(50)] public string RegistrationNumber { get; set; } = string.Empty;
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required, Phone] public string ContactNumber { get; set; } = string.Empty;
    [Required] public string State { get; set; } = string.Empty;
    [Required] public string District { get; set; } = string.Empty;
    [Required] public string Address { get; set; } = string.Empty;
    [Range(typeof(double), "-90", "90")] public double Latitude { get; set; }
    [Range(typeof(double), "-180", "180")] public double Longitude { get; set; }
    public AgencyStatus Status { get; set; } = AgencyStatus.Pending;
    public DateTime? RegisteredAtUtc { get; set; }
    public bool IsOperational { get; set; } = true;
    public string? RegistrationCertificatePath { get; set; }
    public ICollection<Resource> Resources { get; set; } = new List<Resource>();
    public ICollection<AgencyLocation> Locations { get; set; } = new List<AgencyLocation>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Latitude == 0 && Longitude == 0)
            yield return new ValidationResult("Select the agency's real location on the map or enter its coordinates.", new[] { nameof(Latitude), nameof(Longitude) });
    }
}

public enum AgencyStatus { Pending, Approved, Rejected }
