using System.Net;

namespace HeatingOilTracker.Core.Models;

/// <summary>Why a request to the EIA API failed.</summary>
public enum EiaFailure
{
    /// <summary>No API key has been configured; no request was sent.</summary>
    ApiKeyMissing,
    /// <summary>EIA answered that the API key is invalid, disabled or otherwise not accepted.</summary>
    ApiKeyRejected,
    /// <summary>EIA's rate limit was exceeded.</summary>
    RateLimited,
    /// <summary>403 without an EIA API error: a firewall refused the request before the key mattered.</summary>
    Blocked,
    /// <summary>No response was received (DNS, connection or timeout).</summary>
    Network,
    /// <summary>Any other unsuccessful HTTP status.</summary>
    HttpError
}

/// <summary>
/// An EIA API failure with its cause. Never include the request URL: it contains the API key.
/// </summary>
public class EiaApiException(EiaFailure failure, HttpStatusCode? statusCode = null, Exception? innerException = null)
    : Exception($"EIA request failed: {failure}{(statusCode is { } s ? $" (HTTP {(int)s})" : "")}", innerException)
{
    public EiaFailure Failure { get; } = failure;
    public HttpStatusCode? StatusCode { get; } = statusCode;
}
