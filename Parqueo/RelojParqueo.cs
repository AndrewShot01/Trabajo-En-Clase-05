namespace Parqueo;

public static class RelojParqueo
{
    public const string ZonaHoraria = "America/Costa_Rica";
    public static DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, ZonaHoraria).DateTime);
}
