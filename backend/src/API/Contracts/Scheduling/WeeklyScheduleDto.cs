using System.Text.Json.Serialization;

namespace PuntoMed.API.Contracts.Scheduling;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReplaceWeeklyScheduleRequest(WeeklyIntervalDto?[]? Intervals);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WeeklyIntervalDto(int DayOfWeek, string? StartTime, string? EndTime);

public sealed record WeeklyScheduleResponse(string TimeZone, IReadOnlyList<WeeklyIntervalDto> Intervals);
