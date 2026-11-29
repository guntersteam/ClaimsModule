namespace ClaimsModule.API.Auth;

public sealed class MockAuthOptions
{
    public const string SectionName = "Auth";
    public bool MockLoginEnabled { get; init; }

    public IReadOnlyList<MockUserOptions> MockUsers { get; init; } = [];
}
