using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using Soenneker.Extensions.Configuration;
using Soenneker.Instantly.ClientUtil.Abstract;
using Soenneker.Instantly.Verification.Abstract;
using System.Threading.Tasks;
using System.Threading;
using Soenneker.Extensions.ValueTask;
using Soenneker.Instantly.OpenApiClient;
using Soenneker.Instantly.OpenApiClient.Api.V2.EmailVerification;
using Soenneker.Instantly.OpenApiClient.Models;

namespace Soenneker.Instantly.Verification;

/// <inheritdoc cref="IInstantlyVerificationUtil" />
public sealed class InstantlyVerificationUtil : IInstantlyVerificationUtil
{
    private static readonly Action<ILogger, string?, Exception?> _logVerify =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "Verifying email ({email}) with Instantly...");

    private static readonly Action<ILogger, string?, Exception?> _logGetResult =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "Getting status of email verification result ({email}) from Instantly...");

    private static readonly Action<ILogger, string?, Exception?> _logMissingResponse =
        LoggerMessage.Define<string?>(LogLevel.Warning, default, "Instantly has not returned a response for email verification ({email})");

    private static readonly Action<ILogger, string?, Exception?> _logVerificationFailed =
        LoggerMessage.Define<string?>(LogLevel.Warning, default, "Instantly email verification request failed ({email})");

    private static readonly Action<ILogger, string?, Exception?> _logVerified =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "Instantly verified email ({email})");

    private static readonly Action<ILogger, string?, Exception?> _logInvalid =
        LoggerMessage.Define<string?>(LogLevel.Warning, default, "Instantly marked email as invalid ({email})");

    private static readonly Action<ILogger, string?, Exception?> _logPending =
        LoggerMessage.Define<string?>(LogLevel.Debug, default, "Instantly email verification is pending ({email})");

    private readonly IInstantlyOpenApiClientUtil _instantlyOpenApiClientUtil;
    private readonly ILogger<InstantlyVerificationUtil> _logger;
    private readonly bool _log;

    public InstantlyVerificationUtil(IInstantlyOpenApiClientUtil instantlyOpenApiClientUtil, ILogger<InstantlyVerificationUtil> logger, IConfiguration config)
    {
        _instantlyOpenApiClientUtil = instantlyOpenApiClientUtil;
        _logger = logger;
        string? value = config["Instantly:LogEnabled"];
        _log = bool.TryParse(value, out bool enabled) ? enabled : config.GetValue<bool>("Instantly:LogEnabled");
    }

    public async ValueTask<EmailVerification?> Verify(string email, string webhookUri, CancellationToken cancellationToken = default)
    {
        if (_log)
            _logVerify(_logger, email, null);

        InstantlyOpenApiClient client = await _instantlyOpenApiClientUtil.Get(cancellationToken).NoSync();

        var requestBody = new CreateEmailVerificationRequest
        {
            Email = email,
            WebhookUrl = webhookUri
        };

        EmailVerification? response = await client.Api.V2.EmailVerification.PostAsync(requestBody, cancellationToken: cancellationToken);
        LogResponseIfEnabled(response, email);

        return response;
    }

    public async ValueTask<EmailVerification?> GetResult(string email, CancellationToken cancellationToken = default)
    {
        if (_log)
            _logGetResult(_logger, email, null);

        InstantlyOpenApiClient client = await _instantlyOpenApiClientUtil.Get(cancellationToken).NoSync();

        EmailVerification? response = await client.Api.V2.EmailVerification[email].GetAsync(cancellationToken: cancellationToken);
        LogResponseIfEnabled(response, email);

        return response;
    }

    private void LogResponseIfEnabled(EmailVerification? response, string email)
    {
        if (!_log)
            return;

        if (response == null)
        {
            _logMissingResponse(_logger, email, null);
            return;
        }

        if (response.Status != EmailVerificationStatus.Success)
        {
            _logVerificationFailed(_logger, email, null);
            return;
        }

        switch (response.VerificationStatus)
        {
            case EmailVerificationVerificationStatus.Verified:
                _logVerified(_logger, email, null);
                break;
            case EmailVerificationVerificationStatus.Invalid:
                _logInvalid(_logger, email, null);
                break;
            default:
                _logPending(_logger, email, null);
                break;
        }
    }
}
