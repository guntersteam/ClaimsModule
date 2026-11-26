using System.Text.RegularExpressions;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed record PolicyReference(Guid PolicyId, string PolicyNumber, string ClientName);

public sealed record PartyName
{
    public const int MaxPersonNameLength = 255;
    public const int MaxCompanyNameLength = 255;

    private PartyName(PartyType partyType, string? firstName, string? lastName, string? companyName)
    {
        PartyType = partyType;
        FirstName = firstName;
        LastName = lastName;
        CompanyName = companyName;
    }

    public PartyType PartyType { get; }

    public string? FirstName { get; }

    public string? LastName { get; }

    public string? CompanyName { get; }

    public string DisplayName => PartyType == PartyType.Company ? CompanyName! : $"{FirstName} {LastName}";

    public static PartyName Person(string? firstName, string? lastName) =>
        new(
            PartyType.Person,
            Required(firstName, "FirstName", MaxPersonNameLength, "First name is required for a person party."),
            Required(lastName, "LastName", MaxPersonNameLength, "Last name is required for a person party."),
            null);

    public static PartyName Company(string? companyName) =>
        new(PartyType.Company, null, null, Required(companyName, "CompanyName", MaxCompanyNameLength, "Company name is required for a company party."));

    public static PartyName Create(PartyType partyType, string? firstName, string? lastName, string? companyName) =>
        partyType switch
        {
            PartyType.Person => Person(firstName, lastName),
            PartyType.Company => Company(companyName),
            _ => throw new DomainException("PARTY_TYPE", "PartyType", "Invalid party type."),
        };

    private static string Required(string? value, string field, int maxLength, string message)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("PARTY_NAME", field, message);
        }

        return trimmed.Length <= maxLength
            ? trimmed
            : throw new DomainException("PARTY_NAME", field, $"{field} must be at most {maxLength} characters.");
    }
}

public sealed partial record ContactDetails
{
    public const int MaxEmailLength = 255;
    public const int MaxPhoneLength = 50;

    private ContactDetails(string? email, string? phone)
    {
        Email = email;
        Phone = phone;
    }

    public static ContactDetails None { get; } = new(null, null);

    public string? Email { get; }

    public string? Phone { get; }

    public static ContactDetails Create(string? email, string? phone)
    {
        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        var normalizedPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

        if (normalizedEmail is not null && (normalizedEmail.Length > MaxEmailLength || !EmailPattern().IsMatch(normalizedEmail)))
        {
            throw new DomainException("PARTY_EMAIL", "Email", "Email address is not valid.");
        }

        if (normalizedPhone is { Length: > MaxPhoneLength })
        {
            throw new DomainException("PARTY_PHONE", "Phone", $"Phone must be at most {MaxPhoneLength} characters.");
        }

        return new ContactDetails(normalizedEmail, normalizedPhone);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();
}
