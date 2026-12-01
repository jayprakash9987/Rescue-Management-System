using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace DisasterRescueSystem.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public string? FirebaseUid { get; set; }

    [NotMapped]
    public List<string> RoleIds { get; set; } = [];

    [NotMapped]
    public List<MongoExternalLogin> ExternalLogins { get; set; } = [];

    [NotMapped]
    public List<MongoIdentityClaim> Claims { get; set; } = [];
}

public sealed class ApplicationRole : IdentityRole
{
    public ApplicationRole() { }
    public ApplicationRole(string roleName) : base(roleName) { }

    [NotMapped]
    public List<MongoIdentityClaim> Claims { get; set; } = [];
}

public sealed class MongoExternalLogin
{
    public string LoginProvider { get; set; } = string.Empty;
    public string ProviderKey { get; set; } = string.Empty;
    public string? ProviderDisplayName { get; set; }
}

public sealed class MongoIdentityClaim
{
    public string Type { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string ValueType { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string OriginalIssuer { get; set; } = string.Empty;
}
