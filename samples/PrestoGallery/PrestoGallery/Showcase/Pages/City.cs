using System.Numerics;

namespace PrestoGallery.Showcase.Pages;

/// <summary>A city that orders fly between, at a position in degrees; <paramref name="Weight"/> is how often it buys or sells.</summary>
public sealed record City(string Name, double Latitude, double Longitude, double Weight, bool IsFulfillmentCenter = false)
{
    public static readonly IReadOnlyList<City> All =
    [
        new("New York", 40.71, -74.01, 9),
        new("Los Angeles", 34.05, -118.24, 7),
        new("Chicago", 41.88, -87.63, 5, IsFulfillmentCenter: true),
        new("Toronto", 43.65, -79.38, 5),
        new("Vancouver", 49.28, -123.12, 3),
        new("Miami", 25.76, -80.19, 3),
        new("Mexico City", 19.43, -99.13, 5),
        new("Bogotá", 4.71, -74.07, 3),
        new("Lima", -12.05, -77.04, 3),
        new("Santiago", -33.45, -70.67, 3),
        new("Buenos Aires", -34.60, -58.38, 4),
        new("São Paulo", -23.55, -46.63, 6, IsFulfillmentCenter: true),
        new("Recife", -8.05, -34.88, 2),
        new("London", 51.51, -0.13, 9),
        new("Paris", 48.86, 2.35, 6),
        new("Madrid", 40.42, -3.70, 4),
        new("Rotterdam", 51.92, 4.48, 4, IsFulfillmentCenter: true),
        new("Berlin", 52.52, 13.41, 5),
        new("Rome", 41.90, 12.50, 4),
        new("Stockholm", 59.33, 18.07, 3),
        new("Warsaw", 52.23, 21.01, 3),
        new("Athens", 37.98, 23.73, 2),
        new("Istanbul", 41.01, 28.98, 4),
        new("Cairo", 30.04, 31.24, 3),
        new("Casablanca", 33.57, -7.59, 2),
        new("Lagos", 6.52, 3.38, 4),
        new("Accra", 5.60, -0.19, 2),
        new("Nairobi", -1.29, 36.82, 3),
        new("Cape Town", -33.92, 18.42, 3),
        new("Dubai", 25.20, 55.27, 4, IsFulfillmentCenter: true),
        new("Mumbai", 19.08, 72.88, 6),
        new("Delhi", 28.61, 77.21, 5),
        new("Bangkok", 13.76, 100.50, 4),
        new("Singapore", 1.35, 103.82, 5, IsFulfillmentCenter: true),
        new("Jakarta", -6.21, 106.85, 5),
        new("Manila", 14.60, 120.98, 4),
        new("Seoul", 37.57, 126.98, 6),
        new("Tokyo", 35.68, 139.69, 9),
        new("Perth", -31.95, 115.86, 2),
        new("Sydney", -33.87, 151.21, 5),
        new("Auckland", -36.85, 174.76, 3),
    ];

    /// <summary>Where the city is on the unit sphere.</summary>
    internal Vector3 Point { get; } = GlobeGeometry.ToPoint(Latitude, Longitude);
}
