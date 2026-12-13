using System.Security.Cryptography;
using System.Text.Json;
using Consultations.Domain;

namespace Consultations.Application;

public sealed class ConsultationService(IIntakeStore store, INurseSelectionPolicy nurses,
    FirstReplyPolicy deadlines, IClock clock)
{
    public Task<IntakeResult> CreateAsync(CreateConsultationCommand command, Guid clientId, CancellationToken ct)
    {
        command = command.Normalize();
        var hash = Fingerprint(command, clientId);
        return store.ExecuteAsync(async session =>
        {
            var existing = await session.FindAsync(command.OperationId, ct);
            if (existing is not null)
            {
                if (existing.ClientId != clientId || existing.RequestHash != hash)
                    throw new OperationConflictException();
                return new IntakeResult(existing.Receipt, false);
            }
            var region = await session.FindRegionAsync(command.CountryCode, TextRules.CityKey(command.City), ct)
                ?? throw new IntakeValidationException("Выберите город из справочника обслуживаемых регионов.");
            if (!await session.IsLanguageSupportedAsync(command.Language, ct))
                throw new IntakeValidationException("Выбранный язык консультации не поддерживается.");
            var now = clock.UtcNow.ToUniversalTime();
            now = now.AddTicks(-(now.Ticks % 10));
            var candidates = await session.ReadCandidatesAsync(command.Language, now, ct);
            var nurse = nurses.Select(candidates);
            var receipt = new ConsultationReceipt(command.OperationId, now, deadlines.DueAt(now),
                nurse is null ? "Waiting" : "Assigned", nurse?.NurseId,
                nurse is null ? null : Guid.NewGuid(), region.TimeZoneId);
            session.Add(new(clientId, hash, command, region, receipt, nurse));
            return new IntakeResult(receipt, true);
        }, ct);
    }

    private static string Fingerprint(CreateConsultationCommand command, Guid clientId)
    {
        var content = new { clientId, command.CountryCode, City = TextRules.CityKey(command.City), command.Language, command.Question };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(content)));
    }
}
