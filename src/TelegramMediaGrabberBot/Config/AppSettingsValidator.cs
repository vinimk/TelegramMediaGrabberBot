using Microsoft.Extensions.Options;

namespace TelegramMediaGrabberBot.Config;

internal sealed class AppSettingsValidator : IValidateOptions<AppSettings>
{
    public ValidateOptionsResult Validate(string? name, AppSettings options)
    {
        List<string> failures = [];

        if (options.HoursBetweenBackgroundTask is not > 0)
        {
            failures.Add("HoursBetweenBackgroundTask must be greater than zero.");
        }

        if (options.SupportedWebSites is null || options.SupportedWebSites.Count == 0)
        {
            failures.Add("SupportedWebSites must contain at least one website.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
