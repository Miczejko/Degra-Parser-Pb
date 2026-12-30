namespace degra_parser_api.Domain.Calendar;

public record CalendarFile(
    string Id,
    DateOnly StartsOn,
    DateOnly EndsOn,
    List<CalendarWeek> Weeks,
    List<FreeDayRange> FreeDays);

public record CalendarWeek(DateOnly From, string Type);

public record FreeDayRange(DateOnly From, DateOnly To, string? Label);
