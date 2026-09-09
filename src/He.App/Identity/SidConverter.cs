using System.Globalization;
using System.Text;

namespace He.App.Identity;

/// Conversor 100% managed de objectSid (byte[]) → SDDL (S-...). Independe de
/// SecurityIdentifier (Windows-only), permitindo rodar em contêiner Linux.
internal static class SidConverter
{
    // Formato SID: [0]=revision, [1]=subAuthorityCount, [2..7]=authority
    // (big-endian 48 bits, 6 bytes); depois `count` subAuthorities de 4 bytes
    // little-endian sem sinal.
    public static string SddlDeSid(byte[] sid)
    {
        if (sid is null || sid.Length < 8)
            throw new ArgumentException("SID deve ter no mínimo 8 bytes.", nameof(sid));

        int revision = sid[0];
        int count = sid[1];
        if (sid.Length != 8 + count * 4)
            throw new ArgumentException("SID com tamanho incompatível com a contagem de subauthorities.", nameof(sid));

        // Authority: 48 bits big-endian (bytes[2..7]).
        long authority = 0;
        for (int i = 2; i < 8; i++)
            authority = (authority << 8) | sid[i];

        var sb = new StringBuilder(8 + count * 11);
        sb.Append("S-").Append(revision).Append('-')
          .Append(authority.ToString(CultureInfo.InvariantCulture));

        for (int i = 0; i < count; i++)
        {
            int o = 8 + i * 4;
            uint sub = (uint)(sid[o] | (sid[o + 1] << 8) | (sid[o + 2] << 16) | (sid[o + 3] << 24));
            sb.Append('-').Append(sub.ToString(CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }
}
