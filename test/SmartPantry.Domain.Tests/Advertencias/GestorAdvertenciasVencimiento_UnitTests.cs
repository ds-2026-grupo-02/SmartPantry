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

        _advertenciaRepo.GetListAsync(
                Arg.Any<Expression<Func<AdvertenciaVencimiento, bool>>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var p = call.Arg<Expression<Func<AdvertenciaVencimiento, bool>>>().Compile();
                return Task.FromResult(advertencias.Where(p).ToList());
            });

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
    public async Task ProcessExpirationsAsync_Item_Consumido_Deberia_Desactivar_Advertencia_Existente()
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

    // ---------- Casos límite y ramas adicionales ----------

    private AdvertenciaVencimiento AdvertenciaPara(ItemDespensa item, DateTime? fecha, bool activa = true)
    {
        var advertencia = new AdvertenciaVencimiento(
            Guid.NewGuid(),
            item.UsuarioId,
            item.Id,
            GestorAdvertenciasVencimiento.TipoVencimientoProximo,
            fecha);

        if (!activa)
        {
            advertencia.Desactivar();
        }

        return advertencia;
    }

    private ItemDespensa ItemQueVenceEn(int dias)
    {
        return new ItemDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _now.AddDays(dias));
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Sin_Fecha_Deberia_Desactivar_Advertencia_Existente()
    {
        var itemSinFecha = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null);
        var advertencia = AdvertenciaPara(itemSinFecha, _now.AddDays(1));

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { itemSinFecha });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeFalse();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Sin_Fecha_Y_Sin_Advertencia_No_Deberia_Hacer_Nada()
    {
        var itemSinFecha = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { itemSinFecha });
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _advertenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Consumido_Con_Advertencia_Ya_Inactiva_No_Deberia_Actualizar()
    {
        var item = ItemQueVenceEn(1);
        item.MarcarComoConsumido();
        var advertencia = AdvertenciaPara(item, item.FechaVencimiento, activa: false);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)] // vence hoy: límite inferior del umbral
    [InlineData(3)] // límite superior del umbral por defecto
    public async Task ProcessExpirationsAsync_Item_En_Limites_Del_Umbral_Deberia_Crear_Advertencia(int dias)
    {
        var item = ItemQueVenceEn(dias);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.Received(1).InsertAsync(
            Arg.Is<AdvertenciaVencimiento>(a => a.ItemDespensaId == item.Id && a.EsActiva),
            autoSave: true);
    }

    [Theory]
    [InlineData(4)]  // primer día fuera del umbral
    [InlineData(-1)] // ya vencido
    public async Task ProcessExpirationsAsync_Item_Fuera_De_Limites_Sin_Advertencia_No_Deberia_Crearla(int dias)
    {
        var item = ItemQueVenceEn(dias);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _advertenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public async Task ProcessExpirationsAsync_Item_Fuera_De_Limites_Con_Advertencia_Activa_Deberia_Desactivarla(int dias)
    {
        var item = ItemQueVenceEn(dias);
        var advertencia = AdvertenciaPara(item, item.FechaVencimiento);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeFalse();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Item_Fuera_Del_Umbral_Con_Advertencia_Inactiva_No_Deberia_Actualizar()
    {
        var item = ItemQueVenceEn(10);
        var advertencia = AdvertenciaPara(item, item.FechaVencimiento, activa: false);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Con_Advertencia_Activa_Y_Misma_Fecha_Deberia_Ser_Idempotente()
    {
        var item = ItemQueVenceEn(2);
        var advertencia = AdvertenciaPara(item, item.FechaVencimiento);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);
        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeTrue();
        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _advertenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Cambio_De_Fecha_Dentro_Del_Umbral_Deberia_Actualizar_La_Advertencia_Existente()
    {
        var item = ItemQueVenceEn(1);
        var advertencia = AdvertenciaPara(item, _now.AddDays(3));

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeTrue();
        advertencia.FechaVencimiento.ShouldBe(item.FechaVencimiento);
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Advertencia_De_Otro_Tipo_No_Deberia_Reutilizarse()
    {
        var item = ItemQueVenceEn(2);
        var advertenciaOtroTipo = new AdvertenciaVencimiento(Guid.NewGuid(), item.UsuarioId, item.Id, "OtroTipo", item.FechaVencimiento);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertenciaOtroTipo });

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.Received(1).InsertAsync(
            Arg.Is<AdvertenciaVencimiento>(a => a.TipoAdvertencia == GestorAdvertenciasVencimiento.TipoVencimientoProximo),
            autoSave: true);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Sin_ReferenceDate_Deberia_Usar_Clock_Now()
    {
        var item = ItemQueVenceEn(3);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(referenceDate: null);

        _ = _clock.Received().Now;
        await _advertenciaRepo.Received(1).InsertAsync(
            Arg.Is<AdvertenciaVencimiento>(a => a.ItemDespensaId == item.Id),
            autoSave: true);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Con_ReferenceDate_Explicita_No_Deberia_Usar_Clock()
    {
        var item = ItemQueVenceEn(3);
        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor();
        _clock.ClearReceivedCalls();

        await gestor.ProcessExpirationsAsync(_now.AddDays(-10));

        _ = _clock.DidNotReceive().Now;
        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public async Task ProcessExpirationsAsync_Con_Umbral_Personalizado_Deberia_Respetar_Su_Limite(int dias, bool debeCrear)
    {
        var item = ItemQueVenceEn(dias);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(_now, new UmbralVencimiento(7));

        await _advertenciaRepo.Received(debeCrear ? 1 : 0).InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task ProcessExpirationsAsync_Con_Umbral_Cero_Solo_Deberia_Alertar_Si_Vence_Hoy(int dias, bool debeCrear)
    {
        var item = ItemQueVenceEn(dias);

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(_now, new UmbralVencimiento(0));

        await _advertenciaRepo.Received(debeCrear ? 1 : 0).InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UmbralVencimiento_Deberia_Aceptar_Cero_Dias()
    {
        var umbral = new UmbralVencimiento(0);
        umbral.Dias.ShouldBe(0);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Sin_Items_No_Deberia_Consultar_Ni_Modificar_Advertencias()
    {
        _itemRepo.GetListAsync().Returns(new List<ItemDespensa>());
        var gestor = CrearGestor();

        await gestor.ProcessExpirationsAsync(_now);

        await _advertenciaRepo.DidNotReceive().GetQueryableAsync();
        await _advertenciaRepo.DidNotReceive().InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AdvertenciaVencimiento_MarcarComoVista_Y_Cambio_De_Fecha_Deberia_Gestionar_DescartadaPorUsuario()
    {
        var fecha1 = _now.AddDays(1);
        var fecha2 = _now.AddDays(2);
        var adv = new AdvertenciaVencimiento(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "VencimientoProximo", fecha1);

        adv.DescartadaPorUsuario.ShouldBeFalse();

        adv.MarcarComoVista();
        adv.EsActiva.ShouldBeFalse();
        adv.DescartadaPorUsuario.ShouldBeTrue();

        // Actualizar con la misma fecha no resetea DescartadaPorUsuario
        adv.ActualizarFechaVencimiento(fecha1);
        adv.DescartadaPorUsuario.ShouldBeTrue();

        // Cambiar la fecha sí resetea DescartadaPorUsuario
        adv.ActualizarFechaVencimiento(fecha2);
        adv.DescartadaPorUsuario.ShouldBeFalse();
        adv.FechaVencimiento.ShouldBe(fecha2);
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Advertencia_Descartada_Por_Usuario_No_Deberia_Reactivarse_Sin_Cambio_De_Fecha()
    {
        var item = ItemQueVenceEn(1);
        var advertencia = AdvertenciaPara(item, item.FechaVencimiento);
        advertencia.MarcarComoVista();

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeFalse();
        advertencia.DescartadaPorUsuario.ShouldBeTrue();
        await _advertenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessExpirationsAsync_Advertencia_Descartada_Por_Usuario_Deberia_Reactivarse_Si_Cambia_Fecha()
    {
        var item = ItemQueVenceEn(2);
        var advertencia = AdvertenciaPara(item, _now.AddDays(1));
        advertencia.MarcarComoVista();

        _itemRepo.GetListAsync().Returns(new List<ItemDespensa> { item });
        var gestor = CrearGestor(new List<AdvertenciaVencimiento> { advertencia });

        await gestor.ProcessExpirationsAsync(_now);

        advertencia.EsActiva.ShouldBeTrue();
        advertencia.DescartadaPorUsuario.ShouldBeFalse();
        advertencia.FechaVencimiento.ShouldBe(item.FechaVencimiento);
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, autoSave: true);
    }
}