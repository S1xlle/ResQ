using ResQ.Application.Common;
using ResQ.Application.DTOs.Community;

namespace ResQ.Application.Interfaces;

// Community features: the live city pulse, "Me too" confirmations and the risk forecast.
public interface ICommunityService
{
    Task<PulseResponse> GetPulseAsync();
    Task<IList<NearbyIncident>> GetNearbyAsync(decimal latitude, decimal longitude, string userId);
    Task<ServiceResult<ConfirmResult>> ConfirmAsync(int incidentId, string userId);
    Task<RiskForecast> GetRiskForecastAsync();
}
