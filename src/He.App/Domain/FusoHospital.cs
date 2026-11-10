namespace He.App.Domain;

/// "Hoje" no fuso do hospital (App:FusoHorario, padrão America/Manaus = UTC−4). Usado na
/// validade inclusiva dos acessos manuais. Fuso desconhecido no SO cai em UTC−4 fixo.
public static class FusoHospital
{
    public const string Padrao = "America/Manaus";
    private static readonly TimeSpan OffsetPadrao = TimeSpan.FromHours(-4);

    public static DateOnly Hoje(DateTimeOffset agoraUtc, string? fusoId)
    {
        DateTimeOffset local;
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(fusoId) ? Padrao : fusoId.Trim());
            local = TimeZoneInfo.ConvertTime(agoraUtc, tz);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            local = agoraUtc.ToOffset(OffsetPadrao);
        }
        return DateOnly.FromDateTime(local.DateTime);
    }
}
