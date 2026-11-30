using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Data;

public sealed class LegacySqlDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    public LegacySqlDbContext(DbContextOptions<LegacySqlDbContext> options) : base(options) { }

    public DbSet<Agency> Agencies => Set<Agency>();
    public DbSet<ResourceCategory> ResourceCategories => Set<ResourceCategory>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<DisasterAlert> DisasterAlerts => Set<DisasterAlert>();
    public DbSet<RescueMission> RescueMissions => Set<RescueMission>();
    public DbSet<MissionAssignment> MissionAssignments => Set<MissionAssignment>();
    public DbSet<RescueTeam> RescueTeams => Set<RescueTeam>();
    public DbSet<AgencyLocation> AgencyLocations => Set<AgencyLocation>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<MissionReport> MissionReports => Set<MissionReport>();
    public DbSet<EmailOtpChallenge> EmailOtpChallenges => Set<EmailOtpChallenge>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Agency>().HasIndex(x => x.RegistrationNumber).IsUnique();
        builder.Entity<Resource>().HasOne(x => x.Agency).WithMany(x => x.Resources).HasForeignKey(x => x.AgencyId);
        builder.Entity<Resource>().HasOne(x => x.Category).WithMany(x => x.Resources).HasForeignKey(x => x.ResourceCategoryId);
        builder.Entity<MissionAssignment>().HasOne(x => x.RescueMission).WithMany(x => x.Assignments).HasForeignKey(x => x.RescueMissionId);
        builder.Entity<MissionAssignment>().HasOne(x => x.Agency).WithMany().HasForeignKey(x => x.AgencyId);
        builder.Entity<EmailOtpChallenge>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Entity<EmailOtpChallenge>().HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        builder.Entity<EmailOtpChallenge>().HasIndex(x => x.ExpiresAtUtc);
    }
}
