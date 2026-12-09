namespace AsyncSpark.Weather.Interfaces;

/// <summary>Retrieves current conditions and forecasts from a weather provider.</summary>
public interface IWeatherService
{
    /// <summary>Retrieves current conditions for a location.</summary>
    /// <param name="location">Provider-supported city or location query.</param>
    /// <param name="cancellationToken">Cancels the underlying provider request.</param>
    /// <returns>Current conditions or a provider failure result.</returns>
    Task<CurrentWeather> GetCurrentWeatherAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>Retrieves forecast conditions for a location.</summary>
    /// <param name="location">Provider-supported city or location query.</param>
    /// <param name="cancellationToken">Cancels the underlying provider request.</param>
    /// <returns>Forecast conditions or a provider failure result.</returns>
    Task<LocationForecast> GetForecastAsync(string location, CancellationToken cancellationToken = default);
}
