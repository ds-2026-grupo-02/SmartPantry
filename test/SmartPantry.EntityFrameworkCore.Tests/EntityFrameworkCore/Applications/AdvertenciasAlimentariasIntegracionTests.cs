using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartPantry.Advertencias;
using SmartPantry.CatalogoExterno;
using SmartPantry.Despensa;
using SmartPantry.Preferencias;
using SmartPantry.Productos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Xunit;

namespace SmartPantry.EntityFrameworkCore.Applications;

/// <summary>
/// Test de integración RF-12: las preferencias se guardan de verdad (PreferenciaAppService)
/// y la advertencia alimentaria se calcula con ellas al consultar, guardar o actualizar un producto
/// y al agregarlo o listarlo en la despensa.
/// </summary>
[Collection(SmartPantryTestConsts.CollectionDefinitionName)]
public class AdvertenciasAlimentariasIntegracionTests : SmartPantryEntityFrameworkCoreTestBase
{
    // Se inicializa antes que el constructor base, que es cuando se arma la aplicación de pruebas.
    private readonly ClienteCatalogoExternoFalso _clienteExterno = new();
    private readonly IDespensaAppService _despensaAppService;
    private readonly IProductoAppService _productoAppService;
    private readonly IPreferenciaAppService _preferenciaAppService;
    private readonly IRepository<Producto, Guid> _productoRepository;
    private readonly IRepository<PreferenciaUsuario, Guid> _preferenciaRepository;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;

    public AdvertenciasAlimentariasIntegracionTests()
    {
        _despensaAppService = GetRequiredService<IDespensaAppService>();
        _productoAppService = GetRequiredService<IProductoAppService>();
        _preferenciaAppService = GetRequiredService<IPreferenciaAppService>();
        _productoRepository = GetRequiredService<IRepository<Producto, Guid>>();
        _preferenciaRepository = GetRequiredService<IRepository<PreferenciaUsuario, Guid>>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        // Sin llamadas reales a Open Food Facts: el catálogo externo se reemplaza por un doble.
        services.AddSingleton<IExternalProductCatalogClient>(_clienteExterno);
    }

    private IDisposable ChangeUser(Guid userId)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, "test-" + userId),
            new Claim(AbpClaimTypes.Email, $"test-{userId}@test.com")
        }, "FakeAuth"));

        return _currentPrincipalAccessor.Change(principal);
    }

    private async Task<Producto> CrearProductoAsync(
        string? ingredientes,
        string? alergenos,
        string? codigoBarras = null)
    {
        return await _productoRepository.InsertAsync(
            new Producto(
                Guid.NewGuid(),
                "Producto de prueba",
                "Test product",
                codigoBarras ?? Guid.NewGuid().ToString("N"),
                ingredientes: ingredientes,
                alergenos: alergenos),
            autoSave: true);
    }

    private Task GuardarPreferenciasAsync(
        string[] alergenos,
        string[] ingredientes,
        bool mostrarAlertas = true)
    {
        return _preferenciaAppService.UpdateAsync(new UpdatePreferenciaDto
        {
            Alergenos = new List<string>(alergenos),
            Ingredientes = new List<string>(ingredientes),
            MostrarAlertas = mostrarAlertas
        });
    }

    private static long _contadorCodigoBarras = 7790000000000;

    private static string GenerarCodigoBarrasValido()
    {
        var siguiente = Interlocked.Increment(ref _contadorCodigoBarras);
        return siguiente.ToString("D13");
    }

    // ---------- Despensa ----------

    [Fact]
    public async Task Agregar_A_Despensa_Deberia_Advertir_Cuando_El_Producto_Contiene_Algo_Vigilado()
    {
        var usuario = Guid.NewGuid();
        var producto = await CrearProductoAsync("Cacao, leche en polvo, azúcar", "milk");

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>());

            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });

            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
            item.Advertencia.DebeMostrarAlerta.ShouldBeTrue();
            item.Advertencia.PreferenciasConfiguradas.ShouldBeTrue();
            item.Advertencia.DatosIncompletos.ShouldBeFalse();
            item.Advertencia.Coincidencias.ShouldContain(c =>
                c.TerminoVigilado == "leche" && c.TerminoProducto == "milk");
        }
    }

    [Fact]
    public async Task La_Advertencia_No_Deberia_Mezclar_Las_Preferencias_De_Distintos_Usuarios()
    {
        var usuario1 = Guid.NewGuid();
        var usuario2 = Guid.NewGuid();
        var producto = await CrearProductoAsync("Cacao, leche en polvo, azúcar", "milk");

        using (ChangeUser(usuario1))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>());
        }

        using (ChangeUser(usuario2))
        {
            await GuardarPreferenciasAsync(new[] { "huevo" }, Array.Empty<string>());

            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });

            // El usuario 2 vigila "huevo": el producto no lo contiene, aunque el usuario 1 vigile "leche".
            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
            item.Advertencia.Coincidencias.ShouldBeEmpty();
        }

        using (ChangeUser(usuario1))
        {
            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });
            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        }
    }

    [Fact]
    public async Task Sin_Preferencias_Guardadas_Deberia_Informar_Que_No_Hay_Preferencias_Sin_Crear_Registros()
    {
        var usuario = Guid.NewGuid();
        var producto = await CrearProductoAsync("Cacao, leche en polvo, azúcar", "milk");

        using (ChangeUser(usuario))
        {
            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });

            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
            item.Advertencia.PreferenciasConfiguradas.ShouldBeFalse();
            item.Advertencia.MostrarAlertas.ShouldBeTrue();
        }

        await WithUnitOfWorkAsync(async () =>
        {
            var repo = GetRequiredService<IRepository<PreferenciaUsuario, Guid>>();
            var fila = await repo.FirstOrDefaultAsync(p => p.UsuarioId == usuario);
            fila.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Si_Faltan_Datos_Del_Producto_Deberia_Ser_No_Verificable_Y_Nunca_Sin_Coincidencias()
    {
        var usuario = Guid.NewGuid();
        var producto = await CrearProductoAsync("Agua, azúcar", null);

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "gluten" }, Array.Empty<string>());

            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });

            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
            item.Advertencia.DatosIncompletos.ShouldBeTrue();
            item.Advertencia.DebeMostrarAlerta.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Con_Mostrar_Alertas_Desactivado_Deberia_Informar_El_Estado_Sin_Pedir_Mostrar_La_Alerta()
    {
        var usuario = Guid.NewGuid();
        var producto = await CrearProductoAsync("Cacao, leche en polvo, azúcar", "milk");

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>(), mostrarAlertas: false);

            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });

            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
            item.Advertencia.MostrarAlertas.ShouldBeFalse();
            item.Advertencia.DebeMostrarAlerta.ShouldBeFalse();
            item.Advertencia.Coincidencias.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task GetList_Deberia_Ordenar_Deterministamente_Paginar_Y_Evaluar_Advertencias_Con_Preferencias_Persistidas()
    {
        var usuario = Guid.NewGuid();
        var prodSinFecha = await CrearProductoAsync("Harina de trigo", "gluten");
        var prodVencePronto = await CrearProductoAsync("Leche entera", "milk");
        var prodVenceTarde = await CrearProductoAsync("Agua mineral", null);

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>());

            await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = prodSinFecha.Id,
                FechaVencimiento = null
            });
            await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = prodVenceTarde.Id,
                FechaVencimiento = DateTime.UtcNow.AddDays(20)
            });
            await _despensaAppService.CreateAsync(new CreateDespensaDto
            {
                ProductoId = prodVencePronto.Id,
                FechaVencimiento = DateTime.UtcNow.AddDays(2)
            });

            var pagina1 = await _despensaAppService.GetListAsync(new GetDespensaListInput
            {
                SkipCount = 0,
                MaxResultCount = 2,
                SoloConsumidos = false
            });

            pagina1.TotalCount.ShouldBe(3);
            pagina1.Items.Count.ShouldBe(2);
            pagina1.Items[0].ProductoId.ShouldBe(prodVencePronto.Id);
            pagina1.Items[0].Advertencia.ShouldNotBeNull();
            pagina1.Items[0].Advertencia!.DebeMostrarAlerta.ShouldBeTrue();
            pagina1.Items[1].ProductoId.ShouldBe(prodVenceTarde.Id);

            var pagina2 = await _despensaAppService.GetListAsync(new GetDespensaListInput
            {
                SkipCount = 2,
                MaxResultCount = 2,
                SoloConsumidos = false
            });

            pagina2.Items.Count.ShouldBe(1);
            pagina2.Items[0].ProductoId.ShouldBe(prodSinFecha.Id);
            pagina2.Items[0].FechaVencimiento.ShouldBeNull();
        }
    }

    // ---------- Ingredientes vigilados persistidos ----------

    [Fact]
    public async Task Los_Ingredientes_Vigilados_Deberian_Persistirse_Y_Usarse_En_La_Advertencia()
    {
        var usuario = Guid.NewGuid();
        var producto = await CrearProductoAsync("Avellanas, azúcar, cacao", "nuts");

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(Array.Empty<string>(), new[] { "avellanas" });
        }

        // Se verifica la colección persistida (tabla de ingredientes vigilados).
        await WithUnitOfWorkAsync(async () =>
        {
            var repo = GetRequiredService<IRepository<PreferenciaUsuario, Guid>>();
            var fila = await repo.FirstOrDefaultAsync(p => p.UsuarioId == usuario);
            fila.ShouldNotBeNull();
            fila!.Ingredientes.ShouldContain(i => i.Nombre == "avellanas");
            fila.Alergenos.ShouldBeEmpty();
        });

        using (ChangeUser(usuario))
        {
            var item = await _despensaAppService.CreateAsync(new CreateDespensaDto { ProductoId = producto.Id });

            item.Advertencia.ShouldNotBeNull();
            item.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
            item.Advertencia.Coincidencias.ShouldContain(c =>
                c.TipoVigilado == TipoDatoAlimentario.Ingrediente
                && c.TerminoVigilado == "avellanas"
                && c.OrigenProducto == TipoDatoAlimentario.Ingrediente
                && c.TerminoProducto == "Avellanas");
        }
    }

    // ---------- Productos guardados: crear, abrir y actualizar ----------

    [Fact]
    public async Task Guardar_Un_Producto_Deberia_Devolver_La_Advertencia_Del_Usuario()
    {
        var usuario = Guid.NewGuid();

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "trigo" }, Array.Empty<string>());

            var guardado = await _productoAppService.CreateAsync(new CreateUpdateProductoDto
            {
                NombreEs = "Galletitas",
                CodigoBarras = Guid.NewGuid().ToString("N"),
                Ingredientes = "Harina de trigo, sal",
                Alergenos = "gluten"
            });

            guardado.Advertencia.ShouldNotBeNull();
            guardado.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
            guardado.Advertencia.Coincidencias.ShouldContain(c => c.TerminoProducto == "Harina de trigo");
        }
    }

    [Fact]
    public async Task Abrir_El_Detalle_De_Un_Producto_Guardado_Deberia_Devolver_La_Advertencia_Del_Usuario()
    {
        var usuario1 = Guid.NewGuid();
        var usuario2 = Guid.NewGuid();
        var producto = await CrearProductoAsync("Cacao, leche en polvo, azúcar", "milk");

        using (ChangeUser(usuario1))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>());

            var detalle = await _productoAppService.GetAsync(producto.Id);
            detalle.Advertencia.ShouldNotBeNull();
            detalle.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
            detalle.Advertencia.DebeMostrarAlerta.ShouldBeTrue();
        }

        using (ChangeUser(usuario2))
        {
            // Otro usuario, sin preferencias: la misma consulta no hereda las del usuario 1.
            var detalle = await _productoAppService.GetAsync(producto.Id);
            detalle.Advertencia.ShouldNotBeNull();
            detalle.Advertencia!.PreferenciasConfiguradas.ShouldBeFalse();
            detalle.Advertencia.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        }
    }

    [Fact]
    public async Task Actualizar_Un_Producto_Deberia_Recalcular_La_Advertencia_Con_Los_Nuevos_Datos()
    {
        var usuario = Guid.NewGuid();
        var producto = await CrearProductoAsync("Agua", "celery");

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "trigo" }, Array.Empty<string>());

            var antes = await _productoAppService.GetAsync(producto.Id);
            antes.Advertencia.ShouldNotBeNull();
            antes.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);

            var despues = await _productoAppService.UpdateAsync(producto.Id, new CreateUpdateProductoDto
            {
                NombreEs = "Producto de prueba",
                CodigoBarras = producto.CodigoBarras,
                Ingredientes = "Harina de trigo",
                Alergenos = "gluten"
            });

            despues.Advertencia.ShouldNotBeNull();
            despues.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        }
    }

    // ---------- Catálogo externo ----------

    [Fact]
    public async Task Consultar_El_Detalle_Externo_Deberia_Devolver_La_Advertencia_Sin_Guardar_El_Producto()
    {
        var usuario = Guid.NewGuid();
        var codigo = GenerarCodigoBarrasValido();
        _clienteExterno.Productos[codigo] = new ExternalProductDto
        {
            CodigoBarras = codigo,
            Nombre = "Leche chocolatada",
            Ingredientes = "Leche, cacao, azúcar",
            Alergenos = "milk"
        };

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>());

            var detalle = await _productoAppService.SearchByBarcodeAsync(
                new SearchProductInputDto { CodigoBarras = codigo });

            detalle.ShouldNotBeNull();
            detalle!.Advertencia.ShouldNotBeNull();
            detalle.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        }

        await WithUnitOfWorkAsync(async () =>
        {
            var repo = GetRequiredService<IRepository<Producto, Guid>>();
            (await repo.AnyAsync(p => p.CodigoBarras == codigo)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Guardar_Desde_El_Catalogo_Externo_Deberia_Persistir_El_Producto_Y_Devolver_La_Advertencia()
    {
        var usuario = Guid.NewGuid();
        var codigo = GenerarCodigoBarrasValido();
        _clienteExterno.Productos[codigo] = new ExternalProductDto
        {
            CodigoBarras = codigo,
            Nombre = "Galletitas",
            NombreEs = "Galletitas",
            Ingredientes = "Harina de trigo, sal",
            Alergenos = "gluten"
        };

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "trigo" }, Array.Empty<string>());

            var guardado = await _productoAppService.SaveFromExternalAsync(
                new SearchProductInputDto { CodigoBarras = codigo });

            guardado.Advertencia.ShouldNotBeNull();
            guardado.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
            guardado.Advertencia.Coincidencias.ShouldContain(c => c.TerminoProducto == "Harina de trigo");
        }

        _clienteExterno.LlamadasGetByBarcode.ShouldBe(1);

        await WithUnitOfWorkAsync(async () =>
        {
            var repo = GetRequiredService<IRepository<Producto, Guid>>();
            (await repo.AnyAsync(p => p.CodigoBarras == codigo)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Guardar_Desde_El_Catalogo_Un_Producto_Ya_Existente_Deberia_Devolver_La_Advertencia_Sin_Consultar_El_Catalogo()
    {
        var usuario = Guid.NewGuid();
        var codigo = GenerarCodigoBarrasValido();
        await CrearProductoAsync("Cacao, leche en polvo, azúcar", "milk", codigo);

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "leche" }, Array.Empty<string>());

            var devuelto = await _productoAppService.SaveFromExternalAsync(
                new SearchProductInputDto { CodigoBarras = codigo });

            devuelto.Advertencia.ShouldNotBeNull();
            devuelto.Advertencia!.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        }

        _clienteExterno.LlamadasGetByBarcode.ShouldBe(0);
    }

    /// <summary>
    /// Doble del catálogo externo: devuelve los productos cargados en el test y cuenta las consultas.
    /// </summary>
    private sealed class ClienteCatalogoExternoFalso : IExternalProductCatalogClient
    {
        public Dictionary<string, ExternalProductDto> Productos { get; } = new();
        public int LlamadasGetByBarcode { get; private set; }

        public Task<ExternalProductDto?> GetByBarcodeAsync(
            string barcode,
            CancellationToken cancellationToken = default)
        {
            LlamadasGetByBarcode++;
            return Task.FromResult(Productos.TryGetValue(barcode, out var producto) ? producto : null);
        }

        public Task<ResultadoBusquedaCatalogoExternoDto> SearchByTextAsync(
            string query,
            int pagina,
            int tamanioPagina,
            IReadOnlyList<string>? idiomas = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ResultadoBusquedaCatalogoExternoDto
            {
                Items = Array.Empty<ExternalProductDto>(),
                TotalResultados = 0,
                Pagina = pagina,
                TamanioPagina = tamanioPagina,
                TotalPaginas = 0
            });
        }
    }
}