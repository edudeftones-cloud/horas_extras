using System.Globalization;
using System.Text;

namespace He.App.Domain;

public static class Texto
{
    public static string Norm(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var forma = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(forma.Length);
        foreach (var ch in forma)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        var semAcento = sb.ToString().Normalize(NormalizationForm.FormC);
        return string.Join(" ", semAcento.ToUpperInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
