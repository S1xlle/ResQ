namespace ResQ.Application.DTOs.Maps;

// GET /api/incidents/map?priorityId=&statusId=&categoryId=
public class MapQuery
{
    public int? PriorityId { get; set; }
    public int? StatusId { get; set; }
    public int? CategoryId { get; set; }
}

public record MapIncident(int Id, string ReferenceNumber, string Title, int CategoryId, string CategoryName,
    string? Priority, string Status, decimal Latitude, decimal Longitude, string? Address, DateTime CreatedAt);

public record GeocodeResult(string DisplayName, decimal Latitude, decimal Longitude);

// GET /api/ai/duplicates/{incidentId}
public record DuplicateCandidate(int IncidentId, string ReferenceNumber, string Title, string Status,
    int DistanceMeters, double HoursApart, double TextSimilarity, double Score, bool PossibleDuplicate);
