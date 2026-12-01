using DisasterRescueSystem.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace DisasterRescueSystem.Services;

public sealed class MongoOperationalStore
{
    private const string CountersCollectionName = "Counters";
    private const string AgenciesCollectionName = "Agencies";
    private const string ResourceCategoriesCollectionName = "ResourceCategories";
    private const string ResourcesCollectionName = "Resources";
    private const string DisasterAlertsCollectionName = "DisasterAlerts";
    private const string RescueMissionsCollectionName = "RescueMissions";
    private const string MissionAssignmentsCollectionName = "MissionAssignments";
    private const string RescueTeamsCollectionName = "RescueTeams";
    private const string AgencyLocationsCollectionName = "AgencyLocations";
    private const string NotificationsCollectionName = "Notifications";
    private const string MissionReportsCollectionName = "MissionReports";
    private const string EmailOtpChallengesCollectionName = "EmailOtpChallenges";

    private static readonly object ClassMapLock = new();
    private static bool _classMapsRegistered;

    private readonly IMongoDatabase _database;
    private readonly IMongoCollection<MongoSequenceCounter> _counters;

    static MongoOperationalStore()
    {
        EnsureClassMapsRegistered();
    }

    public MongoOperationalStore(IMongoDatabase database)
    {
        _database = database;
        _counters = database.GetCollection<MongoSequenceCounter>(CountersCollectionName);
        Agencies = database.GetCollection<Agency>(AgenciesCollectionName);
        ResourceCategories = database.GetCollection<ResourceCategory>(ResourceCategoriesCollectionName);
        Resources = database.GetCollection<Resource>(ResourcesCollectionName);
        DisasterAlerts = database.GetCollection<DisasterAlert>(DisasterAlertsCollectionName);
        RescueMissions = database.GetCollection<RescueMission>(RescueMissionsCollectionName);
        MissionAssignments = database.GetCollection<MissionAssignment>(MissionAssignmentsCollectionName);
        RescueTeams = database.GetCollection<RescueTeam>(RescueTeamsCollectionName);
        AgencyLocations = database.GetCollection<AgencyLocation>(AgencyLocationsCollectionName);
        Notifications = database.GetCollection<Notification>(NotificationsCollectionName);
        MissionReports = database.GetCollection<MissionReport>(MissionReportsCollectionName);
        EmailOtpChallenges = database.GetCollection<EmailOtpChallenge>(EmailOtpChallengesCollectionName);
    }

    public IMongoCollection<Agency> Agencies { get; }
    public IMongoDatabase Database => _database;
    public IMongoCollection<ResourceCategory> ResourceCategories { get; }
    public IMongoCollection<Resource> Resources { get; }
    public IMongoCollection<DisasterAlert> DisasterAlerts { get; }
    public IMongoCollection<RescueMission> RescueMissions { get; }
    public IMongoCollection<MissionAssignment> MissionAssignments { get; }
    public IMongoCollection<RescueTeam> RescueTeams { get; }
    public IMongoCollection<AgencyLocation> AgencyLocations { get; }
    public IMongoCollection<Notification> Notifications { get; }
    public IMongoCollection<MissionReport> MissionReports { get; }
    public IMongoCollection<EmailOtpChallenge> EmailOtpChallenges { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await EnsureIndexesAsync(cancellationToken);
        await EnsureCountersSyncedAsync(cancellationToken);
        await SeedResourceCategoriesAsync(cancellationToken);
    }

    public async Task<int> NextIdAsync(string collectionName, CancellationToken cancellationToken = default)
    {
        var result = await _counters.FindOneAndUpdateAsync(
            Builders<MongoSequenceCounter>.Filter.Eq(x => x.Id, collectionName),
            Builders<MongoSequenceCounter>.Update.Inc(x => x.Seq, 1),
            new FindOneAndUpdateOptions<MongoSequenceCounter>
            {
                IsUpsert = true,
                ReturnDocument = ReturnDocument.After
            },
            cancellationToken);

        return result.Seq;
    }

    public async Task<Agency> InsertAgencyAsync(Agency agency, CancellationToken cancellationToken = default)
    {
        agency.Id = await NextIdAsync(AgenciesCollectionName, cancellationToken);
        await Agencies.InsertOneAsync(agency, cancellationToken: cancellationToken);
        return agency;
    }

    public async Task<DisasterAlert> InsertAlertAsync(DisasterAlert alert, CancellationToken cancellationToken = default)
    {
        alert.Id = await NextIdAsync(DisasterAlertsCollectionName, cancellationToken);
        await DisasterAlerts.InsertOneAsync(alert, cancellationToken: cancellationToken);
        return alert;
    }

    public async Task<RescueMission> InsertMissionAsync(RescueMission mission, CancellationToken cancellationToken = default)
    {
        mission.Id = await NextIdAsync(RescueMissionsCollectionName, cancellationToken);
        await RescueMissions.InsertOneAsync(mission, cancellationToken: cancellationToken);
        return mission;
    }

    public async Task<MissionAssignment> InsertAssignmentAsync(MissionAssignment assignment, CancellationToken cancellationToken = default)
    {
        assignment.Id = await NextIdAsync(MissionAssignmentsCollectionName, cancellationToken);
        await MissionAssignments.InsertOneAsync(assignment, cancellationToken: cancellationToken);
        return assignment;
    }

    public async Task<Resource> InsertResourceAsync(Resource resource, CancellationToken cancellationToken = default)
    {
        resource.Id = await NextIdAsync(ResourcesCollectionName, cancellationToken);
        await Resources.InsertOneAsync(resource, cancellationToken: cancellationToken);
        return resource;
    }

    public async Task<AgencyLocation> InsertLocationAsync(AgencyLocation location, CancellationToken cancellationToken = default)
    {
        location.Id = await NextIdAsync(AgencyLocationsCollectionName, cancellationToken);
        await AgencyLocations.InsertOneAsync(location, cancellationToken: cancellationToken);
        return location;
    }

    public async Task AttachAgencyLocationsAsync(IList<Agency> agencies, CancellationToken cancellationToken = default)
    {
        if (agencies.Count == 0) return;

        var agencyIds = agencies.Select(x => x.Id).Distinct().ToList();
        var locations = await AgencyLocations
            .Find(x => agencyIds.Contains(x.AgencyId))
            .ToListAsync(cancellationToken);

        var byAgency = locations.GroupBy(x => x.AgencyId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.UpdatedAt).ToList());

        foreach (var agency in agencies)
        {
            agency.Locations = byAgency.TryGetValue(agency.Id, out var list)
                ? list
                : new List<AgencyLocation>();
        }
    }

    public async Task<Agency?> GetAgencyWithDetailsAsync(int id, CancellationToken cancellationToken = default)
    {
        var agency = await Agencies.Find(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (agency is null) return null;

        var locations = await AgencyLocations
            .Find(x => x.AgencyId == id)
            .SortByDescending(x => x.UpdatedAt)
            .ToListAsync(cancellationToken);

        var resources = await Resources
            .Find(x => x.AgencyId == id)
            .ToListAsync(cancellationToken);

        if (resources.Count > 0)
        {
            var categoryIds = resources.Select(x => x.ResourceCategoryId).Distinct().ToList();
            var categories = await ResourceCategories
                .Find(x => categoryIds.Contains(x.Id))
                .ToListAsync(cancellationToken);
            var categoryMap = categories.ToDictionary(x => x.Id);

            foreach (var resource in resources)
            {
                if (categoryMap.TryGetValue(resource.ResourceCategoryId, out var category))
                    resource.Category = category;
            }
        }

        agency.Locations = locations;
        agency.Resources = resources;
        return agency;
    }

    public async Task<List<Resource>> GetResourcesWithRelationsAsync(CancellationToken cancellationToken = default)
    {
        var resources = await Resources.Find(FilterDefinition<Resource>.Empty).ToListAsync(cancellationToken);
        if (resources.Count == 0) return resources;

        var agencyIds = resources.Select(x => x.AgencyId).Distinct().ToList();
        var categoryIds = resources.Select(x => x.ResourceCategoryId).Distinct().ToList();

        var agencies = await Agencies.Find(x => agencyIds.Contains(x.Id)).ToListAsync(cancellationToken);
        var categories = await ResourceCategories.Find(x => categoryIds.Contains(x.Id)).ToListAsync(cancellationToken);

        var agencyMap = agencies.ToDictionary(x => x.Id);
        var categoryMap = categories.ToDictionary(x => x.Id);

        foreach (var resource in resources)
        {
            if (agencyMap.TryGetValue(resource.AgencyId, out var agency))
                resource.Agency = agency;
            if (categoryMap.TryGetValue(resource.ResourceCategoryId, out var category))
                resource.Category = category;
        }

        return resources;
    }

    public async Task<List<RescueMission>> GetMissionsWithAssignmentsAsync(CancellationToken cancellationToken = default)
    {
        var missions = await RescueMissions
            .Find(FilterDefinition<RescueMission>.Empty)
            .SortByDescending(x => x.AssignmentDate)
            .ToListAsync(cancellationToken);

        await AttachMissionAssignmentsAsync(missions, cancellationToken);
        return missions;
    }

    public async Task<RescueMission?> GetMissionWithAssignmentsAsync(int id, CancellationToken cancellationToken = default)
    {
        var mission = await RescueMissions.Find(x => x.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (mission is null) return null;

        await AttachMissionAssignmentsAsync(new List<RescueMission> { mission }, cancellationToken);
        return mission;
    }

    private async Task AttachMissionAssignmentsAsync(IList<RescueMission> missions, CancellationToken cancellationToken)
    {
        if (missions.Count == 0) return;

        var missionIds = missions.Select(x => x.Id).Distinct().ToList();
        var assignments = await MissionAssignments
            .Find(x => missionIds.Contains(x.RescueMissionId))
            .ToListAsync(cancellationToken);

        if (assignments.Count > 0)
        {
            var agencyIds = assignments.Select(x => x.AgencyId).Distinct().ToList();
            var agencies = await Agencies.Find(x => agencyIds.Contains(x.Id)).ToListAsync(cancellationToken);
            var agencyMap = agencies.ToDictionary(x => x.Id);

            foreach (var assignment in assignments)
            {
                if (agencyMap.TryGetValue(assignment.AgencyId, out var agency))
                    assignment.Agency = agency;
            }
        }

        var assignmentsByMission = assignments
            .GroupBy(x => x.RescueMissionId)
            .ToDictionary(g => g.Key, g => (ICollection<MissionAssignment>)g.ToList());

        foreach (var mission in missions)
        {
            mission.Assignments = assignmentsByMission.TryGetValue(mission.Id, out var list)
                ? list
                : new List<MissionAssignment>();
        }
    }

    private async Task EnsureIndexesAsync(CancellationToken cancellationToken)
    {
        await EnsureIndexAsync<Agency>(Agencies, new BsonDocument("RegistrationNumber", 1), unique: true,
            "UX_Agencies_RegistrationNumber", cancellationToken);
        await EnsureIndexAsync<Agency>(Agencies, new BsonDocument("RegisteredAtUtc", -1), unique: false,
            "IX_Agencies_RegisteredAtUtc", cancellationToken);
        await EnsureIndexAsync<DisasterAlert>(DisasterAlerts, new BsonDocument("DateTime", -1), unique: false,
            "IX_DisasterAlerts_DateTime", cancellationToken);
        await EnsureIndexAsync<RescueMission>(RescueMissions, new BsonDocument("AssignmentDate", -1), unique: false,
            "IX_RescueMissions_AssignmentDate", cancellationToken);
        await EnsureIndexAsync<RescueMission>(RescueMissions, new BsonDocument("StartedAtUtc", 1), unique: false,
            "IX_RescueMissions_StartedAtUtc", cancellationToken);
        await EnsureIndexAsync<RescueMission>(RescueMissions, new BsonDocument("CompletedAtUtc", 1), unique: false,
            "IX_RescueMissions_CompletedAtUtc", cancellationToken);
        await EnsureIndexAsync<Resource>(Resources, new BsonDocument("AgencyId", 1), unique: false,
            "IX_Resources_AgencyId", cancellationToken);
        await EnsureIndexAsync<Resource>(Resources, new BsonDocument("ResourceCategoryId", 1), unique: false,
            "IX_Resources_ResourceCategoryId", cancellationToken);
        await EnsureIndexAsync<AgencyLocation>(AgencyLocations, new BsonDocument("AgencyId", 1), unique: false,
            "IX_AgencyLocations_AgencyId", cancellationToken);
        await EnsureIndexAsync<MissionAssignment>(MissionAssignments, new BsonDocument("RescueMissionId", 1), unique: false,
            "IX_MissionAssignments_RescueMissionId", cancellationToken);
        await EnsureIndexAsync<MissionAssignment>(MissionAssignments, new BsonDocument("AgencyId", 1), unique: false,
            "IX_MissionAssignments_AgencyId", cancellationToken);
        await EnsureIndexAsync<RescueTeam>(RescueTeams, new BsonDocument("AgencyId", 1), unique: false,
            "IX_RescueTeams_AgencyId", cancellationToken);
        await EnsureIndexAsync<MissionReport>(MissionReports, new BsonDocument("RescueMissionId", 1), unique: false,
            "IX_MissionReports_RescueMissionId", cancellationToken);
        await EnsureIndexAsync<EmailOtpChallenge>(EmailOtpChallenges,
            new BsonDocument { { "UserId", 1 }, { "CreatedAtUtc", -1 } }, unique: false,
            "IX_EmailOtpChallenges_UserId_CreatedAtUtc", cancellationToken);
        await EnsureIndexAsync<EmailOtpChallenge>(EmailOtpChallenges, new BsonDocument("ExpiresAtUtc", 1), unique: false,
            "IX_EmailOtpChallenges_ExpiresAtUtc", cancellationToken);
    }

    private static async Task EnsureIndexAsync<T>(
        IMongoCollection<T> collection,
        BsonDocument keys,
        bool unique,
        string name,
        CancellationToken cancellationToken)
    {
        using var cursor = await collection.Indexes.ListAsync(cancellationToken);
        var existingIndexes = await cursor.ToListAsync(cancellationToken);
        foreach (var existing in existingIndexes)
        {
            if (!existing.TryGetValue("key", out var keyValue) || !keyValue.AsBsonDocument.Equals(keys))
                continue;

            var isUnique = existing.TryGetValue("unique", out var uniqueValue) && uniqueValue.ToBoolean();
            if (!unique || isUnique)
                return;

            await collection.Indexes.DropOneAsync(existing["name"].AsString, cancellationToken);
            break;
        }

        await collection.Indexes.CreateOneAsync(
            new CreateIndexModel<T>(
                new BsonDocumentIndexKeysDefinition<T>(keys),
                new CreateIndexOptions { Unique = unique, Name = name }),
            cancellationToken: cancellationToken);
    }

    private async Task EnsureCountersSyncedAsync(CancellationToken cancellationToken)
    {
        var intCollections = new[]
        {
            AgenciesCollectionName,
            ResourceCategoriesCollectionName,
            ResourcesCollectionName,
            DisasterAlertsCollectionName,
            RescueMissionsCollectionName,
            MissionAssignmentsCollectionName,
            RescueTeamsCollectionName,
            AgencyLocationsCollectionName,
            NotificationsCollectionName,
            MissionReportsCollectionName
        };

        foreach (var name in intCollections)
        {
            var rawCollection = _database.GetCollection<BsonDocument>(name);
            var maxDoc = await rawCollection
                .Find(Builders<BsonDocument>.Filter.Type("_id", BsonType.Int32))
                .Sort(Builders<BsonDocument>.Sort.Descending("_id"))
                .Project(Builders<BsonDocument>.Projection.Include("_id"))
                .FirstOrDefaultAsync(cancellationToken);

            var maxId = maxDoc is not null && maxDoc.TryGetValue("_id", out var idVal) && idVal.IsInt32
                ? idVal.AsInt32
                : 0;

            await _counters.UpdateOneAsync(
                Builders<MongoSequenceCounter>.Filter.Eq(x => x.Id, name),
                Builders<MongoSequenceCounter>.Update.Max(x => x.Seq, maxId),
                new UpdateOptions { IsUpsert = true },
                cancellationToken);
        }
    }

    private async Task SeedResourceCategoriesAsync(CancellationToken cancellationToken)
    {
        var any = await ResourceCategories.Find(FilterDefinition<ResourceCategory>.Empty).AnyAsync(cancellationToken);
        if (any) return;

        var defaultNames = new[]
        {
            "Ambulances",
            "Rescue Vehicles",
            "Boats",
            "Medical Kits",
            "Food Supplies",
            "Drinking Water",
            "Rescue Equipment",
            "Medical Personnel",
            "Volunteers"
        };

        foreach (var name in defaultNames)
        {
            var category = new ResourceCategory
            {
                Id = await NextIdAsync(ResourceCategoriesCollectionName, cancellationToken),
                Name = name
            };
            await ResourceCategories.InsertOneAsync(category, cancellationToken: cancellationToken);
        }
    }

    private static void EnsureClassMapsRegistered()
    {
        lock (ClassMapLock)
        {
            if (_classMapsRegistered) return;

            RegisterEntity<Agency>(cm =>
            {
                cm.UnmapProperty(x => x.Resources);
                cm.UnmapProperty(x => x.Locations);
            });

            RegisterEntity<DisasterAlert>();

            RegisterEntity<ResourceCategory>(cm =>
            {
                cm.UnmapProperty(x => x.Resources);
            });

            RegisterEntity<Resource>(cm =>
            {
                cm.UnmapProperty(x => x.Agency);
                cm.UnmapProperty(x => x.Category);
            });

            RegisterEntity<AgencyLocation>(cm =>
            {
                cm.UnmapProperty(x => x.Agency);
            });

            RegisterEntity<RescueMission>(cm =>
            {
                cm.UnmapProperty(x => x.DisasterAlert);
                cm.UnmapProperty(x => x.Assignments);
                cm.UnmapProperty(x => x.Reports);
            });

            RegisterEntity<MissionAssignment>(cm =>
            {
                cm.UnmapProperty(x => x.RescueMission);
                cm.UnmapProperty(x => x.Agency);
                cm.UnmapProperty(x => x.RescueTeam);
            });

            RegisterEntity<RescueTeam>(cm =>
            {
                cm.UnmapProperty(x => x.Agency);
            });

            RegisterEntity<Notification>();

            RegisterEntity<MissionReport>(cm =>
            {
                cm.UnmapProperty(x => x.RescueMission);
            });

            if (!BsonClassMap.IsClassMapRegistered(typeof(EmailOtpChallenge)))
            {
                BsonClassMap.RegisterClassMap<EmailOtpChallenge>(cm =>
                {
                    cm.AutoMap();
                    cm.SetIgnoreExtraElements(true);
                    cm.MapIdMember(x => x.Id)
                        .SetSerializer(new GuidSerializer(GuidRepresentation.Standard));
                    cm.UnmapProperty(x => x.RowVersion);
                });
            }

            _classMapsRegistered = true;
        }
    }

    private static void RegisterEntity<T>(Action<BsonClassMap<T>>? configure = null)
    {
        if (BsonClassMap.IsClassMapRegistered(typeof(T))) return;

        BsonClassMap.RegisterClassMap<T>(cm =>
        {
            cm.AutoMap();
            cm.SetIgnoreExtraElements(true);
            configure?.Invoke(cm);
        });
    }

    private sealed class MongoSequenceCounter
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("seq")]
        public int Seq { get; set; }
    }
}
