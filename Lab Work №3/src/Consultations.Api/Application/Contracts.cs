using Consultations.Domain;

namespace Consultations.Application;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public interface IIntakeStore
{
    Task<T> ExecuteAsync<T>(Func<IIntakeSession, Task<T>> action, CancellationToken ct);
}

public interface IIntakeSession
{
    Task<StoredConsultation?> FindAsync(Guid operationId, CancellationToken ct);
    Task<Region?> FindRegionAsync(string countryCode, string cityKey, CancellationToken ct);
    Task<bool> IsLanguageSupportedAsync(string language, CancellationToken ct);
    Task<IReadOnlyList<NurseCandidate>> ReadCandidatesAsync(string language, DateTimeOffset at, CancellationToken ct);
    void Add(NewConsultation consultation);
}

public interface IClientAccess
{
    Task<bool> CanCreateAsync(Guid accountId, CancellationToken ct);
}

public sealed record LoginAccount(Guid Id, string Login, string PasswordHash, string Role);

public interface IAccountReader
{
    Task<LoginAccount?> FindByLoginAsync(string login, CancellationToken ct);
}
