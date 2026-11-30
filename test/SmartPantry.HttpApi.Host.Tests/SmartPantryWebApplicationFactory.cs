using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using SmartPantry.CatalogoExterno;
using SmartPantry.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.FeatureManagement;
using Volo.Abp.PermissionManagement;
using Volo.Abp.Security.Claims;
using Volo.Abp.Uow;

namespace SmartPantry.HttpApi.Host.Tests;

public class SmartPantryWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string SchemeName = "TestScheme";
    public const string UserIdHeader = "X-Test-UserId";
    public const string PermissionsHeader = "X-Test-Permissions";
    public const string PermissionClaimType = "permission";

    private readonly SqliteConnection _connection;

    private static void EnsureLibsFolderExists()
    {
        var roots = new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };

        foreach (var root in roots)
        {
            Directory.CreateDirectory(Path.Combine(root, "wwwroot", "libs"));

            var dir = new DirectoryInfo(root);
            while (dir != null)
            {
                var hostDir = Path.Combine(dir.FullName, "src", "SmartPantry.HttpApi.Host");
                if (Directory.Exists(hostDir))
                {
                    Directory.CreateDirectory(Path.Combine(hostDir, "wwwroot", "libs"));
                    Directory.CreateDirectory(Path.Combine(hostDir, "bin", "Release", "net10.0", "wwwroot", "libs"));
                    Directory.CreateDirectory(Path.Combine(hostDir, "bin", "Debug", "net10.0", "wwwroot", "libs"));
                }
                dir = dir.Parent;
            }
        }
    }


    public SmartPantryWebApplicationFactory()
    {
        EnsureLibsFolderExists();

        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var dbOptions = new DbContextOptionsBuilder<SmartPantryDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var dbContext = new SmartPantryDbContext(dbOptions);
        dbContext.Database.EnsureCreated();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.Configure<FeatureManagementOptions>(options =>
            {
                options.SaveStaticFeaturesToDatabase = false;
                options.IsDynamicFeatureStoreEnabled = false;
            });

            services.Configure<PermissionManagementOptions>(options =>
            {
                options.SaveStaticPermissionsToDatabase = false;
                options.IsDynamicPermissionStoreEnabled = false;
            });

            services.AddAlwaysDisableUnitOfWorkTransaction();

            services.Configure<AbpDbConnectionOptions>(options =>
            {
                options.ConnectionStrings.Default = _connection.ConnectionString;
            });

            services.Configure<AbpDbContextOptions>(options =>
            {
                options.Configure(ctx =>
                {
                    ctx.DbContextOptions.UseSqlite(_connection);
                });
            });

            services.RemoveAll<DbContextOptions<SmartPantryDbContext>>();
            services.AddSingleton(_ =>
            {
                var optionsBuilder = new DbContextOptionsBuilder<SmartPantryDbContext>();
                optionsBuilder.UseSqlite(_connection);
                return optionsBuilder.Options;
            });

            services.RemoveAll<IExternalProductCatalogClient>();
            services.AddSingleton(_ => Substitute.For<IExternalProductCatalogClient>());

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = SchemeName;
                options.DefaultChallengeScheme = SchemeName;
                options.DefaultForbidScheme = SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(SchemeName, _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _connection.Dispose();
        }
        base.Dispose(disposing);
    }

    public sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserIdHeader, out var userIdValues))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var userId = userIdValues.ToString().Trim();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId),
                new(AbpClaimTypes.UserId, userId),
                new(ClaimTypes.Name, $"test-user-{userId}")
            };

            if (Request.Headers.TryGetValue(PermissionsHeader, out var permsValues))
            {
                var perms = permsValues.ToString()
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                foreach (var perm in perms)
                {
                    claims.Add(new Claim(PermissionClaimType, perm));
                }
            }

            var identity = new ClaimsIdentity(claims, authenticationType: SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);

            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}