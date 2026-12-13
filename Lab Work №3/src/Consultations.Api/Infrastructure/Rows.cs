namespace Consultations.Infrastructure;

public sealed class AccountRow
{
    public Guid Id { get; set; }
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";
}
public sealed class ClientRow
{
    public Guid AccountId { get; set; }
}
public sealed class NurseRow
{
    public Guid AccountId { get; set; }
    public string DisplayName { get; set; } = "";
}
public sealed class LanguageRow
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}
public sealed class NurseLanguageRow
{
    public Guid NurseId { get; set; }
    public string LanguageCode { get; set; } = "";
}
public sealed class NurseShiftRow
{
    public Guid Id { get; set; }
    public Guid NurseId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
}
public sealed class RegionRow
{
    public Guid Id { get; set; }
    public string CountryCode { get; set; } = "";
    public string City { get; set; } = "";
    public string CityKey { get; set; } = "";
    public string TimeZoneId { get; set; } = "";
}
public sealed class ConsultationRow
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid RegionId { get; set; }
    public string LanguageCode { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime FirstReplyDueAt { get; set; }
    public DateTime? FirstReplyAt { get; set; }
    public List<AssignmentRow> Assignments { get; set; } = [];
    public List<MessageRow> Messages { get; set; } = [];
}
public sealed class AssignmentRow
{
    public Guid Id { get; set; }
    public Guid ConsultationId { get; set; }
    public Guid NurseId { get; set; }
    public Guid ShiftId { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? EndedAt { get; set; }
}
public sealed class MessageRow
{
    public Guid Id { get; set; }
    public Guid ConsultationId { get; set; }
    public Guid AuthorId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Text { get; set; } = "";
}
