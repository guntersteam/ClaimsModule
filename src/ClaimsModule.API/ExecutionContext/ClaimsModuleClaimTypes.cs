namespace ClaimsModule.API.ExecutionContext;

// Token contract for Phase 3 authentication: sub = user id, role = handler|supervisor|manager, org_id = organisation.
public static class ClaimsModuleClaimTypes
{
    public const string UserId = "sub";
    public const string Role = "role";
    public const string OrganisationId = "org_id";
    public const string Name = "name";
}
