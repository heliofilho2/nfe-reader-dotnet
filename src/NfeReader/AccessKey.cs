namespace NfeReader;

/// <summary>The 44-digit key that identifies a Brazilian electronic invoice.</summary>
public static class AccessKey
{
    public static bool IsValid(string key) =>
        key.Length == 44 && key.All(char.IsAsciiDigit) && CheckDigit(key[..43]) == key[43];

    /// <summary>Modulo 11, with weights 2 to 9 from right to left.</summary>
    public static char CheckDigit(string first43)
    {
        var sum = first43.Reverse().Select((digit, i) => (digit - '0') * (2 + i % 8)).Sum();
        var rest = sum % 11;
        return (char)('0' + (rest < 2 ? 0 : 11 - rest));
    }
}
