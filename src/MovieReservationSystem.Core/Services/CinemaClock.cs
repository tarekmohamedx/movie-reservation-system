namespace MovieReservationSystem.Core.Services;
public static class CinemaClock
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
    public static (DateTime From, DateTime To) UtcDay(DateTime calendarDate) =>
        (TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(calendarDate.Date, DateTimeKind.Unspecified), Cairo),
         TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(calendarDate.Date.AddDays(1), DateTimeKind.Unspecified), Cairo));
}
