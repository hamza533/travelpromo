namespace TravelApp.Application.Common.Exceptions;

// Mapped to ProblemDetails status codes by the API's global exception handler.

/// <summary>
/// 404 — also used for resources owned by another agency, so their existence isn't leaked. The
/// message names the thing in plain words (never a type name or id); <see cref="Resource"/> and
/// <see cref="Key"/> stay available for logs.
/// </summary>
public sealed class NotFoundException(string resource, object key) : Exception(Describe(resource))
{
    public string Resource => resource;
    public object Key => key;

    private static string Describe(string resource) => resource switch
    {
        "Tour" => "We couldn't find that tour. It may have been deleted.",
        "Campaign" => "We couldn't find that campaign. It may have been deleted.",
        "Post" => "We couldn't find that post. It may have been deleted.",
        "Publication" => "We couldn't find that scheduled post. It may have been cancelled or deleted.",
        "MediaAsset" or "MediaFile" => "We couldn't find that photo or video. It may have been deleted.",
        "MetaAccount" => "We couldn't find that Facebook Page connection. It may have been disconnected.",
        "MetaConnectSession" => "This Facebook connection request has expired. Start again with Continue with Facebook.",
        "PaidAd" => "We couldn't find that ad.",
        "MusicTrack" => "We couldn't find that music track. It may have been deleted.",
        "Folder" => "We couldn't find that folder. It may have been deleted.",
        "SamplePost" => "We couldn't find that sample post. It may have been removed.",
        "Invitation" => "This invitation link isn't valid any more. Ask your team owner for a new one.",
        "User" => "We couldn't find that team member.",
        "Agency" or "BrandKit" => "We couldn't find your agency's settings. Please sign in again.",
        _ => "We couldn't find what you were looking for. It may have been deleted.",
    };
}

/// <summary>401</summary>
public sealed class UnauthorizedException(string message) : Exception(message);

/// <summary>409</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>403 — signed in, but not allowed to do this.</summary>
public sealed class ForbiddenException(string message) : Exception(message);

/// <summary>409 — the agency is out of storage; carries the numbers so the UI can show them.</summary>
public sealed class StorageQuotaExceededException(long usedBytes, long quotaBytes, long requestedBytes)
    : Exception(BuildMessage(usedBytes, quotaBytes, requestedBytes))
{
    public long UsedBytes => usedBytes;
    public long QuotaBytes => quotaBytes;
    public long RequestedBytes => requestedBytes;

    private static string BuildMessage(long used, long quota, long requested)
    {
        var free = Math.Max(0, quota - used);
        return free == 0
            ? $"Storage is full ({Format(used)} of {Format(quota)} used). Delete posts you no longer need to free space."
            : $"Not enough storage: this needs about {Format(requested)}, but only {Format(free)} of your {Format(quota)} is free. "
              + "Delete posts you no longer need to free space.";
    }

    private static string Format(long bytes) => bytes switch
    {
        >= 1024L * 1024 * 1024 => $"{bytes / (1024d * 1024 * 1024):0.#} GB",
        >= 1024L * 1024 => $"{bytes / (1024d * 1024):0.#} MB",
        _ => $"{Math.Max(1, bytes / 1024)} KB",
    };
}

/// <summary>502 — a downstream service (n8n) failed or was unreachable.</summary>
public sealed class UpstreamServiceException(string message, Exception? innerException = null) : Exception(message, innerException);
