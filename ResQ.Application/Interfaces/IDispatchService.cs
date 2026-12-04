using ResQ.Application.Common;
using ResQ.Application.DTOs.Teams;

namespace ResQ.Application.Interfaces;

// "Uber for emergencies": nearest team, live team location and tracking.
public interface IDispatchService
{
    Task<ServiceResult<IList<NearestTeamResponse>>> GetNearestTeamsAsync(int incidentId);
    Task<ServiceResult<IList<int>>> UpdateMyLocationAsync(string userId, decimal latitude, decimal longitude); // returns the team ids
    Task<ServiceResult<TrackingResponse>> GetTrackingAsync(int incidentId, string userId, bool isStaff);
}
