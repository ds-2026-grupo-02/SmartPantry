using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using SmartPantry.Advertencias;
using SmartPantry.Productos;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.Despensa;

/// <summary>
/// Cubre las operaciones de DespensaAppService que no ejercitan Vencimiento_Tests ni NotasPrivadas_Tests:
/// listado de consumidos, alta con advertencia RF-12, marcar consumido, borrado y notas privadas.
/// </summary>
public class DespensaAppService_Tests
{
    private readonly Guid _usuarioId = Guid.NewGuid();
    private readonly Guid _otroUsuarioId = Guid.NewGuid();
    private readonly Guid _productoId = Guid.NewGuid();
    private readonly DateTime _hoy = new(2026, 11, 29, 10, 0, 0);

    private readonly List<ItemDespensa> _items = new();
    private readonly List<NotaPrivadaDespensa> _notas = new();
    private readonly List<AdvertenciaVencimiento> _advertencias = new();

    private readonly IRepository<ItemDespensa, Guid> _itemRepo = Substitute.For<IRepository<ItemDespensa, Guid>>();
    private readonly IRepository<Producto, Guid> _productoRepo = Substitute.For<IRepository<Producto, Guid>>();
    private readonly IRepository<NotaPrivadaDespensa, Guid> _notaRepo = Substitute.For<IRepository<NotaPrivadaDespensa, Guid>>();
    private readonly IRepository<AdvertenciaVencimiento, Guid> _advertenciaRepo = Substitute.For<IRepository<AdvertenciaVencimiento, Guid>>();
    private readonly IEvaluadorAdvertenciasAlimentarias _evaluador = Substitute.For<IEvaluadorAdvertenciasAlimentarias>();

    private readonly Producto _producto;

    public DespensaAppService_Tests()
    {
        _producto = new Producto(
            _productoId, "Leche", "Milk", "7790001234567",
            cantidad: "1 L", ingredientes: "Leche entera", alergenos: "Leche");

        // Sin proveedores async, el executer de ABP evalúa las consultas en memoria (LINQ to Objects).
        var asyncExecuter = new AsyncQueryableExecuter(Array.Empty<IAsyncQueryableProvider>());

        _itemRepo.GetQueryableAsync().Returns(_ => Task.FromResult(_items.AsQueryable()));
        _itemRepo.FindAsync(Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_items.FirstOrDefault(x => x.Id == call.Arg<Guid>())));
        _itemRepo.InsertAsync(Arg.Any<ItemDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var item = call.Arg<ItemDespensa>();
                _items.Add(item);
                return Task.FromResult(item);
            });
        _itemRepo.UpdateAsync(Arg.Any<ItemDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<ItemDespensa>()));

        _productoRepo.GetAsync(_productoId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_producto));
        _productoRepo.FindAsync(_productoId, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Producto?>(_producto));
        _productoRepo.GetListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Producto, bool>>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var predicate = call.Arg<System.Linq.Expressions.Expression<Func<Producto, bool>>>().Compile();
                var disponibles = new[] { _producto }.Where(predicate).ToList();
                return Task.FromResult(disponibles);
            });

        _notaRepo.GetQueryableAsync().Returns(_ => Task.FromResult(_notas.AsQueryable()));
        _notaRepo.AsyncExecuter.Returns(asyncExecuter);
        _notaRepo.UpdateAsync(Arg.Any<NotaPrivadaDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<NotaPrivadaDespensa>()));

        _advertenciaRepo.GetQueryableAsync().Returns(_ => Task.FromResult(_advertencias.AsQueryable()));
        _advertenciaRepo.AsyncExecuter.Returns(asyncExecuter);
        _advertenciaRepo.GetListAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<AdvertenciaVencimiento, bool>>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var predicate = call.Arg<System.Linq.Expressions.Expression<Func<AdvertenciaVencimiento, bool>>>().Compile();
                return Task.FromResult(_advertencias.Where(predicate).ToList());
            });
        _advertenciaRepo.InsertAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var adv = call.Arg<AdvertenciaVencimiento>();
                _advertencias.Add(adv);
                return Task.FromResult(adv);
            });
        _advertenciaRepo.UpdateAsync(Arg.Any<AdvertenciaVencimiento>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<AdvertenciaVencimiento>()));

        _evaluador.EvaluarAsync(Arg.Any<string?>(), Arg.Any<string?>())
            .Returns(new AdvertenciaAlimentariaDto
            {
                Estado = EstadoAdvertenciaAlimentaria.ConAdvertencias,
                DebeMostrarAlerta = true
            });
        _evaluador.EvaluarLoteAsync(
                Arg.Any<IEnumerable<(Guid ProductoId, string? Ingredientes, string? Alergenos)>>())
            .Returns(call =>
            {
                var productos = call.Arg<IEnumerable<(Guid ProductoId, string? Ingredientes, string? Alergenos)>>();
                var dict = productos
                    .Select(p => p.ProductoId)
                    .Distinct()
                    .ToDictionary(
                        id => id,
                        _ => new AdvertenciaAlimentariaDto
                        {
                            Estado = EstadoAdvertenciaAlimentaria.ConAdvertencias,
                            DebeMostrarAlerta = true
                        });
                return Task.FromResult(dict);
            });
    }

    private DespensaAppService CrearServicio()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(_usuarioId);
        currentUser.IsAuthenticated.Returns(true);

        var clock = Substitute.For<IClock>();
        clock.Now.Returns(_hoy);

        var guidGenerator = Substitute.For<IGuidGenerator>();
        guidGenerator.Create().Returns(_ => Guid.NewGuid());

        var objectMapper = Substitute.For<IObjectMapper>();
        objectMapper.Map<ItemDespensa, DespensaDto>(Arg.Any<ItemDespensa>())
            .Returns(call =>
            {
                var src = call.Arg<ItemDespensa>();
                return new DespensaDto
                {
                    Id = src.Id,
                    UsuarioId = src.UsuarioId,
                    ProductoId = src.ProductoId,
                    FechaVencimiento = src.FechaVencimiento,
                    EsConsumido = src.EsConsumido
                };
            });

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(ICurrentUser)).Returns(currentUser);
        serviceProvider.GetService(typeof(IClock)).Returns(clock);
        serviceProvider.GetService(typeof(IGuidGenerator)).Returns(guidGenerator);
        serviceProvider.GetService(typeof(IObjectMapper)).Returns(objectMapper);
        serviceProvider.GetService(typeof(IAsyncQueryableExecuter))
            .Returns(new AsyncQueryableExecuter(Array.Empty<IAsyncQueryableProvider>()));

        var lazyProvider = new AbpLazyServiceProvider(serviceProvider);
        var gestorAdvertencias = new GestorAdvertenciasVencimiento(_itemRepo, _advertenciaRepo, clock)
        {
            LazyServiceProvider = lazyProvider
        };

        return new DespensaAppService(_itemRepo, _productoRepo, _notaRepo, _evaluador, gestorAdvertencias)
        {
            LazyServiceProvider = lazyProvider
        };
    }

    private ItemDespensa AgregarItem(Guid usuarioId, bool consumido = false, Guid? productoId = null, DateTime? vence = null)
    {
        var item = new ItemDespensa(Guid.NewGuid(), usuarioId, productoId ?? _productoId, vence ?? _hoy.AddDays(10));
        if (consumido)
        {
            item.MarcarComoConsumido();
        }

        _items.Add(item);
        return item;
    }

    private NotaPrivadaDespensa AgregarNota(Guid itemId, Guid usuarioId, string contenido = "Nota existente")
    {
        var nota = new NotaPrivadaDespensa(Guid.NewGuid(), itemId, usuarioId, contenido);
        _notas.Add(nota);
        return nota;
    }

    // ---------- GetListAsync ----------

    [Fact]
    public async Task GetListAsync_SoloConsumidos_Deberia_Devolver_Solo_Consumidos_Del_Usuario()
    {
        var consumido = AgregarItem(_usuarioId, consumido: true);
        AgregarItem(_usuarioId, consumido: false);
        AgregarItem(_otroUsuarioId, consumido: true);

        var resultado = await CrearServicio().GetListAsync(new GetDespensaListInput { SoloConsumidos = true });

        resultado.TotalCount.ShouldBe(1);
        resultado.Items.Count.ShouldBe(1);
        resultado.Items[0].Id.ShouldBe(consumido.Id);
        resultado.Items[0].EsConsumido.ShouldBeTrue();
        resultado.Items[0].NombreProductoEs.ShouldBe("Leche");
        await _evaluador.DidNotReceive().EvaluarLoteAsync(
            Arg.Any<IEnumerable<(Guid ProductoId, string? Ingredientes, string? Alergenos)>>());
    }

    [Fact]
    public async Task GetListAsync_Deberia_Paginar_Y_Tolerar_Producto_Inexistente()
    {
        var itemSinProducto = new ItemDespensa(Guid.NewGuid(), _usuarioId, Guid.NewGuid(), _hoy.AddDays(1));
        _items.Add(itemSinProducto);
        AgregarItem(_usuarioId, vence: _hoy.AddDays(5));
        AgregarItem(_usuarioId, vence: _hoy.AddDays(10));

        var resultado = await CrearServicio().GetListAsync(new GetDespensaListInput
        {
            SkipCount = 0,
            MaxResultCount = 2
        });

        resultado.TotalCount.ShouldBe(3);
        resultado.Items.Count.ShouldBe(2);
        resultado.Items[0].NombreProductoEs.ShouldBeNull();
        resultado.Items[0].CantidadProducto.ShouldBeNull();
        resultado.Items[0].Advertencia.ShouldBeNull();
        resultado.Items[1].NombreProductoEs.ShouldBe("Leche");
        resultado.Items[1].Advertencia.ShouldNotBeNull();
        resultado.Items[1].Advertencia!.DebeMostrarAlerta.ShouldBeTrue();

        // Debe cargar los productos en lote sin caer en N+1
        await _productoRepo.DidNotReceive().FindAsync(Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _productoRepo.Received(1).GetListAsync(
            Arg.Any<System.Linq.Expressions.Expression<Func<Producto, bool>>>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
        await _evaluador.Received(1).EvaluarLoteAsync(
            Arg.Any<IEnumerable<(Guid ProductoId, string? Ingredientes, string? Alergenos)>>());
    }

    [Fact]
    public async Task GetListAsync_Deberia_Ordenar_Deterministamente_Por_FechaVencimiento_Con_SinFecha_Al_Final()
    {
        var sinFecha = new ItemDespensa(Guid.NewGuid(), _usuarioId, _productoId, null);
        var venceLejos = new ItemDespensa(Guid.NewGuid(), _usuarioId, _productoId, _hoy.AddDays(20));
        var vencePronto = new ItemDespensa(Guid.NewGuid(), _usuarioId, _productoId, _hoy.AddDays(2));
        _items.AddRange(new[] { sinFecha, venceLejos, vencePronto });

        var resultado = await CrearServicio().GetListAsync(new GetDespensaListInput
        {
            SkipCount = 0,
            MaxResultCount = 10
        });

        resultado.Items.Select(x => x.Id).ShouldBe(new[] { vencePronto.Id, venceLejos.Id, sinFecha.Id });
    }

    // ---------- CreateAsync ----------

    [Fact]
    public async Task CreateAsync_Deberia_Insertar_Item_Del_Usuario_Y_Adjuntar_Advertencia_RF12()
    {
        var resultado = await CrearServicio().CreateAsync(new CreateDespensaDto
        {
            ProductoId = _productoId,
            FechaVencimiento = _hoy.AddDays(30)
        });

        resultado.UsuarioId.ShouldBe(_usuarioId);
        resultado.NombreProductoEs.ShouldBe("Leche");
        resultado.NombreProductoEn.ShouldBe("Milk");
        resultado.CantidadProducto.ShouldBe("1 L");
        resultado.EstadoVencimiento.ShouldBe(EstadoVencimiento.Vigente);
        resultado.Advertencia.ShouldNotBeNull();
        resultado.Advertencia!.DebeMostrarAlerta.ShouldBeTrue();

        _items.Count.ShouldBe(1);
        await _evaluador.Received(1).EvaluarAsync(_producto.Ingredientes, _producto.Alergenos);
    }

    [Fact]
    public async Task CreateAsync_Con_Producto_Inexistente_Deberia_Propagar_EntityNotFound_Sin_Insertar()
    {
        var productoInexistente = Guid.NewGuid();
        _productoRepo.GetAsync(productoInexistente, Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns<Task<Producto>>(_ => throw new EntityNotFoundException(typeof(Producto), productoInexistente));

        await Should.ThrowAsync<EntityNotFoundException>(() => CrearServicio().CreateAsync(new CreateDespensaDto
        {
            ProductoId = productoInexistente
        }));

        _items.ShouldBeEmpty();
        await _evaluador.DidNotReceive().EvaluarAsync(Arg.Any<string?>(), Arg.Any<string?>());
    }

    // ---------- MarcarConsumidoAsync ----------

    [Fact]
    public async Task MarcarConsumidoAsync_Deberia_Marcar_El_Item_Y_Persistirlo()
    {
        var item = AgregarItem(_usuarioId);

        await CrearServicio().MarcarConsumidoAsync(item.Id);

        item.EsConsumido.ShouldBeTrue();
        await _itemRepo.Received(1).UpdateAsync(item, Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarcarConsumidoAsync_Item_De_Otro_Usuario_Deberia_Lanzar_EntityNotFound()
    {
        var itemAjeno = AgregarItem(_otroUsuarioId);

        await Should.ThrowAsync<EntityNotFoundException>(() => CrearServicio().MarcarConsumidoAsync(itemAjeno.Id));

        itemAjeno.EsConsumido.ShouldBeFalse();
        await _itemRepo.DidNotReceive().UpdateAsync(Arg.Any<ItemDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarcarConsumidoAsync_Item_Inexistente_Deberia_Lanzar_EntityNotFound()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() => CrearServicio().MarcarConsumidoAsync(Guid.NewGuid()));
    }

    // ---------- DeleteAsync ----------

    [Fact]
    public async Task DeleteAsync_Deberia_Eliminar_El_Item_Del_Usuario()
    {
        var item = AgregarItem(_usuarioId);

        await CrearServicio().DeleteAsync(item.Id);

        await _itemRepo.Received(1).DeleteAsync(item, Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAsync_Item_De_Otro_Usuario_Deberia_Lanzar_EntityNotFound_Sin_Eliminar()
    {
        var itemAjeno = AgregarItem(_otroUsuarioId);

        await Should.ThrowAsync<EntityNotFoundException>(() => CrearServicio().DeleteAsync(itemAjeno.Id));

        await _itemRepo.DidNotReceive().DeleteAsync(Arg.Any<ItemDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    // ---------- UpdateAsync ----------

    [Fact]
    public async Task UpdateAsync_Item_De_Otro_Usuario_Deberia_Lanzar_EntityNotFound()
    {
        var itemAjeno = AgregarItem(_otroUsuarioId);

        await Should.ThrowAsync<EntityNotFoundException>(() =>
            CrearServicio().UpdateAsync(itemAjeno.Id, new UpdateDespensaDto { FechaVencimiento = _hoy.AddDays(1) }));

        await _itemRepo.DidNotReceive().UpdateAsync(Arg.Any<ItemDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_Quitando_La_Fecha_Deberia_Devolver_Estado_SinFecha()
    {
        var item = AgregarItem(_usuarioId);

        var resultado = await CrearServicio().UpdateAsync(item.Id, new UpdateDespensaDto { FechaVencimiento = null });

        resultado.FechaVencimiento.ShouldBeNull();
        resultado.EstadoVencimiento.ShouldBe(EstadoVencimiento.SinFecha);
    }

    // ---------- Notas privadas ----------

    [Fact]
    public async Task GetNotaPrivadaAsync_Con_Nota_Existente_Deberia_Devolverla()
    {
        var item = AgregarItem(_usuarioId);
        var nota = AgregarNota(item.Id, _usuarioId, "Comprar sin lactosa");

        var resultado = await CrearServicio().GetNotaPrivadaAsync(item.Id);

        resultado.ShouldNotBeNull();
        resultado!.Id.ShouldBe(nota.Id);
        resultado.ItemDespensaId.ShouldBe(item.Id);
        resultado.Contenido.ShouldBe("Comprar sin lactosa");
    }

    [Fact]
    public async Task GetNotaPrivadaAsync_Sin_Nota_Deberia_Devolver_Null()
    {
        var item = AgregarItem(_usuarioId);

        var resultado = await CrearServicio().GetNotaPrivadaAsync(item.Id);

        resultado.ShouldBeNull();
    }

    [Fact]
    public async Task GuardarNotaPrivadaAsync_Con_Nota_Existente_Deberia_Actualizarla_Sin_Insertar()
    {
        var item = AgregarItem(_usuarioId);
        var nota = AgregarNota(item.Id, _usuarioId, "Texto viejo");

        var resultado = await CrearServicio().GuardarNotaPrivadaAsync(
            item.Id,
            new GuardarNotaPrivadaDto { Contenido = "  Texto nuevo  " });

        resultado.Id.ShouldBe(nota.Id);
        resultado.Contenido.ShouldBe("Texto nuevo");
        nota.Contenido.ShouldBe("Texto nuevo");
        await _notaRepo.Received(1).UpdateAsync(nota, true, Arg.Any<CancellationToken>());
        await _notaRepo.DidNotReceive().InsertAsync(Arg.Any<NotaPrivadaDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EliminarNotaPrivadaAsync_Con_Nota_Existente_Deberia_Eliminarla()
    {
        var item = AgregarItem(_usuarioId);
        var nota = AgregarNota(item.Id, _usuarioId);

        await CrearServicio().EliminarNotaPrivadaAsync(item.Id);

        await _notaRepo.Received(1).DeleteAsync(nota, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EliminarNotaPrivadaAsync_Sin_Nota_No_Deberia_Eliminar_Nada()
    {
        var item = AgregarItem(_usuarioId);

        await CrearServicio().EliminarNotaPrivadaAsync(item.Id);

        await _notaRepo.DidNotReceive().DeleteAsync(Arg.Any<NotaPrivadaDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EliminarNotaPrivadaAsync_No_Deberia_Eliminar_Notas_De_Otro_Usuario()
    {
        var item = AgregarItem(_usuarioId);
        AgregarNota(item.Id, _otroUsuarioId, "Nota ajena");

        await CrearServicio().EliminarNotaPrivadaAsync(item.Id);

        await _notaRepo.DidNotReceive().DeleteAsync(Arg.Any<NotaPrivadaDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EliminarNotaPrivadaAsync_Item_De_Otro_Usuario_Deberia_Lanzar_EntityNotFound()
    {
        var itemAjeno = AgregarItem(_otroUsuarioId);
        AgregarNota(itemAjeno.Id, _otroUsuarioId);

        await Should.ThrowAsync<EntityNotFoundException>(() => CrearServicio().EliminarNotaPrivadaAsync(itemAjeno.Id));

        await _notaRepo.DidNotReceive().DeleteAsync(Arg.Any<NotaPrivadaDespensa>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAsync_Deberia_Desactivar_Advertencia_Del_Item()
    {
        var item = AgregarItem(_usuarioId, vence: _hoy.AddDays(1));
        var advertencia = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioId, item.Id, GestorAdvertenciasVencimiento.TipoVencimientoProximo, item.FechaVencimiento);
        _advertencias.Add(advertencia);

        await CrearServicio().DeleteAsync(item.Id);

        advertencia.EsActiva.ShouldBeFalse();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarcarConsumidoAsync_Deberia_Desactivar_Advertencia_Del_Item()
    {
        var item = AgregarItem(_usuarioId, vence: _hoy.AddDays(1));
        var advertencia = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioId, item.Id, GestorAdvertenciasVencimiento.TipoVencimientoProximo, item.FechaVencimiento);
        _advertencias.Add(advertencia);

        await CrearServicio().MarcarConsumidoAsync(item.Id);

        item.EsConsumido.ShouldBeTrue();
        advertencia.EsActiva.ShouldBeFalse();
        await _advertenciaRepo.Received(1).UpdateAsync(advertencia, true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_Deberia_Sincronizar_Advertencia_Al_Cambiar_Fecha()
    {
        var item = AgregarItem(_usuarioId, vence: _hoy.AddDays(1));
        var advertencia = new AdvertenciaVencimiento(
            Guid.NewGuid(), _usuarioId, item.Id, GestorAdvertenciasVencimiento.TipoVencimientoProximo, item.FechaVencimiento);
        _advertencias.Add(advertencia);

        var service = CrearServicio();

        // Al mover la fecha fuera del umbral (+15 días), debe desactivar la advertencia inmediatamente y mantener Advertencia en el DTO
        var resFuera = await service.UpdateAsync(item.Id, new UpdateDespensaDto { FechaVencimiento = _hoy.AddDays(15) });
        advertencia.EsActiva.ShouldBeFalse();
        resFuera.Advertencia.ShouldNotBeNull();
        resFuera.Advertencia!.DebeMostrarAlerta.ShouldBeTrue();

        // Al volverla dentro del umbral (+2 días), debe reactivarla con la nueva fecha y mantener Advertencia en el DTO
        var nuevaFecha = _hoy.AddDays(2);
        var resDentro = await service.UpdateAsync(item.Id, new UpdateDespensaDto { FechaVencimiento = nuevaFecha });
        advertencia.EsActiva.ShouldBeTrue();
        advertencia.FechaVencimiento.ShouldBe(nuevaFecha);
        resDentro.Advertencia.ShouldNotBeNull();
        resDentro.Advertencia!.DebeMostrarAlerta.ShouldBeTrue();
    }
}