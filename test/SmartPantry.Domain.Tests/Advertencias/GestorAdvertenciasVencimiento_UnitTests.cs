using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using SmartPantry.Despensa;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Xunit;

namespace SmartPantry.Advertencias;

public class GestorAdvertenciasVencimiento_UnitTests
{
    private readonly IRepository<ItemDespensa, Guid> _itemRepo = Substitute.For<IRepository<ItemDespensa, Guid>>();
    private readonly IRepository<AdvertenciaVencimiento, Guid> _advertenciaRepo = Substitute.For<IRepository<AdvertenciaVencimiento, Guid>>();
    private readonly IClock _clock = Substitute.For<IClock>();
    private readonly IAsyncQueryableExecuter _asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
    private readonly DateTime _now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    public GestorAdvertenciasVencimiento_UnitTests()
    {
        _clock.Now.Returns(_now);
    }

    private GestorAdvertenciasVencimiento CrearGestor(List<AdvertenciaVencimiento>? advertenciasIniciales = null)
    {
        var advertencias = advertenciasIniciales ?? new List<AdvertenciaVencimiento>();

        _advertenciaRepo.GetQueryableAsync()
            .Returns(Task.FromResult(advertencias.AsQueryable()));

        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<AdvertenciaVencimiento>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<AdvertenciaVencimiento>>().FirstOrDefault()));

        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<AdvertenciaVencimiento>>(), Arg.Any<Expression<Func<AdvertenciaVencimiento, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var q = call.Arg<IQueryable<AdvertenciaVencimiento>>();
                var p = call.Arg<Expression<Func<AdvertenciaVencimiento, bool>>>().Compile();
                return Task.FromResult(q.FirstOrDefault(p));
            });

        _advertenciaRepo.AsyncExecuter.Returns(_asyncExecuter);

        _advertenciaRepo.InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var a = call.Arg<AdvertenciaVencimiento>();
                advertencias.Add(a);
                return Task.FromResult(a);
            });

        _advertenciaRepo.UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<AdvertenciaVencimiento>()));

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IGuidGenerator)).Returns(SimpleGuidGenerator.Instance);
        serviceProvider.GetService(typeof(IClock)).Returns(_clock);

        return new GestorAdvertenciasVencimiento(_itemRepo, _advertenciaRepo, _clock)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(serviceProvider)
        };
    }

    [Fact]
    public void UmbralVencimiento_Deberia_Usar_Valor_Por_Defecto()
    {
        var umbral = UmbralVencimiento.PorDefecto();
        umbral.Dias.ShouldBe(UmbralVencimiento.DiasPorDefecto);
        umbral.Dias.ShouldBe(3);
    }

    [Fact]
    public void UmbralVencimiento_Deberia_Permitir_Dias_Personalizados()
    {
        var umbral = new UmbralVencimiento(7);
        umbral.Dias.ShouldBe(7);
    }

    [Fact]
    public void UmbralVencimiento_Deberia_Lanzar_Excepcion_Si_Dias_Negativo()
    {
        var ex = Should.Throw<ArgumentOutOfRangeException>(() => new UmbralVencimiento(-1));
        ex.ParamName.ShouldBe("dias");
        ex.Message.ShouldContain("no puede ser negativo");
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Consumido_O_Sin_Fecha_Deberia_Desactivar_Advertencia_Existente()
    {
        var itemId = Guid.NewGuid();
        var itemConsumido = new ItemDespensa(itemId, Guid.NewGuid(), Guid.NewGuid(), _now.AddDays(1));
        itemConsumido.MarcarComoConsumido();

        var advertencia = new AdvertenciaVencimiento(Guid.NewGuid(), itemConsumido.UsuarioId, itemId, GestorAdvertenciasVencimiento.TipoVencimientoProximo, _now.AddDays(1));
        advertencia.EsActiva.ShouldBeTrue();

        _itemRepo.GetListAsync()
            .Returns(new List<ItemDespensa> { itemConsumido });

        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeFalse();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Dentro_Del_Umbral_Sin_Advertencia_Deberia_Crear_Nueva_Advertencia()
    {
        var itemId = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var fechaVenc = _now.AddDays(2);
        var item = new ItemDespensa(itemId, usuarioId, Guid.NewGuid(), fechaVenc);

        _itemRepo.GetListAsync()
            .Returns(new List<ItemDespensa> { item });

        var gestor = CrearGestor(new List<AdvertenciaVencimiento>());

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.Received(1).InsertAsync(Arg.Is<AdvertenciaVencimiento>(a =>
            a.ItemDespensaId == itemId &&
            a.UsuarioId == usuarioId &&
            a.FechaVencimiento == fechaVenc &&
            a.EsActiva == true
        ), autoSave: true);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Dentro_Del_Umbral_Con_Advertencia_Inactiva_Deberia_Reactivarla()
    {
        var itemId = Guid.NewGuid();
        var fechaVenc = _now.AddDays(1);
        var item = new ItemDespensa(itemId, Guid.NewGuid(), Guid.NewGuid(), fechaVenc);

        var advertencia = new AdvertenciaVencimiento(Guid.NewGuid(), item.UsuarioId, itemId, GestorAdvertenciasVencimiento.TipoVencimientoProximo, fechaVenc);
        advertencia.Desactivar();
        advertencia.EsActiva.ShouldBeFalse();

        _itemRepo.GetListAsync()
            .Returns(new List<ItemDespensa> { item });

        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeTrue();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Fuera_Del_Umbral_Con_Advertencia_Activa_Deberia_Desactivarla()
    {
        var itemId = Guid.NewGuid();
        var item = new ItemDespensa(itemId, Guid.NewGuid(), Guid.NewGuid(), _now.AddDays(10)); // Fuera de umbral

        var advertencia = new AdvertenciaVencimiento(Guid.NewGuid(), item.UsuarioId, itemId, GestorAdvertenciasVencimiento.TipoVencimientoProximo, _now.AddDays(10));
        advertencia.EsActiva.ShouldBeTrue();

        _itemRepo.GetListAsync()
            .Returns(new List<ItemDespensa> { item });

        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeFalse();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
    }

    [Fact]
    public void AdvertenciaVencimiento_Entidad_Deberia_Actualizar_Fecha_Y_Estados()
    {
        var id = Guid.NewGuid();
        var usuarioId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var fecha1 = _now.AddDays(2);
        var fecha2 = _now.AddDays(5);

        var adv = new AdvertenciaVencimiento(id, usuarioId, itemId, "VencimientoProximo", fecha1);
        adv.Id.ShouldBe(id);
        adv.UsuarioId.ShouldBe(usuarioId);
        adv.ItemDespensaId.ShouldBe(itemId);
        adv.TipoAdvertencia.ShouldBe("VencimientoProximo");
        adv.FechaVencimiento.ShouldBe(fecha1);
        adv.EsActiva.ShouldBeTrue();

        adv.Desactivar();
        adv.EsActiva.ShouldBeFalse();

        adv.ActualizarFechaVencimiento(fecha2);
        adv.FechaVencimiento.ShouldBe(fecha2);

        adv.Reactivar(fecha1);
        adv.EsActiva.ShouldBeTrue();
        adv.FechaVencimiento.ShouldBe(fecha1);
    }
}
