using Microsoft.EntityFrameworkCore;
using ResQ.Application.Common;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.Interfaces;
using ResQ.Domain.Entities;
using ResQ.Infrastructure.Data;

namespace ResQ.Infrastructure.Services;

// The "kitchen" for incidents: takes the form (DTO), applies the rules, and saves to the database.
// Every method is async: it does not stand and wait while the database works.
public class IncidentService : IIncidentService
{
    private const int StatusNew = 1;
    private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB
    private readonly ResQDbContext _db;
    private readonly IFileStorage _files;
    private readonly IAuditService _audit;

    public IncidentService(ResQDbContext db, IFileStorage files, IAuditService audit)
    {
        _db = db;
        _files = files;
        _audit = audit;
    }

    // Incidents with their names (category, priority, status, reporter) loaded.
    private IQueryable<Incident> Incidents => _db.Incidents
        .Include(i => i.Category).Include(i => i.Priority).Include(i => i.Status).Include(i => i.ReportedByUser);

    // Search + filters + pages. Each filter is used only if it has a value.
    public async Task<ServiceResult<PagedResult<IncidentResponse>>> SearchAsync(IncidentQuery q)
    {
        if (q.From is not null && q.To is not null && q.From > q.To)
            return ServiceResult<PagedResult<IncidentResponse>>.BadRequest("'from' must be before 'to'.");

        var query = Incidents;

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var word = q.Search.Trim();
            query = query.Where(i => i.Title.Contains(word) || i.Description.Contains(word)
                                  || i.ReferenceNumber.Contains(word) || (i.Address != null && i.Address.Contains(word)));
        }
        if (q.CategoryId is not null) query = query.Where(i => i.CategoryId == q.CategoryId);
        if (q.PriorityId is not null) query = query.Where(i => i.PriorityId == q.PriorityId);
        if (q.StatusId is not null) query = query.Where(i => i.StatusId == q.StatusId);
        if (q.StatusIds.Count > 0) query = query.Where(i => q.StatusIds.Contains(i.StatusId));
        if (q.Overdue == true)
        {
            var now = DateTime.UtcNow;
            query = query.Where(i => i.Priority != null && i.RespondedAt == null && i.StatusId <= 5 && i.StatusId != 4
                                  && i.CreatedAt.AddMinutes(i.Priority.ResponseMinutes) < now);
        }
        if (q.PriorityIds.Count > 0) query = query.Where(i => i.PriorityId != null && q.PriorityIds.Contains(i.PriorityId.Value));
        if (q.From is not null) query = query.Where(i => i.CreatedAt >= q.From.Value.Date);
        if (q.To is not null) query = query.Where(i => i.CreatedAt < q.To.Value.Date.AddDays(1)); // include the whole "to" day

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(i => i.CreatedAt)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize) // page 2, size 10 -> skip 10, take 10
            .ToListAsync();

        return ServiceResult<PagedResult<IncidentResponse>>.Ok(
            new PagedResult<IncidentResponse>(items.Select(ToResponse).ToList(), q.Page, q.PageSize, total));
    }

    public async Task<ServiceResult<IncidentResponse>> GetByIdAsync(int id, string userId, bool isStaff)
    {
        var incident = await Incidents.FirstOrDefaultAsync(i => i.IncidentId == id);
        if (incident is null) return ServiceResult<IncidentResponse>.NotFound();
        if (!isStaff && incident.ReportedByUserId != userId)
            return ServiceResult<IncidentResponse>.Forbidden("You can only view your own incidents.");
        return ServiceResult<IncidentResponse>.Ok(ToResponse(incident));
    }

    public async Task<IList<IncidentResponse>> GetMyReportsAsync(string userId) =>
        (await Incidents.Where(i => i.ReportedByUserId == userId).OrderByDescending(i => i.CreatedAt).ToListAsync())
            .Select(ToResponse).ToList();

    public async Task<ServiceResult<IncidentResponse>> CreateAsync(CreateIncidentRequest request, string userId)
    {
        if (!await _db.Categories.AnyAsync(c => c.CategoryId == request.CategoryId && c.IsActive))
            return ServiceResult<IncidentResponse>.BadRequest("Unknown category.");

        var incident = new Incident
        {
            ReferenceNumber = await NewReferenceNumberAsync(),
            Title = request.Title,
            Description = request.Description,
            CategoryId = request.CategoryId,
            StatusId = StatusNew, // every new report starts as "New"
            ReportedByUserId = userId,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Address = request.Address
        };
        // First line in the history.
        incident.Updates.Add(new IncidentUpdate { UpdatedByUserId = userId, Status = "New", Description = "Incident reported." });

        _db.Incidents.Add(incident);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "Reported incident " + incident.ReferenceNumber, "Incident", incident.IncidentId.ToString());
        return ServiceResult<IncidentResponse>.Ok(ToResponse(await Incidents.FirstAsync(i => i.IncidentId == incident.IncidentId)));
    }

    public async Task<ServiceResult<IncidentResponse>> UpdateAsync(int id, UpdateIncidentRequest request, string userId)
    {
        var incident = await _db.Incidents.FindAsync(id);
        if (incident is null) return ServiceResult<IncidentResponse>.NotFound();

        // Rule: a citizen edits only their own incident, and only while it is New.
        if (incident.ReportedByUserId != userId)
            return ServiceResult<IncidentResponse>.Forbidden("You can only edit your own incidents.");
        if (incident.StatusId != StatusNew)
            return ServiceResult<IncidentResponse>.BadRequest("You can only edit an incident while its status is New.");
        if (!await _db.Categories.AnyAsync(c => c.CategoryId == request.CategoryId && c.IsActive))
            return ServiceResult<IncidentResponse>.BadRequest("Unknown category.");

        incident.Title = request.Title;
        incident.Description = request.Description;
        incident.CategoryId = request.CategoryId;
        incident.Latitude = request.Latitude;
        incident.Longitude = request.Longitude;
        incident.Address = request.Address;
        incident.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "Edited incident", "Incident", id.ToString());

        return ServiceResult<IncidentResponse>.Ok(ToResponse(await Incidents.FirstAsync(i => i.IncidentId == id)));
    }

    public async Task<ServiceResult<IncidentResponse>> UpdateStatusAsync(int id, UpdateIncidentStatusRequest request, string adminId)
    {
        var incident = await _db.Incidents.Include(i => i.Status).FirstOrDefaultAsync(i => i.IncidentId == id);
        if (incident is null) return ServiceResult<IncidentResponse>.NotFound();

        var newStatus = await _db.IncidentStatuses.FindAsync(request.StatusId);
        if (newStatus is null) return ServiceResult<IncidentResponse>.BadRequest("Unknown status.");

        var oldName = incident.Status!.StatusName;
        incident.StatusId = newStatus.StatusId;
        incident.UpdatedAt = DateTime.UtcNow;

        // Every status change is written in the history (IncidentUpdates).
        _db.IncidentUpdates.Add(new IncidentUpdate
        {
            IncidentId = id,
            UpdatedByUserId = adminId,
            Status = newStatus.StatusName,
            Description = string.IsNullOrWhiteSpace(request.Note)
                ? $"Status changed from {oldName} to {newStatus.StatusName}."
                : request.Note
        });
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, $"Status {oldName} -> {newStatus.StatusName}", "Incident", id.ToString());

        return ServiceResult<IncidentResponse>.Ok(ToResponse(await Incidents.FirstAsync(i => i.IncidentId == id)));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, string userId, bool isAdmin)
    {
        var incident = await _db.Incidents.FindAsync(id);
        if (incident is null) return ServiceResult<bool>.NotFound();

        // Rule: a citizen deletes only their own incident, and only while it is New. Admin can delete any.
        if (!isAdmin)
        {
            if (incident.ReportedByUserId != userId)
                return ServiceResult<bool>.Forbidden("You can only delete your own incidents.");
            if (incident.StatusId != StatusNew)
                return ServiceResult<bool>.BadRequest("You can only delete an incident while its status is New.");
        }

        var imagePaths = await _db.IncidentImages.Where(x => x.IncidentId == id).Select(x => x.FilePath).ToListAsync();

        _db.Incidents.Remove(incident); // its images rows are deleted too (cascade)
        await _db.SaveChangesAsync();

        foreach (var path in imagePaths) _files.Delete(path); // remove the photo files as well
        await _audit.LogAsync(userId, "Deleted incident", "Incident", id.ToString());
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<IList<IncidentHistoryItem>>> GetHistoryAsync(int id, string userId, bool isStaff)
    {
        var incident = await _db.Incidents.FindAsync(id);
        if (incident is null) return ServiceResult<IList<IncidentHistoryItem>>.NotFound();
        if (!isStaff && incident.ReportedByUserId != userId)
            return ServiceResult<IList<IncidentHistoryItem>>.Forbidden("You can only view your own incidents.");

        IList<IncidentHistoryItem> items = await _db.IncidentUpdates.Where(u => u.IncidentId == id).OrderBy(u => u.CreatedAt)
            .Select(u => new IncidentHistoryItem(u.Status, u.Description, u.UpdatedByUser!.FullName, u.CreatedAt))
            .ToListAsync();
        return ServiceResult<IList<IncidentHistoryItem>>.Ok(items);
    }

    // ---------- Map (Day 12) ----------

    // Incidents with coordinates for the map. Staff see all; a citizen sees only his own.
    public async Task<IList<ResQ.Application.DTOs.Maps.MapIncident>> GetMapAsync(ResQ.Application.DTOs.Maps.MapQuery q, string userId, bool isStaff)
    {
        var query = _db.Incidents.AsNoTracking();
        if (!isStaff) query = query.Where(i => i.ReportedByUserId == userId);
        if (q.PriorityId is not null) query = query.Where(i => i.PriorityId == q.PriorityId);
        if (q.StatusId is not null) query = query.Where(i => i.StatusId == q.StatusId);
        if (q.CategoryId is not null) query = query.Where(i => i.CategoryId == q.CategoryId);

        return await query.OrderByDescending(i => i.CreatedAt).Take(1000)
            .Select(i => new ResQ.Application.DTOs.Maps.MapIncident(i.IncidentId, i.ReferenceNumber, i.Title, i.CategoryId, i.Category!.CategoryName,
                i.Priority != null ? i.Priority.PriorityName : null, i.Status!.StatusName, i.Latitude, i.Longitude, i.Address, i.CreatedAt))
            .ToListAsync();
    }

    // ---------- Duplicate detection (Day 14) ----------

    // Same category, within 500 m (Haversine), within 48 hours, + how similar the words are -> score.
    // Only a hint for the admin – nothing is merged or deleted automatically.
    public async Task<ServiceResult<IList<ResQ.Application.DTOs.Maps.DuplicateCandidate>>> FindDuplicatesAsync(int incidentId)
    {
        var target = await _db.Incidents.AsNoTracking().FirstOrDefaultAsync(i => i.IncidentId == incidentId);
        if (target is null) return ServiceResult<IList<ResQ.Application.DTOs.Maps.DuplicateCandidate>>.NotFound("Incident not found.");

        var from = target.CreatedAt.AddHours(-48);
        var to = target.CreatedAt.AddHours(48);
        // Rough box first (about 0.01° ≈ 1.1 km) so the database returns only nearby incidents.
        var lat = target.Latitude; var lng = target.Longitude;
        var nearby = await _db.Incidents.AsNoTracking().Include(i => i.Status)
            .Where(i => i.IncidentId != incidentId && i.CategoryId == target.CategoryId
                     && i.CreatedAt >= from && i.CreatedAt <= to
                     && i.Latitude >= lat - 0.01m && i.Latitude <= lat + 0.01m
                     && i.Longitude >= lng - 0.01m && i.Longitude <= lng + 0.01m)
            .ToListAsync();

        var result = new List<ResQ.Application.DTOs.Maps.DuplicateCandidate>();
        foreach (var i in nearby)
        {
            var meters = GeoMath.DistanceMeters((double)lat, (double)lng, (double)i.Latitude, (double)i.Longitude);
            if (meters > 500) continue;

            var similarity = TextMatch.Similarity(target.Title + " " + target.Description, i.Title + " " + i.Description);
            var hours = Math.Abs((i.CreatedAt - target.CreatedAt).TotalHours);
            // Closer + more similar + nearer in time = higher score (0..1).
            var score = 0.4 * (1 - meters / 500) + 0.4 * similarity + 0.2 * (1 - hours / 48);
            result.Add(new ResQ.Application.DTOs.Maps.DuplicateCandidate(i.IncidentId, i.ReferenceNumber, i.Title, i.Status!.StatusName,
                (int)Math.Round(meters), Math.Round(hours, 1), Math.Round(similarity, 2), Math.Round(score, 2), score >= 0.5));
        }
        return ServiceResult<IList<ResQ.Application.DTOs.Maps.DuplicateCandidate>>.Ok(result.OrderByDescending(x => x.Score).ToList());
    }

    // ---------- Images ----------

    public async Task<ServiceResult<IncidentImageResponse>> AddImageAsync(int id, string userId, bool isAdmin, Stream content, string fileName, long length)
    {
        var incident = await _db.Incidents.FindAsync(id);
        if (incident is null) return ServiceResult<IncidentImageResponse>.NotFound();
        if (!isAdmin && incident.ReportedByUserId != userId)
            return ServiceResult<IncidentImageResponse>.Forbidden("You can only add images to your own incidents.");

        // Rule 1: not empty, max 5 MB.
        if (length == 0) return ServiceResult<IncidentImageResponse>.BadRequest("The file is empty.");
        if (length > MaxImageBytes) return ServiceResult<IncidentImageResponse>.BadRequest("The image is too big. Max size is 5 MB.");

        // Rule 2: only jpg / png / webp – check the name AND the real content (first bytes),
        // so a virus renamed to photo.jpg is still refused.
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            return ServiceResult<IncidentImageResponse>.BadRequest("Only jpg, png and webp images are allowed.");

        var header = new byte[12];
        var read = await content.ReadAsync(header);
        if (!IsRealImage(header, read))
            return ServiceResult<IncidentImageResponse>.BadRequest("The file is not a real jpg, png or webp image.");
        content.Position = 0;

        // Rule 3: a random GUID name – never the user's file name.
        var safeName = $"{Guid.NewGuid()}{(ext == ".jpeg" ? ".jpg" : ext)}";
        var path = await _files.SaveAsync(content, safeName, "incidents");

        var image = new IncidentImage { IncidentId = id, FilePath = path };
        _db.IncidentImages.Add(image);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "Uploaded image", "Incident", id.ToString());

        return ServiceResult<IncidentImageResponse>.Ok(new IncidentImageResponse(image.ImageId, image.FilePath, image.UploadedAt));
    }

    public async Task<ServiceResult<IList<IncidentImageResponse>>> GetImagesAsync(int id, string userId, bool isStaff)
    {
        var incident = await _db.Incidents.FindAsync(id);
        if (incident is null) return ServiceResult<IList<IncidentImageResponse>>.NotFound();
        if (!isStaff && incident.ReportedByUserId != userId)
            return ServiceResult<IList<IncidentImageResponse>>.Forbidden("You can only view your own incidents.");

        IList<IncidentImageResponse> images = await _db.IncidentImages.Where(x => x.IncidentId == id)
            .OrderBy(x => x.UploadedAt)
            .Select(x => new IncidentImageResponse(x.ImageId, x.FilePath, x.UploadedAt))
            .ToListAsync();
        return ServiceResult<IList<IncidentImageResponse>>.Ok(images);
    }

    // The first bytes of every real image file are fixed ("magic numbers").
    private static bool IsRealImage(byte[] b, int read)
    {
        if (read >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return true;                          // JPG
        if (read >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return true;           // PNG
        if (read >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
                       && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return true;             // WEBP
        return false;
    }

    // Unique reference number, e.g. RSQ-20261128-7K2Q (like an order number).
    private async Task<string> NewReferenceNumberAsync()
    {
        string reference;
        do reference = ReferenceNumber.New(DateTime.UtcNow);
        while (await _db.Incidents.AnyAsync(i => i.ReferenceNumber == reference));
        return reference;
    }

    private static IncidentResponse ToResponse(Incident i) => new(
        i.IncidentId, i.ReferenceNumber, i.Title, i.Description,
        i.CategoryId, i.Category?.CategoryName ?? "", i.Priority?.PriorityName,
        i.StatusId, i.Status?.StatusName ?? "",
        i.Latitude, i.Longitude, i.Address,
        i.ReportedByUser?.FullName ?? "", i.CreatedAt, i.UpdatedAt,
        i.Priority is null ? null : i.CreatedAt.AddMinutes(i.Priority.ResponseMinutes), i.RespondedAt, i.EscalationLevel, i.ConfirmCount);
}
