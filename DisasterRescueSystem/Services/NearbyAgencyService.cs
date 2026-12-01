using DisasterRescueSystem.Models;
using MongoDB.Driver;

namespace DisasterRescueSystem.Services;

public record NearbyAgency(
    int AgencyId,
    string Name,
    string Category,
    string Address,
    string District,
    string State,
    double Latitude,
    double Longitude,
    double DistanceKm,
    string Status,
    int AvailableTeams,
    int AvailableResources,
    string Contact);

public interface INearbyAgencyService
{
    Task<IReadOnlyList<NearbyAgency>> FindNearbyAsync(double latitude, double longitude, double radiusKm);
}

public class NearbyAgencyService : INearbyAgencyService
{
    private readonly MongoOperationalStore _mongo;
    public NearbyAgencyService(MongoOperationalStore mongo) => _mongo = mongo;

    public async Task<IReadOnlyList<NearbyAgency>> FindNearbyAsync(double latitude, double longitude, double radiusKm)
    {
        if (!IsValidCoordinates(latitude, longitude) || !double.IsFinite(radiusKm) || radiusKm < 0)
            return Array.Empty<NearbyAgency>();

        var agencies = await _mongo.Agencies.Find(x => x.Status == AgencyStatus.Approved).ToListAsync();
        await _mongo.AttachAgencyLocationsAsync(agencies);
        var agencyIds = agencies.Select(x => x.Id).ToList();
        var resources = await _mongo.Resources.Find(x => agencyIds.Contains(x.AgencyId)).ToListAsync();
        var resourcesByAgency = resources.GroupBy(x => x.AgencyId)
            .ToDictionary(group => group.Key, group => (ICollection<Resource>)group.ToList());
        foreach (var agency in agencies)
            agency.Resources = resourcesByAgency.TryGetValue(agency.Id, out var agencyResources)
                ? agencyResources
                : new List<Resource>();

        return agencies.Select(a =>
        {
            var location = a.Locations
                .Where(x => IsValidCoordinates(x.Latitude, x.Longitude))
                .OrderByDescending(x => x.UpdatedAt)
                .FirstOrDefault();
            var lat = location?.Latitude ?? a.Latitude;
            var lng = location?.Longitude ?? a.Longitude;
            var distance = Haversine(latitude, longitude, lat, lng);
            return (Agency: a, Latitude: lat, Longitude: lng, Distance: distance);
        })
        .Where(x => IsValidCoordinates(x.Latitude, x.Longitude) && x.Distance <= radiusKm)
        .Select(x => new NearbyAgency(x.Agency.Id, x.Agency.Name, x.Agency.Category, x.Agency.Address,
                x.Agency.District, x.Agency.State, x.Latitude, x.Longitude, x.Distance,
                x.Agency.IsOperational ? "Operational" : "Unavailable",
                x.Agency.Resources.Sum(resource => resource.AvailableQuantity > 0 ? 1 : 0),
                x.Agency.Resources.Sum(resource => resource.AvailableQuantity), x.Agency.ContactNumber))
          .OrderByDescending(x => x.AvailableResources)
          .ThenBy(x => x.DistanceKm).ToList();
    }

    private static bool IsValidCoordinates(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude) &&
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
        (latitude != 0 || longitude != 0);

    private static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371;
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);
        lat1 = DegreesToRadians(lat1);
        lat2 = DegreesToRadians(lat2);
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2) * Math.Cos(lat1) * Math.Cos(lat2);
        h = Math.Clamp(h, 0, 1);
        return 2 * earthRadiusKm * Math.Atan2(Math.Sqrt(h), Math.Sqrt(1 - h));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;
}
