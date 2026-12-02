namespace AquaNepal.Web.Services;

/// <summary>
/// A phone number in the two forms the application needs: <see cref="Display"/>
/// is what people read on screen, <see cref="Comparison"/> is the canonical key
/// used to spot duplicates.
/// </summary>
public readonly record struct NormalizedPhoneNumber(string Display, string Comparison);

/// <summary>
/// One place that turns whatever someone typed ("+977 98-0000-0001",
/// "980000000 1", "009779800000001") into a canonical Nepali number. Without
/// this, the same person can be registered several times because the strings
/// differ even though the numbers do not.
/// </summary>
public static class PhoneNumberNormalizer
{
    public const string CountryCode = "977";

    // Nepali mobiles are always 10 digits and start with 9. Landlines are 8–9
    // digits (area code + 7-digit number) once the trunk 0 is removed.
    private const int MobileDigits = 10;
    private const char MobilePrefix = '9';
    private const int MinLandlineDigits = 8;
    private const int MaxLandlineDigits = 9;

    public static bool TryNormalize(string? input, out NormalizedPhoneNumber phone, out string error)
    {
        phone = default;
        error = string.Empty;

        // Keep the digits only: spaces, dashes, brackets, dots and a leading +.
        var digits = new string((input ?? string.Empty).Where(char.IsDigit).ToArray());

        if (digits.Length == 0)
        {
            error = "Enter a phone number.";
            return false;
        }

        // International dialling prefix: 00977… means the same as +977…
        if (digits.StartsWith("00", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }

        // Drop the country code when it is part of what was typed. A national
        // number is never longer than 10 digits, so anything longer that starts
        // with 977 must carry the country code.
        if (digits.Length > MobileDigits && digits.StartsWith(CountryCode, StringComparison.Ordinal))
        {
            digits = digits[CountryCode.Length..];
        }

        // Landlines are dialled with a trunk 0 (01-4123456); mobiles are not.
        if (digits.Length > 0 && digits[0] == '0')
        {
            digits = digits[1..];
        }

        string display;

        if (digits.Length > 0 && digits[0] == MobilePrefix)
        {
            if (digits.Length != MobileDigits)
            {
                error = "Enter a valid Nepali phone number, for example 9800000001.";
                return false;
            }

            display = digits;
        }
        else
        {
            if (digits.Length < MinLandlineDigits || digits.Length > MaxLandlineDigits)
            {
                error = "Enter a valid Nepali phone number, for example 9800000001.";
                return false;
            }

            // Readable display for a landline keeps the trunk 0.
            display = "0" + digits;
        }

        phone = new NormalizedPhoneNumber(display, CountryCode + digits);
        return true;
    }
}
