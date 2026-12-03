using NSubstitute;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.Advertencias;

public class AlertaCompatibilidadAppService_Tests
{
    private readonly Guid _usuarioActualId = Guid.NewGuid();
    private readonly Guid _otroUsuarioId = Guid.NewGuid();

    private (
        AlertaCompatibilidadAppService Service,
        List<AlertaCompatibilidadDescartada> Store,
        IRepository<AlertaCompatibilidadDescartada, Guid> Repo) CrearServicio(
        List<AlertaCompatibilidadDescartada>? iniciales = null,
        bool autenticado = true,
        Guid? usuarioId = null,
        bool simularConcurrenciaEnInsert = false)
    {
        var store = iniciales ?? new List<AlertaCompatibilidadDescartada>();
        var idEfectivo = usuarioId ?? (autenticado ? _usuarioActualId : null);

        var repo = Substitute.For<IRepository<AlertaCompatibilidadDescartada, Guid>>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(autenticado && idEfectivo.HasValue);
        currentUser.Id.Returns(idEfectivo);

        var asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();

        asyncExecuter.ToListAsync(Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<AlertaCompatibilidadDescartada>>().ToList()));
        asyncExecuter.ToListAsync(Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<AlertaCompatibilidadDescartada>>().ToList()));

        asyncExecuter.ToListAsync(Arg.Any<IQueryable<string>>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<string>>().ToList()));
        asyncExecuter.ToListAsync(Arg.Any<IQueryable<string>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<string>>().ToList()));

        asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<AlertaCompatibilidadDescartada>>().FirstOrDefault()));
        asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<AlertaCompatibilidadDescartada>>().FirstOrDefault()));
        asyncExecuter.FirstOrDefaultAsync(
                Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>(),
                Arg.Any<Expression<Func<AlertaCompatibilidadDescartada, bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var query = call.Arg<IQueryable<AlertaCompatibilidadDescartada>>();
                var predicate = call.Arg<Expression<Func<AlertaCompatibilidadDescartada, bool>>>();
                return Task.FromResult(query.FirstOrDefault(predicate));
            });

        asyncExecuter.AnyAsync(Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
                Task.FromResult(simularConcurrenciaEnInsert || call.Arg<IQueryable<AlertaCompatibilidadDescartada>>().Any()));

        asyncExecuter.AnyAsync(
                Arg.Any<IQueryable<AlertaCompatibilidadDescartada>>(),
                Arg.Any<Expression<Func<AlertaCompatibilidadDescartada, bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (simularConcurrenciaEnInsert)
                {
                    return Task.FromResult(true);
                }

                var query = call.Arg<IQueryable<AlertaCompatibilidadDescartada>>();
                var predicate = call.Arg<Expression<Func<AlertaCompatibilidadDescartada, bool>>>();
                return Task.FromResult(query.Any(predicate));
            });

        repo.FirstOrDefaultAsync(Arg.Any<Expression<Func<AlertaCompatibilidadDescartada, bool>>>())
            .Returns(call =>
            {
                var predicate = call.Arg<Expression<Func<AlertaCompatibilidadDescartada, bool>>>().Compile();
                return Task.FromResult(store.AsQueryable().FirstOrDefault(predicate));
            });

        repo.AnyAsync(Arg.Any<Expression<Func<AlertaCompatibilidadDescartada, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var predicate = call.Arg<Expression<Func<AlertaCompatibilidadDescartada, bool>>>().Compile();
                return Task.FromResult(store.AsQueryable().Any(predicate));
            });

        repo.AsyncExecuter.Returns(asyncExecuter);
        repo.GetQueryableAsync().Returns(call => Task.FromResult(store.AsQueryable()));

        var concurrenciaDisparada = false;

        repo.InsertAsync(Arg.Any<AlertaCompatibilidadDescartada>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var entidad = call.Arg<AlertaCompatibilidadDescartada>();

                if (simularConcurrenciaEnInsert && !concurrenciaDisparada)
                {
                    concurrenciaDisparada = true;

                    if (!store.Any(x => x.UsuarioId == entidad.UsuarioId && x.AlertaKey == entidad.AlertaKey))
                    {
                        store.Add(entidad);
                    }

                    throw new AbpDbConcurrencyException("Simulated unique constraint / concurrency conflict.");
                }

                if (!store.Any(x => x.UsuarioId == entidad.UsuarioId && x.AlertaKey == entidad.AlertaKey))
                {
                    store.Add(entidad);
                }

                return Task.FromResult(entidad);
            });

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(ICurrentUser)).Returns(currentUser);
        serviceProvider.GetService(typeof(IAsyncQueryableExecuter)).Returns(asyncExecuter);

        var service = new AlertaCompatibilidadAppService(repo)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(serviceProvider)
        };

        return (service, store, repo);
    }

    [Fact]
    public async Task Deberia_Retornar_Solo_Claves_Del_Usuario_Actual()
    {
        var propia1 = new AlertaCompatibilidadDescartada(Guid.NewGuid(), _usuarioActualId, "  ALERGENO:GLUTEN  ");
        var propia2 = new AlertaCompatibilidadDescartada(Guid.NewGuid(), _usuarioActualId, "incompatibilidad:lactosa");
        var ajena = new AlertaCompatibilidadDescartada(Guid.NewGuid(), _otroUsuarioId, "alergeno:gluten");

        var (service, _, _) = CrearServicio(new List<AlertaCompatibilidadDescartada> { propia1, propia2, ajena });

        var claves = await service.GetClavesDescartadasAsync();

        claves.ShouldNotBeNull();
        claves.Items.Count.ShouldBe(2);
        claves.Items.ShouldContain("alergeno:gluten");
        claves.Items.ShouldContain("incompatibilidad:lactosa");
    }

    [Fact]
    public async Task Deberia_Descartar_Alerta_Y_Normalizar_Clave()
    {
        var (service, store, _) = CrearServicio();

        await service.DescartarAsync(new DescartarAlertaCompatibilidadInput
        {
            AlertaKey = "  Alergeno:Mani  "
        });

        store.Count.ShouldBe(1);
        store.Single().UsuarioId.ShouldBe(_usuarioActualId);
        store.Single().AlertaKey.ShouldBe("alergeno:mani");
    }

    [Fact]
    public async Task Deberia_Ser_Idempotente_Si_Ya_Esta_Descartada()
    {
        var existente = new AlertaCompatibilidadDescartada(Guid.NewGuid(), _usuarioActualId, "alergeno:huevo");
        var (service, store, repo) = CrearServicio(new List<AlertaCompatibilidadDescartada> { existente });

        await service.DescartarAsync(new DescartarAlertaCompatibilidadInput
        {
            AlertaKey = "  ALERGENO:HUEVO "
        });

        await repo.DidNotReceive().InsertAsync(
            Arg.Any<AlertaCompatibilidadDescartada>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());

        store.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Deberia_Manejar_Concurrencia_Sin_Duplicar()
    {
        var (service, store, _) = CrearServicio(simularConcurrenciaEnInsert: true);

        await Should.NotThrowAsync(() =>
            service.DescartarAsync(new DescartarAlertaCompatibilidadInput
            {
                AlertaKey = "alergeno:soja"
            }));

        store.Count.ShouldBeLessThanOrEqualTo(1);
    }

    [Fact]
    public async Task Deberia_Permitir_Misma_Clave_A_Usuarios_Distintos()
    {
        var delOtro = new AlertaCompatibilidadDescartada(Guid.NewGuid(), _otroUsuarioId, "alergeno:pescado");
        var (service, store, _) = CrearServicio(new List<AlertaCompatibilidadDescartada> { delOtro });

        await service.DescartarAsync(new DescartarAlertaCompatibilidadInput
        {
            AlertaKey = "alergeno:pescado"
        });

        store.Count.ShouldBe(2);
        store.Count(x => x.AlertaKey == "alergeno:pescado").ShouldBe(2);
    }

    [Fact]
    public async Task Deberia_Rechazar_Usuario_No_Autenticado()
    {
        var (service, _, _) = CrearServicio(autenticado: false);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            service.DescartarAsync(new DescartarAlertaCompatibilidadInput { AlertaKey = "alergeno:gluten" }));
    }
}