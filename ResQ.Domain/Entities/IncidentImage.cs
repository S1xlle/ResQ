namespace ResQ.Domain.Entities;

// IncidentImages table – photos of an incident (one incident -> many images).
public class IncidentImage
{
    // PK.
    public int ImageId { get; set; }

    // FK -> Incidents.
    public int IncidentId { get; set; }
    public Incident? Incident { get; set; }

    // Where the photo file is saved, e.g. "uploads/incidents/abc.jpg".
    public string FilePath { get; set; } = "";

    // When it was uploaded.
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
