namespace AsyncSpark.Web.Models;

/// <summary>
/// The only sites the public bulk demo may call. Requests carry a site name, never a URL, so a
/// visitor cannot point the server at another host.
/// </summary>
public static class BulkCallTargets
{
    /// <summary>Most calls the demo will have in flight at once.</summary>
    public const int MaxThreads = 20;

    /// <summary>Most calls one batch may make.</summary>
    public const int MaxIterations = 100;

    /// <summary>Approved site names, in display order.</summary>
    public static IReadOnlyList<string> Sites { get; } =
        ["makeboldspark.com", "markhazleton.com", "ui.makeboldspark.com"];

    /// <summary>The site used when the visitor has not chosen one.</summary>
    public static string DefaultSite => Sites[0];

    /// <summary>Finds the fixed HTTPS address for an approved site.</summary>
    /// <param name="site">The submitted site name.</param>
    /// <param name="url">The address to call, or an empty string when the site is not approved.</param>
    /// <returns><see langword="true"/> only for an exact match with an approved site.</returns>
    public static bool TryGetUrl(string? site, out string url)
    {
        // Build the address from our own list, not from the submitted text.
        var approved = Sites.FirstOrDefault(s => string.Equals(s, site, StringComparison.Ordinal));
        url = approved is null ? string.Empty : $"https://{approved}/";
        return approved is not null;
    }
}
