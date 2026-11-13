namespace TravelApp.Application.Common.Interfaces;

/// <summary>Public URLs of the web app (links in emails, OAuth redirect URIs).</summary>
public sealed class AppLinksOptions
{
    public const string SectionName = "App";

    /// <summary>Origin of the Next.js frontend, e.g. http://localhost:3000.</summary>
    public Uri FrontendUrl { get; init; } = new("http://localhost:3000");

    public string Frontend(string path) => new Uri(FrontendUrl, path).ToString();
}
