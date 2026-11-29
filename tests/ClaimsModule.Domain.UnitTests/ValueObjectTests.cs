using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.UnitTests;

public class ValueObjectTests
{
    [Fact]
    public void ClaimNumber_is_formatted_with_year_and_seven_digit_sequence() =>
        Assert.Equal("CLM-2026-0000142", ClaimNumber.Create(2026, 142).Value);

    [Theory]
    [InlineData(0)]
    [InlineData(10_000_000)]
    public void ClaimNumber_rejects_sequence_out_of_range(long sequence) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ClaimNumber.Create(2026, sequence));

    [Fact]
    public void Money_rejects_more_than_four_decimal_places() =>
        Assert.Throws<DomainException>(() => new Money(1.00001m));

    [Fact]
    public void Money_supports_arithmetic_and_value_equality()
    {
        Assert.Equal(new Money(7.5m), new Money(10m) - new Money(2.5m));
        Assert.Equal(new Money(-3m), -new Money(3m));
        Assert.Equal(new Money(3m), new Money(-3m).Abs());
    }

    [Theory]
    [InlineData(10_000, AuthorityLevel.Auto)]
    [InlineData(10_000.01, AuthorityLevel.Supervisor)]
    [InlineData(100_000, AuthorityLevel.Supervisor)]
    [InlineData(100_000.01, AuthorityLevel.Manager)]
    [InlineData(-50_000, AuthorityLevel.Supervisor)]
    public void Authority_level_is_derived_from_absolute_delta(decimal delta, AuthorityLevel expected) =>
        Assert.Equal(expected, ReserveAuthority.RequiredFor(new Money(delta)));

    [Theory]
    [InlineData(UserRole.Handler, 5_000, false)]
    [InlineData(UserRole.Supervisor, 100_000, true)]
    [InlineData(UserRole.Supervisor, 100_000.01, false)]
    [InlineData(UserRole.Manager, 10_000_000, true)]
    [InlineData(UserRole.Manager, 10_000_000.01, false)]
    public void Approval_authority_follows_role_limits(UserRole role, decimal delta, bool expected) =>
        Assert.Equal(expected, ReserveAuthority.CanApprove(role, new Money(delta)));

    [Fact]
    public void Idempotency_key_uses_component_and_sequence()
    {
        var componentId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        Assert.Equal($"Reserve:{componentId}:Change:7", GlIdempotencyKey.For(componentId, 7).Value);
    }

    [Theory]
    [InlineData("2026-12-31T23:30:00+00:00", true)]
    [InlineData("2027-01-01T00:30:00+02:00", false)]
    [InlineData("2023-12-31T23:59:00+00:00", false)]
    public void Policy_period_compares_loss_calendar_date_inclusively(string lossDate, bool expected)
    {
        var period = new PolicyPeriod(new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(expected, period.Covers(DateTimeOffset.Parse(lossDate, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("..\\..\\secret.pdf", "secret.pdf")]
    [InlineData("report<1>.pdf", "report1.pdf")]
    [InlineData("...", "document")]
    [InlineData("", "document")]
    public void File_names_are_sanitised(string input, string expected) =>
        Assert.Equal(expected, FileNameSanitizer.Sanitize(input));

    [Fact]
    public void Party_name_requires_fields_matching_the_party_type()
    {
        Assert.Throws<DomainException>(() => PartyName.Create(PartyType.Person, "Jane", null, null));
        Assert.Throws<DomainException>(() => PartyName.Create(PartyType.Company, "Jane", "Doe", null));
        Assert.Equal("Acme Ltd", PartyName.Create(PartyType.Company, null, null, " Acme Ltd ").DisplayName);
    }

    [Fact]
    public void Contact_details_validate_email_format() =>
        Assert.Throws<DomainException>(() => ContactDetails.Create("not-an-email", null));

    [Fact]
    public void Sequential_guids_are_unique_and_ordered_by_sql_server_byte_order()
    {
        var guids = Enumerable.Range(0, 1000).Select(_ => SequentialGuid.NewGuid()).ToList();

        Assert.Equal(guids.Count, guids.Distinct().Count());
        Assert.Equal(guids, guids.OrderBy(g => new System.Data.SqlTypes.SqlGuid(g)).ToList());
    }
}
