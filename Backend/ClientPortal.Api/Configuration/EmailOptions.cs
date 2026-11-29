namespace ClientPortal.Api.Configuration;

public enum EmailProvider { Brevo, File, Memory }

public sealed class EmailOptions
{
    public EmailProvider Provider { get; init; } = EmailProvider.Brevo;
    public string BrevoApiKey { get; init; } = "";
    public string BrevoBaseUrl { get; init; } = "https://api.brevo.com";
    public string FromAddress { get; init; } = "";
    public string FromName { get; init; } = "Dentilligent";
    public string FileOutputDirectory { get; init; } = "dev-mail";

    public static EmailOptions FromConfiguration(IConfiguration config, IHostEnvironment env)
    {
        var provider = Enum.TryParse<EmailProvider>(config["EMAIL_PROVIDER"], true, out var p)
            ? p
            : env.IsProduction() ? EmailProvider.Brevo : EmailProvider.File;

        var o = new EmailOptions
        {
            Provider = provider,
            BrevoApiKey = config["BREVO_API_KEY"] ?? "",
            BrevoBaseUrl = config["BREVO_BASE_URL"] ?? "https://api.brevo.com",
            FromAddress = config["EMAIL_FROM_ADDRESS"] ?? "",
            FromName = config["EMAIL_FROM_NAME"] ?? "Dentilligent",
            FileOutputDirectory = config["EMAIL_FILE_DIR"] ?? "dev-mail",
        };

        if (env.IsProduction() && o.Provider != EmailProvider.Brevo)
            throw new InvalidOperationException("Production must use EMAIL_PROVIDER=brevo.");
        if (o.Provider == EmailProvider.Brevo &&
            (string.IsNullOrWhiteSpace(o.BrevoApiKey) || string.IsNullOrWhiteSpace(o.FromAddress)))
            throw new InvalidOperationException(
                "BREVO_API_KEY and EMAIL_FROM_ADDRESS are required for EMAIL_PROVIDER=brevo.");
        return o;
    }
}
