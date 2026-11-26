using System.Linq.Expressions;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;
using ClaimsModule.Persistence.Idempotency;
using ClaimsModule.Persistence.Sequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClaimsModule.Persistence.Conventions;

internal static class ShadowProperties
{
    public const string CreatedAt = "CreatedAt";
    public const string UpdatedAt = "UpdatedAt";
    public const string UserCreated = "UserCreated";
    public const string UserModified = "UserModified";
    public const string IsDeleted = "IsDeleted";
    public const string DeletedAt = "DeletedAt";
    public const string RowVersion = "RowVer";
    public const string OrganisationId = "OrganisationId";
}

internal sealed class MoneyConverter() : ValueConverter<Money, decimal>(money => money.Amount, value => new Money(value));

internal sealed class ClaimNumberConverter() : ValueConverter<ClaimNumber, string>(number => number.Value, value => new ClaimNumber(value));

internal sealed class GlIdempotencyKeyConverter() : ValueConverter<GlIdempotencyKey, string>(key => key.Value, value => new GlIdempotencyKey(value));

// Schema conventions of spec §15 applied to every mapped entity so they cannot be forgotten per table.
internal static class ModelConventions
{
    private static readonly Type[] ExcludedFromAuditAndSoftDelete = [typeof(AuditLogEntry), typeof(ClaimNumberSequence), typeof(IdempotencyRecord)];
    private static readonly Type[] RowVersioned = [typeof(Claim), typeof(ReserveComponent)];
    private static readonly Type[] RequiresCreator = [typeof(Claim)];

    public static void ApplyClaimsConventions(this ModelBuilder modelBuilder, ClaimsDbContext context)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            StoreEnumsAsStrings(entityType);

            if (entityType.IsOwned())
            {
                continue;
            }

            var clrType = entityType.ClrType;
            var builder = modelBuilder.Entity(clrType);

            if (typeof(AggregateRoot).IsAssignableFrom(clrType))
            {
                builder.Ignore(nameof(AggregateRoot.DomainEvents));
                builder.Ignore(nameof(AggregateRoot.HasUnsavedChanges));
            }

            if (typeof(Entity).IsAssignableFrom(clrType))
            {
                // Ids are always assigned by the domain; the DB default only serves ad-hoc inserts. Without
                // ValueGeneratedNever EF would treat a new child with a set key as an existing row (UPDATE → 0 rows).
                builder.Property(nameof(Entity.Id)).HasDefaultValueSql("NEWSEQUENTIALID()").ValueGeneratedNever();
            }

            if (RowVersioned.Contains(clrType))
            {
                builder.Property<byte[]>(ShadowProperties.RowVersion).IsRowVersion().IsRequired();
            }

            var auditedAndSoftDeletable = !ExcludedFromAuditAndSoftDelete.Contains(clrType);
            if (auditedAndSoftDeletable)
            {
                builder.Property<DateTimeOffset>(ShadowProperties.CreatedAt).IsRequired();
                builder.Property<DateTimeOffset?>(ShadowProperties.UpdatedAt);
                if (RequiresCreator.Contains(clrType))
                {
                    builder.Property<Guid>(ShadowProperties.UserCreated).IsRequired();
                }
                else
                {
                    builder.Property<Guid?>(ShadowProperties.UserCreated);
                }

                builder.Property<Guid?>(ShadowProperties.UserModified);
                builder.Property<bool>(ShadowProperties.IsDeleted).HasDefaultValue(false);
                builder.Property<DateTimeOffset?>(ShadowProperties.DeletedAt);
            }

            var tenantOwned = IsTenantOwned(entityType);
            var hasLeadingTenantIndex = entityType.GetIndexes().Any(i => i.Properties[0].Name == ShadowProperties.OrganisationId);
            if (tenantOwned && !hasLeadingTenantIndex)
            {
                builder.HasIndex(ShadowProperties.OrganisationId);
            }

            var filter = BuildQueryFilter(clrType, auditedAndSoftDeletable, tenantOwned, context);
            if (filter is not null)
            {
                builder.HasQueryFilter(filter);
            }
        }
    }

    public static bool IsTenantOwned(IReadOnlyEntityType entityType) =>
        !entityType.IsOwned()
        && entityType.ClrType != typeof(ClaimNumberSequence)
        && entityType.ClrType != typeof(IdempotencyRecord)
        && entityType.FindProperty(ShadowProperties.OrganisationId)?.ClrType == typeof(Guid);

    private static void StoreEnumsAsStrings(IMutableEntityType entityType)
    {
        foreach (var property in entityType.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (!type.IsEnum)
            {
                continue;
            }

            property.SetProviderClrType(typeof(string));
            if (property.GetMaxLength() is null)
            {
                property.SetMaxLength(50);
            }
        }
    }

    // e => !EF.Property<bool>(e, "IsDeleted") && e.OrganisationId == ctx.CurrentOrganisationId
    private static LambdaExpression? BuildQueryFilter(Type clrType, bool softDeletable, bool tenantOwned, ClaimsDbContext context)
    {
        var entity = Expression.Parameter(clrType, "e");
        Expression? body = null;

        if (softDeletable)
        {
            body = Expression.Not(Expression.Call(
                typeof(EF),
                nameof(EF.Property),
                [typeof(bool)],
                entity,
                Expression.Constant(ShadowProperties.IsDeleted)));
        }

        if (tenantOwned)
        {
            var tenant = Expression.Equal(
                Expression.Property(entity, ShadowProperties.OrganisationId),
                Expression.Property(Expression.Constant(context), nameof(ClaimsDbContext.CurrentOrganisationId)));
            body = body is null ? tenant : Expression.AndAlso(body, tenant);
        }

        return body is null ? null : Expression.Lambda(body, entity);
    }
}
