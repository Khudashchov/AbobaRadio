using System.Globalization;
using System.Text;

namespace AbobaRadio.Station.Intros;

/// <summary>
/// Prepares text for the Ukrainian Piper voice (D-028, D-031). The voice knows only lower-case
/// Ukrainian letters and basic punctuation: capitals lose their sound, Latin letters and digits
/// are dropped. So the text is lower-cased, Latin words are transliterated by ear and numbers are
/// spelled out in Ukrainian; typographic apostrophes become the ASCII one the voice knows.
/// </summary>
public static class SpeechText
{
    // Longest first: each step takes the first rule that matches at the current position.
    private static readonly (string Latin, string Cyrillic)[] Clusters =
    [
        ("sch", "ш"), ("tch", "ч"),
        ("sh", "ш"), ("ch", "ч"), ("zh", "ж"), ("kh", "х"), ("ts", "ц"), ("th", "т"), ("ph", "ф"),
        ("ck", "к"), ("qu", "кв"), ("oo", "у"), ("ee", "і"), ("ea", "і"),
        ("ya", "я"), ("yu", "ю"), ("yo", "йо"), ("ye", "є"),
    ];

    private static readonly Dictionary<char, string> Letters = new()
    {
        ['a'] = "а", ['b'] = "б", ['d'] = "д", ['e'] = "е", ['f'] = "ф", ['g'] = "ґ", ['h'] = "г",
        ['i'] = "і", ['j'] = "дж", ['k'] = "к", ['l'] = "л", ['m'] = "м", ['n'] = "н", ['o'] = "о",
        ['p'] = "п", ['q'] = "к", ['r'] = "р", ['s'] = "с", ['t'] = "т", ['u'] = "у", ['v'] = "в",
        ['w'] = "в", ['x'] = "кс", ['z'] = "з",
    };

    private static readonly string[] Ones = ["", "один", "два", "три", "чотири", "пʼять", "шість", "сім", "вісім", "девʼять"];
    private static readonly string[] Teens = ["десять", "одинадцять", "дванадцять", "тринадцять", "чотирнадцять", "пʼятнадцять", "шістнадцять", "сімнадцять", "вісімнадцять", "девʼятнадцять"];
    private static readonly string[] Tens = ["", "", "двадцять", "тридцять", "сорок", "пʼятдесят", "шістдесят", "сімдесят", "вісімдесят", "девʼяносто"];
    private static readonly string[] Hundreds = ["", "сто", "двісті", "триста", "чотириста", "пʼятсот", "шістсот", "сімсот", "вісімсот", "девʼятсот"];

    public static string Prepare(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lower = text.ToLowerInvariant();
        var result = new StringBuilder(lower.Length + 16);
        var i = 0;
        while (i < lower.Length)
        {
            var c = lower[i];
            if (c is >= 'a' and <= 'z')
            {
                var start = i;
                while (i < lower.Length && lower[i] is >= 'a' and <= 'z')
                {
                    i++;
                }

                result.Append(Transliterate(lower[start..i]));
            }
            else if (char.IsAsciiDigit(c))
            {
                var start = i;
                while (i < lower.Length && char.IsAsciiDigit(lower[i]))
                {
                    i++;
                }

                result.Append(SpellNumber(lower[start..i]));
            }
            else
            {
                result.Append(c switch
                {
                    '&' => " і ",
                    '+' => " плюс ",

                    // The voice knows only the ASCII apostrophe (пʼять → п'ять).
                    'ʼ' or '’' or '‘' or '`' => "'",
                    _ => c.ToString(),
                });
                i++;
            }
        }

        return string.Join(' ', result.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Reads one lower-case Latin word the way a Ukrainian speaker would guess it.</summary>
    internal static string Transliterate(string word)
    {
        // A silent final "e" (love, stone) is not read.
        if (word.Length > 3 && word[^1] == 'e' && !IsVowel(word[^2]))
        {
            word = word[..^1];
        }

        var result = new StringBuilder(word.Length + 4);
        var i = 0;
        while (i < word.Length)
        {
            var cluster = Array.Find(Clusters, r => string.CompareOrdinal(word, i, r.Latin, 0, r.Latin.Length) == 0);
            if (cluster.Latin is not null)
            {
                result.Append(cluster.Cyrillic);
                i += cluster.Latin.Length;
                continue;
            }

            var c = word[i];
            var next = i + 1 < word.Length ? word[i + 1] : '\0';
            result.Append(c switch
            {
                'c' => next is 'e' or 'i' or 'y' ? "с" : "к",
                'y' => (i == 0 && IsVowel(next)) || (i > 0 && IsVowel(word[i - 1])) ? "й" : "і",
                _ => Letters.GetValueOrDefault(c, string.Empty),
            });
            i++;
        }

        return result.ToString();
    }

    /// <summary>A whole number in words (masculine); very long digit runs are read digit by digit.</summary>
    internal static string SpellNumber(string digits)
    {
        if (digits.Length > 9 || (digits.Length > 1 && digits[0] == '0'))
        {
            return string.Join(' ', digits.Select(d => d == '0' ? "нуль" : Ones[d - '0']));
        }

        var value = int.Parse(digits, CultureInfo.InvariantCulture);
        if (value == 0)
        {
            return "нуль";
        }

        var parts = new List<string>();
        var millions = value / 1_000_000;
        var thousands = value / 1000 % 1000;
        var rest = value % 1000;

        if (millions > 0)
        {
            parts.Add(UpToThousand(millions, feminine: false));
            parts.Add(Plural(millions, "мільйон", "мільйони", "мільйонів"));
        }

        if (thousands > 0)
        {
            parts.Add(UpToThousand(thousands, feminine: true));
            parts.Add(Plural(thousands, "тисяча", "тисячі", "тисяч"));
        }

        if (rest > 0)
        {
            parts.Add(UpToThousand(rest, feminine: false));
        }

        return string.Join(' ', parts.Where(p => p.Length > 0));
    }

    private static string UpToThousand(int value, bool feminine)
    {
        var words = new List<string> { Hundreds[value / 100] };
        var tens = value % 100;
        if (tens is >= 10 and < 20)
        {
            words.Add(Teens[tens - 10]);
        }
        else
        {
            words.Add(Tens[tens / 10]);
            var one = tens % 10;
            words.Add(feminine && one is 1 or 2 ? (one == 1 ? "одна" : "дві") : Ones[one]);
        }

        return string.Join(' ', words.Where(w => w.Length > 0));
    }

    private static string Plural(int value, string one, string few, string many)
    {
        var lastTwo = value % 100;
        var last = value % 10;
        if (lastTwo is >= 11 and <= 14)
        {
            return many;
        }

        return last switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many,
        };
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';
}
