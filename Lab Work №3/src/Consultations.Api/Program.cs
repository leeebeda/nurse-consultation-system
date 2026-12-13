using Consultations.Application;
using Consultations.Domain;
using Consultations.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.RespectRequiredConstructorParameters = true);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "Consultations.Session";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
builder.Services.AddDbContext<ConsultationsDbContext>((services, options) => options.UseNpgsql(
    services.GetRequiredService<IConfiguration>().GetConnectionString("Database")));
builder.Services.AddScoped<IIntakeStore, IntakeStore>();
builder.Services.AddScoped<IClientAccess, AccessControl>();
builder.Services.AddScoped<IAccountReader, AccountReader>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<INurseSelectionPolicy, LeastLoadedNursePolicy>();
builder.Services.AddSingleton<FirstReplyPolicy>();
builder.Services.AddScoped<ConsultationService>();
var app = builder.Build();
if (app.Configuration.GetValue<bool>("Database:Initialize"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ConsultationsDbContext>();
    await db.Database.EnsureCreatedAsync();
    await InitialData.SeedAsync(db);
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
public partial class Program;
