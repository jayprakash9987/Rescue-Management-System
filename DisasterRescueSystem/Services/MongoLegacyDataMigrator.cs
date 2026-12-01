using DisasterRescueSystem.Data;
using DisasterRescueSystem.Models;
using MongoDB.Bson;
using MongoDB.Driver;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;

namespace DisasterRescueSystem.Services;

public sealed class MongoLegacyDataMigrator
{
    private const string MigrationId = "LegacySqlOperationalDataV1";

    public async Task MigrateAsync(
        LegacySqlDbContext legacy,
        MongoOperationalStore mongo,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var migrations = mongo.Database.GetCollection<BsonDocument>("SystemMigrations");
        var migrationFilter = Builders<BsonDocument>.Filter.Eq("_id", MigrationId);
        if (await migrations.Find(migrationFilter).AnyAsync(cancellationToken))
            return;

        try
        {
            if (!await legacy.Database.CanConnectAsync(cancellationToken))
            {
                logger.LogWarning("Legacy SQL Server is unavailable. SQL data migration to MongoDB has not completed; it will be retried on the next startup.");
                return;
            }
        }
        catch (DbException ex)
        {
            logger.LogError(ex, "Legacy SQL Server could not be checked for migration. Existing SQL data was left unchanged.");
            return;
        }

        await ImportAsync(legacy.Agencies, mongo.Agencies, x => x.Id, cancellationToken);
        await ImportAsync(legacy.ResourceCategories, mongo.ResourceCategories, x => x.Id, cancellationToken);
        await ImportAsync(legacy.Resources, mongo.Resources, x => x.Id, cancellationToken);
        await ImportAsync(legacy.DisasterAlerts, mongo.DisasterAlerts, x => x.Id, cancellationToken);
        await ImportAsync(legacy.RescueMissions, mongo.RescueMissions, x => x.Id, cancellationToken);
        await ImportAsync(legacy.MissionAssignments, mongo.MissionAssignments, x => x.Id, cancellationToken);
        await ImportAsync(legacy.RescueTeams, mongo.RescueTeams, x => x.Id, cancellationToken);
        await ImportAsync(legacy.AgencyLocations, mongo.AgencyLocations, x => x.Id, cancellationToken);
        await ImportAsync(legacy.Notifications, mongo.Notifications, x => x.Id, cancellationToken);
        await ImportAsync(legacy.MissionReports, mongo.MissionReports, x => x.Id, cancellationToken);

        var challenges = await legacy.EmailOtpChallenges.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var challenge in challenges)
        {
            await mongo.EmailOtpChallenges.ReplaceOneAsync(
                x => x.Id == challenge.Id,
                challenge,
                new ReplaceOptions { IsUpsert = true },
                cancellationToken);
        }

        await migrations.ReplaceOneAsync(
            migrationFilter,
            new BsonDocument
            {
                ["_id"] = MigrationId,
                ["completedAtUtc"] = DateTime.UtcNow
            },
            new ReplaceOptions { IsUpsert = true },
            cancellationToken);
        logger.LogInformation("Legacy SQL operational records were copied to MongoDB.");
    }

    private static async Task ImportAsync<TEntity>(
        DbSet<TEntity> source,
        IMongoCollection<TEntity> destination,
        System.Linq.Expressions.Expression<Func<TEntity, int>> id,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var records = await source.AsNoTracking().ToListAsync(cancellationToken);
        foreach (var record in records)
        {
            await destination.ReplaceOneAsync(
                Builders<TEntity>.Filter.Eq(id, id.Compile()(record)),
                record,
                new ReplaceOptions { IsUpsert = true },
                cancellationToken);
        }
    }
}
