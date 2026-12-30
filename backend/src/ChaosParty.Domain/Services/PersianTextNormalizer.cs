using System.Text;

namespace ChaosParty.Domain.Services;

public static class PersianTextNormalizer
{
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var sb = new StringBuilder(input.Length);

        foreach (var ch in input.Trim())
        {
            var normalized = ch switch
            {
                'ي' or 'ى' => 'ی',
                'ك' => 'ک',
                'ة' => 'ه',
                'أ' or 'إ' or 'آ' => 'ا',
                '\u200C' => ' ', // نیم‌فاصله -> فاصله
                _ => ch
            };

            // حذف اعراب فارسی/عربی و نشانه‌گذاری غیرضروری
            if (normalized is >= '\u064B' and <= '\u065F')
                continue;

            if (char.IsPunctuation(normalized))
                continue;

            sb.Append(char.ToLowerInvariant(normalized));
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static string Compact(string? input) =>
        Normalize(input).Replace(" ", string.Empty);
}