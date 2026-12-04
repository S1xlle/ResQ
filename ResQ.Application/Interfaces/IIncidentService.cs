using ResQ.Application.Common;
using ResQ.Application.DTOs.Incidents;
using ResQ.Application.DTOs.Maps;

namespace ResQ.Application.Interfaces;

// The job list: everything we can do with incidents. (IncidentService does the real work.)
public interface IIncidentService
{
    Task<ServiceResult<PagedResult<IncidentResponse>>> SearchAsync(IncidentQuery query);
    Task<ServiceResult<IncidentResponse>> GetByIdAsync(int id, string userId, bool isStaff);
    Task<IList<IncidentResponse>> GetMyReportsAsync(string userId);
    Task<ServiceResult<IncidentResponse>> CreateAsync(CreateIncidentRequest request, string userId);
    Task<ServiceResult<IncidentResponse>> UpdateAsync(int id, UpdateIncidentRequest request, string userId);
    Task<ServiceResult<IncidentResponse>> UpdateStatusAsync(int id, UpdateIncidentStatusRequest request, string adminId);
    Task<ServiceResult<bool>> DeleteAsync(int id, string userId, bool isAdmin);
    Task<ServiceResult<IncidentImageResponse>> AddImageAsync(int id, string userId, bool isAdmin, Stream content, string fileName, long length);
    Task<ServiceResult<IList<IncidentImageResponse>>> GetImagesAsync(int id, string userId, bool isStaff);
    Task<IList<MapIncident>> GetMapAsync(MapQuery query, string userId, bool isStaff);
    Task<ServiceResult<IList<DuplicateCandidate>>> FindDuplicatesAsync(int incidentId);
    Task<ServiceResult<IList<IncidentHistoryItem>>> GetHistoryAsync(int id, string userId, bool isStaff);
}
