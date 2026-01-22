using System.Security.Cryptography;
using System.Text;

namespace KeytShop.Backend.WebApi.Utils;

public static class TotpUtil
{
    private const string Base32Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    /// <summary>
    /// Base32 decode function
    /// </summary>
    public static byte[] Base32Decode(string str)
    {
        int bits = 0;
        int value = 0;
        var output = new List<byte>();

        foreach (char c in str)
        {
            char upperChar = char.ToUpper(c);
            int charIndex = Base32Chars.IndexOf(upperChar);

            if (charIndex == -1) continue; // Skip invalid characters

            value = (value << 5) | charIndex;
            bits += 5;

            if (bits >= 8)
            {
                output.Add((byte)((value >> (bits - 8)) & 0xff));
                bits -= 8;
            }
        }

        return output.ToArray();
    }

    /// <summary>
    /// Generate TOTP code from secret key
    /// </summary>
    /// <param name="secretKey">Base32 encoded secret key</param>
    /// <returns>6-digit TOTP code</returns>
    public static string GetTotpCode(string secretKey)
    {
        if (string.IsNullOrEmpty(secretKey))
        {
            throw new ArgumentException("Secret key is required", nameof(secretKey));
        }

        // Calculate time step (30-second window)
        long time = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;

        // Decode base32 secret
        byte[] key = Base32Decode(secretKey);

        // Create time buffer (8 bytes, big-endian) - MUST initialize with zeros
        byte[] timeBuffer = new byte[8];
        // Write 0 to high-order bytes (already zeros)
        // Write time counter to low-order bytes
        timeBuffer[4] = (byte)((time >> 24) & 0xff);
        timeBuffer[5] = (byte)((time >> 16) & 0xff);
        timeBuffer[6] = (byte)((time >> 8) & 0xff);
        timeBuffer[7] = (byte)(time & 0xff);

        // Calculate HMAC-SHA1
        using var hmac = new HMACSHA1(key);
        byte[] hash = hmac.ComputeHash(timeBuffer);

        // Dynamic truncation
        int offset = hash[hash.Length - 1] & 0xf;
        int code = ((hash[offset] & 0x7f) << 24 |
                    (hash[offset + 1] & 0xff) << 16 |
                    (hash[offset + 2] & 0xff) << 8 |
                    (hash[offset + 3] & 0xff)) % 1000000;

        // Return 6-digit code with leading zeros
        return code.ToString().PadLeft(6, '0');
    }
}
