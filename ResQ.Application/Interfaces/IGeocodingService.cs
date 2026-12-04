using ResQ.Application.DTOs.Maps;

namespace ResQ.Application.Interfaces;

// Address <-> coordinates (OpenStreetMap Nominatim).
public interface IGeocodingService
{
    Task<IList<GeocodeResult>> SearchAsync(string address);
    Task<string?> ReverseAsync(decimal latitude, decimal longitude);
}
