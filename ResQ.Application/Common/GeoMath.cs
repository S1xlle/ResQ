namespace ResQ.Application.Common;

public static class GeoMath
{
    // Distance between two points on Earth, in meters (Haversine).
    public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000; // Earth radius in meters
        static double ToRad(double d) => d * Math.PI / 180;
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    // Estimated driving time: roads are about 30% longer than a straight line, city speed about 40 km/h, +1 minute to leave.
    public static int EtaMinutes(double meters) => (int)Math.Ceiling(meters * 1.3 / 1000 / 40 * 60) + 1;
}
