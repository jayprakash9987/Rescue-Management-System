using System.ComponentModel.DataAnnotations;

namespace DisasterRescueSystem.Models;

public class RescueMission
{
    public int Id { get; set; }
    [Required] public string Title { get; set; } = string.Empty;
    [Required] public string Description { get; set; } = string.Empty;
    [Required] public string Location { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public MissionPriority Priority { get; set; }
    public MissionStatus Status { get; set; } = MissionStatus.Pending;
    public DateTime AssignmentDate { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? StatusUpdatedAtUtc { get; set; }
    public int? DisasterAlertId { get; set; }
    public DisasterAlert? DisasterAlert { get; set; }
    public ICollection<MissionAssignment> Assignments { get; set; } = new List<MissionAssignment>();
    public ICollection<MissionReport> Reports { get; set; } = new List<MissionReport>();
}

public enum MissionPriority { Low, Medium, High, Critical }
public enum MissionStatus { Pending, Assigned, InProgress, Completed, Cancelled }

public class MissionAssignment
{
    public int Id { get; set; }
    public int RescueMissionId { get; set; }
    public RescueMission? RescueMission { get; set; }
    public int AgencyId { get; set; }
    public Agency? Agency { get; set; }
    public int? RescueTeamId { get; set; }
    public RescueTeam? RescueTeam { get; set; }
}

public class RescueTeam
{
    public int Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public int AgencyId { get; set; }
    public Agency? Agency { get; set; }
    public bool IsAvailable { get; set; } = true;
}
