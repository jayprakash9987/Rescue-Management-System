using System.ComponentModel.DataAnnotations;

namespace DisasterRescueSystem.Models;

public class Resource
{
    public int Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    [Range(0, int.MaxValue)] public int AvailableQuantity { get; set; }
    [Range(0, int.MaxValue)] public int AllocatedQuantity { get; set; }
    [Range(0, int.MaxValue)] public int DeployedQuantity { get; set; }
    public int AgencyId { get; set; }
    public Agency? Agency { get; set; }
    public int ResourceCategoryId { get; set; }
    public ResourceCategory? Category { get; set; }
}

public class ResourceCategory
{
    public int Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public ICollection<Resource> Resources { get; set; } = new List<Resource>();
}
