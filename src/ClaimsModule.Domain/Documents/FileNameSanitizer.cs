using System.Collections.Frozen;
using System.Text;

namespace ClaimsModule.Domain.Documents;

public static class FileNameSanitizer
{
    private static readonly FrozenSet<char> Forbidden = "<>:\"/\\|?*".ToFrozenSet();

    public static string Sanitize(string? fileName)
    {
        var name = (fileName ?? string.Empty).Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];

        var builder = new StringBuilder(name.Length);
        foreach (var c in name.Normalize(NormalizationForm.FormC))
        {
            if (!char.IsControl(c) && !Forbidden.Contains(c))
            {
                builder.Append(c);
            }
        }

        var sanitized = builder.ToString().Replace("..", ".", StringComparison.Ordinal).Trim().TrimStart('.').Trim();
        if (sanitized.Length > DocumentRules.MaxFileNameLength)
        {
            var extension = Path.GetExtension(sanitized);
            sanitized = sanitized[..(DocumentRules.MaxFileNameLength - extension.Length)] + extension;
        }

        return sanitized.Length == 0 ? "document" : sanitized;
    }
}
