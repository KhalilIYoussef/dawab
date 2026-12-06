namespace Dawab.Domain.Common;

public static class EgyptianIbanValidator
{
    public static bool IsValid(string? iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
        {
            return false;
        }

        var normalized = iban.Trim().ToUpperInvariant();
        if (normalized.Length != 29
            || !normalized.StartsWith("EG", StringComparison.Ordinal)
            || !normalized[2..].All(char.IsAsciiDigit))
        {
            return false;
        }

        var rearranged = normalized[4..] + normalized[..4];
        var remainder = 0;
        foreach (var character in rearranged)
        {
            var value = character is >= 'A' and <= 'Z'
                ? (character - 'A' + 10).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : character.ToString();

            foreach (var digit in value)
            {
                remainder = (remainder * 10 + digit - '0') % 97;
            }
        }

        return remainder == 1;
    }
}
