using Consultations.Application;
using Microsoft.EntityFrameworkCore;

namespace Consultations.Infrastructure;

public sealed class AccessControl(ConsultationsDbContext db) : IClientAccess
{
    public Task<bool> CanCreateAsync(Guid accountId, CancellationToken ct) =>
        db.Clients.AsNoTracking().AnyAsync(x => x.AccountId == accountId, ct);
}

public sealed class AccountReader(ConsultationsDbContext db) : IAccountReader
{
    public Task<LoginAccount?> FindByLoginAsync(string login, CancellationToken ct) =>
        db.Accounts.AsNoTracking().Where(x => x.Login == login)
            .Select(x => new LoginAccount(x.Id, x.Login, x.PasswordHash, x.Role)).SingleOrDefaultAsync(ct);
}
