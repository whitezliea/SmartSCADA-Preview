using System.Text.RegularExpressions;

namespace SmartScada.Communication.S7;

public static partial class S7AddressParser
{
    public static bool IsSupported(string address) =>
        DbAddressRegex().IsMatch(address) ||
        MemoryBitRegex().IsMatch(address);

    [GeneratedRegex(@"^DB\d+\.DB[XBWD]\d+(\.\d+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex DbAddressRegex();

    [GeneratedRegex(@"^[MIQ]\d+(\.\d+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex MemoryBitRegex();
}
