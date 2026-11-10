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
        // Separador nulo = qualquer char.IsWhiteSpace (inclui NBSP e tab), não só ' '.
        return string.Join(" ", semAcento.ToUpperInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// Chave de comparação de chapa: "021975" e "21975" são a mesma pessoa.
    /// Só para comparar; o valor gravado continua o lido da planilha.
    public static string ChaveChapa(string? chapa)
    {
        var t = (chapa ?? "").Trim();
        var semZeros = t.TrimStart('0');
        return semZeros.Length == 0 && t.Length > 0 ? "0" : semZeros;
    }
}
