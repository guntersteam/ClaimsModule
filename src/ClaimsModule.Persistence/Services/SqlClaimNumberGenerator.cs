using System.Data;
using System.Globalization;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ClaimsModule.Persistence.Services;

// Atomic, gap-free claim numbers (spec §5.3, decision Q3). The increment runs in the caller's transaction:
// concurrent FNOLs serialise on the counter row, and a rollback also rolls the increment back.
internal sealed class SqlClaimNumberGenerator(ClaimsDbContext context) : IClaimNumberGenerator
{
    private const string Sql = """
        MERGE [ClaimNumberSequences] WITH (HOLDLOCK) AS target
        USING (SELECT @OrganisationId AS [OrganisationId], @Year AS [Year]) AS source
            ON target.[OrganisationId] = source.[OrganisationId] AND target.[Year] = source.[Year]
        WHEN MATCHED THEN
            UPDATE SET target.[LastValue] = target.[LastValue] + 1, target.[UpdatedAt] = SYSDATETIMEOFFSET()
        WHEN NOT MATCHED THEN
            INSERT ([OrganisationId], [Year], [LastValue], [CreatedAt])
            VALUES (source.[OrganisationId], source.[Year], 1, SYSDATETIMEOFFSET())
        OUTPUT INSERTED.[LastValue];
        """;

    public async Task<ClaimNumber> NextAsync(Guid organisationId, int year, CancellationToken cancellationToken = default)
    {
        if (organisationId == Guid.Empty)
        {
            throw new ArgumentException("An organisation is required to generate a claim number.", nameof(organisationId));
        }

        var transaction = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Claim numbers must be generated inside a transaction so a rollback leaves no gap.");

        var connection = context.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = Sql;
        command.Transaction = transaction.GetDbTransaction();
        AddParameter(command, "@OrganisationId", DbType.Guid, organisationId);
        AddParameter(command, "@Year", DbType.Int32, year);

        var value = await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("The claim number sequence did not return a value.");

        return ClaimNumber.Create(year, Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }

    private static void AddParameter(IDbCommand command, string name, DbType type, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = type;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
