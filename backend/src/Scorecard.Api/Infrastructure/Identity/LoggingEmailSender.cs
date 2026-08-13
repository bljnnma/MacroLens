using Microsoft.AspNetCore.Identity;
using Scorecard.Api.Domain;

namespace Scorecard.Api.Infrastructure.Identity;

/// <summary>
/// Identity's endpoints need somewhere to send confirmation and reset links.
/// There is no mail provider yet, so this records the attempt instead of
/// silently dropping it.
///
/// The link itself is written only in Development. A password-reset link is a
/// bearer credential: anyone holding it can take the account, and logs are the
/// least protected place in most deployments. Outside Development the sender
/// logs that a message could not be delivered and nothing more.
/// </summary>
public sealed class LoggingEmailSender(
    ILogger<LoggingEmailSender> logger,
    IHostEnvironment environment) : IEmailSender<AppUser>
{
    public Task SendConfirmationLinkAsync(AppUser user, string email, string confirmationLink) =>
        Record("account confirmation", email, confirmationLink);

    public Task SendPasswordResetLinkAsync(AppUser user, string email, string resetLink) =>
        Record("password reset", email, resetLink);

    public Task SendPasswordResetCodeAsync(AppUser user, string email, string resetCode) =>
        Record("password reset code", email, resetCode);

    private Task Record(string purpose, string email, string secret)
    {
        if (environment.IsDevelopment())
        {
            logger.LogWarning(
                "Email delivery is not configured. {Purpose} for {Email}: {Secret}",
                purpose, email, secret);
        }
        else
        {
            logger.LogError(
                "Email delivery is not configured, so the {Purpose} message for {Email} was "
                + "not sent. The account cannot complete this flow until a mail provider exists.",
                purpose, email);
        }

        return Task.CompletedTask;
    }
}
