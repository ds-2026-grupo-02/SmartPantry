using NSubstitute;
using Shouldly;
using SmartPantry.Despensa;
using SmartPantry.Productos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.Advertencias;

public class AdvertenciaVencimientoAppService_Tests
{
    private readonly Guid _usuarioActualId = Guid.NewGuid();
    private readonly Guid _otroUsuarioId = Guid.NewGuid();
    private readonly DateTime _fechaReferencia = new(2026, 11, 26, 14, 0, 0);

    private (AdvertenciaVencimientoAppService Service, List<AdvertenciaVencimiento> Store) CrearServicio(
        List<AdvertenciaVencimiento>? iniciales = null,
        List<ItemDespensa>? items = null,
        List<Producto>? productos = null)
    {
        var store = iniciales ?? new List<AdvertenciaVencimiento>();
        var itemsStore = items ?? new List<ItemDespensa>();
        var productosStore = productos ?? new List<Producto>();

        var repo = Substitute.For<IRepository<AdvertenciaVencimiento, Guid>>();
        var itemRepo = Substitute.For<IRepository<ItemDespensa, Guid>>();
        var productoRepo = Substitute.For<IRepository<Producto, Guid>>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(_usuarioActualId);

        var clock = Substitute.For<IClock>();
        clock.Now.Returns(_fechaReferencia);

        var asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
        asyncExecuter.ToListAsync(Arg.Any<IQueryable<AdvertenciaVencimiento>>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<AdvertenciaVencimiento>>().ToList()));
        asyncExecuter.ToListAsync(Arg.Any<IQueryable<ItemDespensa>>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<ItemDespensa>>().ToList()));
        asyncExecuter.ToListAsync(Arg.Any<IQueryable<Producto>>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<Producto>>().ToList()));

        repo.GetQueryableAsync().Returns(call => Task.FromResult(store.AsQueryable()));
        repo.FindAsync(Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var id = call.Arg<Guid>();
                return Task.FromResult(store.FirstOrDefault(x => x.Id == id));
            });
        repo.UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<AdvertenciaVencimiento>()));

        itemRepo.GetQueryableAsync().Returns(call => Task.FromResult(itemsStore.AsQueryable()));
        productoRepo.GetQueryableAsync().Returns(call => Task.FromResult(productosStore.AsQueryable()));

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(ICurrentUser)).Returns(currentUser);
        serviceProvider.GetService(typeof(IClock)).Returns(clock);
        serviceProvider.GetService(typeof(IAsyncQueryableExecuter)).Returns(asyncExecuter);

        var service = new AdvertenciaVencimientoAppService(repo, itemRepo, productoRepo)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(serviceProvider)
        };

        return (service, store);
    }

    [Fact]
    public async Task Deberia_Listar_Solo_Advertencias_Activas_Del_Usuario_Actual()
    {
        var producto = new Producto(Guid.NewGuid(), "Leche", "Milk", "123456");
        var itemActivo = new ItemDespensa(Guid.NewGuid(), _usuarioActualId, producto.Id, _fechaReferencia.AddDays(1));

        var activaPropia = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioActualId, itemActivo.Id, "VencimientoProximo", _fechaReferencia.AddDays(1));

        var inactivaPropia = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioActualId, Guid.NewGuid(), "VencimientoProximo", _fechaReferencia.AddDays(2));
        inactivaPropia.Desactivar();

        var activaDeOtroUsuario = new AdvertenciaVencimiento(
            Guid.NewGuid(), _otroUsuarioId, Guid.NewGuid(), "VencimientoProximo", _fechaReferencia.AddDays(1));

        var (service, _) = CrearServicio(
            new List<AdvertenciaVencimiento> { activaPropia, inactivaPropia, activaDeOtroUsuario },
            new List<ItemDespensa> { itemActivo },
            new List<Producto> { producto });

        var resultado = await service.GetActivasAsync();

        resultado.Items.Count.ShouldBe(1);
        var dto = resultado.Items.Single();
        dto.Id.ShouldBe(activaPropia.Id);
        dto.ProductoId.ShouldBe(producto.Id);
        dto.NombreProductoEs.ShouldBe("Leche");
        dto.NombreProductoEn.ShouldBe("Milk");
        dto.EstadoVencimiento.ShouldBe(EstadoVencimiento.ProximoAVencer);
    }

    [Fact]
    public async Task GetActivasAsync_Deberia_Desactivar_Y_Omitir_Advertencias_De_Items_Eliminados_O_Consumidos()
    {
        var producto = new Producto(Guid.NewGuid(), "Yogur", "Yogurt", "999999");
        var itemConsumido = new ItemDespensa(Guid.NewGuid(), _usuarioActualId, producto.Id, _fechaReferencia.AddDays(1));
        itemConsumido.MarcarComoConsumido();

        var advEliminado = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioActualId, Guid.NewGuid(), "VencimientoProximo", _fechaReferencia.AddDays(1));
        var advConsumido = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioActualId, itemConsumido.Id, "VencimientoProximo", _fechaReferencia.AddDays(1));

        var (service, _) = CrearServicio(
            new List<AdvertenciaVencimiento> { advEliminado, advConsumido },
            new List<ItemDespensa> { itemConsumido },
            new List<Producto> { producto });

        var resultado = await service.GetActivasAsync();

        resultado.Items.ShouldBeEmpty();
        advEliminado.EsActiva.ShouldBeFalse();
        advConsumido.EsActiva.ShouldBeFalse();
    }

    [Fact]
    public async Task Deberia_Marcar_Como_Vista_Advertencia_Propia()
    {
        var advertenciaPropia = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioActualId, Guid.NewGuid(), "VencimientoProximo", _fechaReferencia.AddDays(1));

        var (service, _) = CrearServicio(new List<AdvertenciaVencimiento> { advertenciaPropia });

        await service.MarcarComoVistaAsync(advertenciaPropia.Id);

        advertenciaPropia.EsActiva.ShouldBeFalse();
        advertenciaPropia.DescartadaPorUsuario.ShouldBeTrue();
    }

    [Fact]
    public async Task Deberia_Lanzar_Excepcion_Al_Intentar_Marcar_Advertencia_De_Otro_Usuario()
    {
        var advertenciaAjena = new AdvertenciaVencimiento(
            Guid.NewGuid(), _otroUsuarioId, Guid.NewGuid(), "VencimientoProximo", _fechaReferencia.AddDays(1));

        var (service, _) = CrearServicio(new List<AdvertenciaVencimiento> { advertenciaAjena });

        await Should.ThrowAsync<EntityNotFoundException>(() =>
            service.MarcarComoVistaAsync(advertenciaAjena.Id));

        advertenciaAjena.EsActiva.ShouldBeTrue();
    }
}