namespace Comments.Migrator.Configuration;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public bool ConfigureRecoveryModel { get; set; }

    public bool UseSimpleRecoveryModel { get; set; }
}
