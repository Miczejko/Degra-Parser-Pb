namespace degra_parser_api.Domain.Calendar;

public enum DayKind { Classes, Free }

public enum WeekType { I, II, Both }

public record AcademicDayInfo(DateOnly Date, DayKind Kind, WeekType? WeekType, string? Label);
