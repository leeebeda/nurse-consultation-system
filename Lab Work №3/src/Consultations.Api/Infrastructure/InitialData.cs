using Consultations.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Consultations.Infrastructure;

public static class InitialData
{
    public static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");
    public const string Password = "study-password";

    public static async Task SeedAsync(ConsultationsDbContext db)
    {
        if (await db.Accounts.AnyAsync()) return;
        var hasher = new PasswordHasher<AccountRow>();
        foreach (var (n, login, role) in new[] { (1,"client","Client"), (2,"client2","Client"),
            (11,"nurse1","Nurse"), (12,"nurse2","Nurse"), (13,"nurse3","Nurse"), (21,"registrar","Registrar") })
        {
            var row = new AccountRow { Id = Id(n), Login = login, Role = role };
            row.PasswordHash = hasher.HashPassword(row, Password);
            db.Accounts.Add(row);
        }
        db.Clients.AddRange(new ClientRow { AccountId = Id(1) }, new ClientRow { AccountId = Id(2) });
        db.Languages.AddRange(new LanguageRow { Code = "ru", Name = "Русский" },
            new LanguageRow { Code = "en", Name = "English" }, new LanguageRow { Code = "de", Name = "Deutsch" });
        foreach (var n in new[] { 11,12,13 })
            db.Nurses.Add(new NurseRow { AccountId = Id(n), DisplayName = $"Медсестра {n-10}" });
        db.NurseLanguages.AddRange(new NurseLanguageRow { NurseId = Id(11), LanguageCode = "ru" },
            new NurseLanguageRow { NurseId = Id(12), LanguageCode = "ru" },
            new NurseLanguageRow { NurseId = Id(13), LanguageCode = "en" });
        foreach (var n in new[] { 11,12,13 })
            db.NurseShifts.Add(new NurseShiftRow { Id = Id(n+100), NurseId = Id(n), StartedAt = new(2026,1,1,0,0,0,DateTimeKind.Utc) });
        foreach (var (n,country,city,zone) in new[] { (31,"RU","Пермь","Asia/Yekaterinburg"),
            (32,"DE","Berlin","Europe/Berlin"), (33,"US","New York","America/New_York") })
            db.Regions.Add(new RegionRow { Id = Id(n), CountryCode = country, City = city,
                CityKey = TextRules.CityKey(city), TimeZoneId = zone });
        await db.SaveChangesAsync();
    }
}
