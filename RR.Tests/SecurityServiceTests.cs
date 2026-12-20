using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RR.Common.IntermediateModels;
using RR.Data;
using RR.Data.DataBaseObjects;
using RR.Data.Repository;
using RR.Service.Services;
using RR.Settings;

namespace RR.Tests;

public class SecurityServiceTests
{
    [Test]
    public async Task Login_IssuesValidatedTokensWithOrWithoutRoles_AndResolvesTheUser()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentityCore<UserDBO>().AddRoles<RoleDBO>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UserDBO>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<RoleDBO>>();
        var user = new UserDBO { Id = "login-user", ShortId = 1, Email = "user@example.test", UserName = "user@example.test" };
        Assert.That((await users.CreateAsync(user, "Password123!")).Succeeded, Is.True);
        Assert.That((await roles.CreateAsync(new RoleDBO { Name = "User" })).Succeeded, Is.True);
        Assert.That((await users.AddToRoleAsync(user, "User")).Succeeded, Is.True);

        var settings = new JWTSettings
        {
            Key = "test-signing-key-with-at-least-32-bytes",
            Issuer = "test-issuer",
            Audience = "test-audience",
            SlidingExpirationInDays = 1
        };
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var repository = new UserRepository(users, roles);
        var service = new SecurityService(Options.Create(settings), accessor, repository, null!);
        var credentials = new Login { Email = "user@example.test", Password = "Password123!" };
        var validation = new TokenValidationParameters
        {
            ValidIssuer = settings.Issuer,
            ValidAudience = settings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true
        };
        var handler = new JwtSecurityTokenHandler();
        var token = await service.LoginAsync(credentials);
        accessor.HttpContext.User = handler.ValidateToken(token, validation, out _);
        Assert.That(accessor.HttpContext.User.IsInRole("User"), Is.True);
        Assert.That((await service.GetUserAsync()).Id, Is.EqualTo(user.Id));

        Assert.That((await users.RemoveFromRoleAsync(user, "User")).Succeeded, Is.True);
        token = await service.LoginAsync(credentials);
        accessor.HttpContext.User = handler.ValidateToken(token, validation, out _);
        Assert.That(accessor.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), Is.EqualTo(user.Id));
        Assert.That(accessor.HttpContext.User.IsInRole("User"), Is.False);
        credentials.Password = "wrong-password";
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await service.LoginAsync(credentials));
        accessor.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await service.GetUserAsync());

    }
}
