using System.Text.RegularExpressions;
using System.Xml.Schema;

using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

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

        if (normalizedPhone is not null && (normalizedPhone.Length > MaxPhoneLength || !PhonePattern().IsMatch(normalizedPhone)))
        {
            throw new DomainException("PARTY_PHONE", "Phone", "Phone number is not valid.");
        }

        return new ContactDetails(normalizedEmail, normalizedPhone);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\+?(?:[\s\-()]*\d){7,15}[\s\-()]*$", RegexOptions.CultureInvariant)]
    public static partial Regex PhonePattern();
}
