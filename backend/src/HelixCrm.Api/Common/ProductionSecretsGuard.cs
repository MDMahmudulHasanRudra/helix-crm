using Npgsql;

namespace HelixCrm.Api.Common;

/// <summary>
/// Outside Development the database password must come from the environment and must not be one that is
/// committed to this public repository. The same stance as <see cref="JwtKeyGuard"/>, for the other secret.
/// </summary>
public static class ProductionSecretsGuard
{
    public const string DevelopmentPassword = "helix_dev_password";
    public const int MinPasswordLength = 12;

    private static readonly HashSet<string> Weak = new(StringComparer.OrdinalIgnoreCase)
    {
        DevelopmentPassword, "changeme", "change-me", "password", "postgres", "helix", "admin", "secret"
    };

    public static void Validate(string connectionString, bool isDevelopment)
    {
        if (isDevelopment) return;

        string? password;
        try { password = new NpgsqlConnectionStringBuilder(connectionString).Password; }
        catch (ArgumentException) { throw new InvalidOperationException("ConnectionStrings:Default is not a valid PostgreSQL connection string."); }

        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException(
                "The database password is missing. Set POSTGRES_PASSWORD to a random value (openssl rand -hex 24) before starting in Production.");

        if (Weak.Contains(password.Trim()))
            throw new InvalidOperationException(
                "The database password is a sample or default value. Set POSTGRES_PASSWORD to a unique random value before starting in Production.");

        if (password.Length < MinPasswordLength)
            throw new InvalidOperationException(
                $"The database password must be at least {MinPasswordLength} characters. Set POSTGRES_PASSWORD to a random value (openssl rand -hex 24).");
    }
}
