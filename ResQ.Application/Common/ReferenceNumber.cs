using System.Security.Cryptography;

namespace ResQ.Application.Common;

public static class ReferenceNumber
{
    // No 0/O or 1/I, so people don't mix them up.
    private const string Chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // e.g. RSQ-20261128-7K2Q
    public static string New(DateTime utcNow) =>
        $"RSQ-{utcNow:yyyyMMdd}-{new string(Enumerable.Range(0, 4).Select(_ => Chars[RandomNumberGenerator.GetInt32(Chars.Length)]).ToArray())}";
}
