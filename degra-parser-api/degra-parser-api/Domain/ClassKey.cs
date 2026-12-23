using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using degra.parser;

namespace degra_parser_api.Domain;


public readonly partial record struct ClassKey(string Value)
{
    private const int Length = 16;

    public static ClassKey From(string subject, string type, string? group)
    {
        var text = $"{Normalize(subject)}|{Normalize(type)}|{Normalize(group)}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return new ClassKey(Convert.ToHexStringLower(hash)[..Length]);
    }

    public static ClassKey From(ClassEntry entry) =>
        From(entry.Subject, entry.Type, entry.Group);

    public override string ToString() => Value;

    // NFC first, so a letter stored as base + combining mark equals its single code point;
    // then any run of whitespace (tabs, non-breaking spaces) becomes one space.
    internal static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return "";

        var composed = s.Normalize(NormalizationForm.FormC);
        return Whitespace().Replace(composed, " ").Trim().ToUpperInvariant();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
