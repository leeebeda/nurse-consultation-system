using System.Data;
using Consultations.Application;
using Consultations.Domain;
using Microsoft.EntityFrameworkCore;

namespace Consultations.Infrastructure;

public sealed class IntakeStore(ConsultationsDbContext db) : IIntakeStore, IIntakeSession
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<T> ExecuteAsync<T>(Func<IIntakeSession, Task<T>> action, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var isolation = db.Database.IsNpgsql() ? IsolationLevel.ReadCommitted : IsolationLevel.Serializable;
            await using var tx = await db.Database.BeginTransactionAsync(isolation, ct);
            try
            {
                if (db.Database.IsNpgsql())
                    await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(318005)", ct);
                var result = await action(this);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
            finally { db.ChangeTracker.Clear(); }
        }
        finally { Gate.Release(); }
    }

    public async Task<StoredConsultation?> FindAsync(Guid operationId, CancellationToken ct)
    {
        var row = await db.Consultations.AsNoTracking().Include(x => x.Assignments)
            .SingleOrDefaultAsync(x => x.Id == operationId, ct);
        if (row is null) return null;
        var zone = await db.Regions.Where(x => x.Id == row.RegionId).Select(x => x.TimeZoneId).SingleAsync(ct);
        var assignment = row.Assignments.SingleOrDefault(x => x.EndedAt is null);
        return new(row.ClientId, row.RequestHash, new(row.Id, Utc(row.CreatedAt), Utc(row.FirstReplyDueAt),
            row.Status, assignment?.NurseId, assignment?.Id, zone));
    }

    public async Task<Region?> FindRegionAsync(string countryCode, string cityKey, CancellationToken ct) =>
        await db.Regions.AsNoTracking().Where(x => x.CountryCode == countryCode && x.CityKey == cityKey)
            .Select(x => new Region(x.Id, x.TimeZoneId)).SingleOrDefaultAsync(ct);

    public Task<bool> IsLanguageSupportedAsync(string language, CancellationToken ct) =>
        db.Languages.AnyAsync(x => x.Code == language, ct);

    public async Task<IReadOnlyList<NurseCandidate>> ReadCandidatesAsync(string language, DateTimeOffset at, CancellationToken ct) =>
        await (from shift in db.NurseShifts.AsNoTracking()
               join skill in db.NurseLanguages on shift.NurseId equals skill.NurseId
               where shift.EndedAt == null && shift.StartedAt <= at.UtcDateTime && skill.LanguageCode == language
               select new NurseCandidate(shift.NurseId, shift.Id,
                   db.Assignments.Count(a => a.NurseId == shift.NurseId && a.EndedAt == null))).ToListAsync(ct);

    public void Add(NewConsultation value)
    {
        var r = value.Receipt;
        var row = new ConsultationRow
        {
            Id = r.Id, ClientId = value.ClientId, RegionId = value.Region.Id,
            LanguageCode = value.Command.Language, RequestHash = value.RequestHash, Status = r.Status,
            CreatedAt = r.CreatedAt.UtcDateTime, FirstReplyDueAt = r.FirstReplyDueAt.UtcDateTime,
            Messages = [new MessageRow { Id = Guid.NewGuid(), ConsultationId = r.Id, AuthorId = value.ClientId,
                CreatedAt = r.CreatedAt.UtcDateTime, Text = value.Command.Question }]
        };
        if (value.Nurse is not null)
            row.Assignments.Add(new AssignmentRow { Id = r.AssignmentId!.Value, ConsultationId = r.Id,
                NurseId = value.Nurse.NurseId, ShiftId = value.Nurse.ShiftId, AssignedAt = r.CreatedAt.UtcDateTime });
        db.Consultations.Add(row);
    }

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
