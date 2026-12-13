namespace Consultations.Domain;

public sealed record CreateConsultationCommand(Guid OperationId, string CountryCode, string City,
    string Language, string Question)
{
    public CreateConsultationCommand Normalize()
    {
        if (OperationId == Guid.Empty)
            throw new IntakeValidationException("Укажите ID обращения.");
        var country = TextRules.Required(CountryCode, 2, "Укажите двухбуквенный код страны.").ToUpperInvariant();
        if (country.Length != 2 || !country.All(char.IsAsciiLetter))
            throw new IntakeValidationException("Укажите двухбуквенный код страны.");
        return this with
        {
            CountryCode = country,
            City = TextRules.Required(City, 120, "Укажите город длиной до 120 символов."),
            Language = TextRules.Required(Language, 10, "Укажите язык консультации.").ToLowerInvariant(),
            Question = TextRules.Required(Question, 4000, "Введите вопрос длиной до 4000 символов.")
        };
    }
}

public static class TextRules
{
    public static string Required(string? value, int maxLength, string message)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength)
            throw new IntakeValidationException(message);
        return value.Trim();
    }

    public static string CityKey(string city) => city.Trim().ToUpperInvariant();
}

public sealed record Region(Guid Id, string TimeZoneId);
public sealed record NurseCandidate(Guid NurseId, Guid ShiftId, int ActiveConsultations);
public sealed record ConsultationReceipt(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset FirstReplyDueAt,
    string Status, Guid? NurseId, Guid? AssignmentId, string TimeZoneId);
public sealed record StoredConsultation(Guid ClientId, string RequestHash, ConsultationReceipt Receipt);
public sealed record NewConsultation(Guid ClientId, string RequestHash, CreateConsultationCommand Command,
    Region Region, ConsultationReceipt Receipt, NurseCandidate? Nurse);
public sealed record IntakeResult(ConsultationReceipt Receipt, bool IsNew);

public interface INurseSelectionPolicy
{
    NurseCandidate? Select(IReadOnlyList<NurseCandidate> candidates);
}

public sealed class LeastLoadedNursePolicy : INurseSelectionPolicy
{
    public NurseCandidate? Select(IReadOnlyList<NurseCandidate> candidates) => candidates
        .OrderBy(x => x.ActiveConsultations).ThenBy(x => x.NurseId).FirstOrDefault();
}

public sealed class FirstReplyPolicy
{
    public DateTimeOffset DueAt(DateTimeOffset createdAt) => createdAt.AddMinutes(15);
}

public sealed class IntakeValidationException(string message) : Exception(message);
public sealed class OperationConflictException() : Exception("Этот ID уже использован для другого обращения.");
