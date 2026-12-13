namespace TransporteForwarders.Api.Modules.Identity.Domain;

public sealed class StaffAuthenticator
{
    public Guid UserId { get; set; }
    public string? ProtectedKey { get; set; }
    public string? EnrollmentHash { get; set; }
    public DateTimeOffset? EnrollmentExpiresAt { get; set; }
    public string? ChallengeHash { get; set; }
    public string? SetupChallengeHash { get; set; }
    public DateTimeOffset? ChallengeExpiresAt { get; set; }
    public long? LastUsedStep { get; set; }
    public string[] RecoveryHashes { get; set; } = [];
}
