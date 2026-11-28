using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartPantry.Advertencias;
using SmartPantry.Despensa;
using SmartPantry.Preferencias;
using SmartPantry.Productos;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Xunit;

namespace SmartPantry.EntityFrameworkCore.Applications;

/// <summary>
/// Test de integración RF-12: las preferencias se guardan de verdad (PreferenciaAppService)
/// y la advertencia alimentaria se calcula con ellas al agregar a la despensa o guardar un producto.
/// </summary>
[Collection(SmartPantryTestConsts.CollectionDefinitionName)]
public class AdvertenciasAlimentariasIntegracionTests : SmartPantryEntityFrameworkCoreTestBase
{
    private readonly IDespensaAppService _despensaAppService;
    private readonly IPreferenciaAppService _preferenciaAppService;
    private readonly IRepository<Producto, Guid> _productoRepository;
    private readonly IRepository<PreferenciaUsuario, Guid> _preferenciaRepository;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;

    public AdvertenciasAlimentariasIntegracionTests()
    {
        _despensaAppService = GetRequiredService<IDespensaAppService>();
        _preferenciaAppService = GetRequiredService<IPreferenciaAppService>();
        _productoRepository = GetRequiredService<IRepository<Producto, Guid>>();
        _preferenciaRepository = GetRequiredService<IRepository<PreferenciaUsuario, Guid>>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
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

    private async Task<Producto> CrearProductoAsync(string? ingredientes, string? alergenos)
    {
        return await _productoRepository.InsertAsync(
            new Producto(
                Guid.NewGuid(),
                "Producto de prueba",
                "Test product",
                Guid.NewGuid().ToString("N"),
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

        PreferenciaUsuario? fila = null;
        await WithUnitOfWorkAsync(async () =>
        {
            var preferenciaRepo = GetRequiredService<IRepository<PreferenciaUsuario, Guid>>();
            fila = await preferenciaRepo.FirstOrDefaultAsync(p => p.UsuarioId == usuario);
        });

        fila.ShouldBeNull();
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
        }
    }

    [Fact]
    public async Task Con_Mostrar_Alertas_Desactivado_Deberia_Informar_El_Estado_Sin_El_Detalle_De_Coincidencias()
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
            item.Advertencia.Coincidencias.ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task Guardar_Un_Producto_Deberia_Devolver_La_Advertencia_Del_Usuario()
    {
        var usuario = Guid.NewGuid();
        var productoAppService = GetRequiredService<IProductoAppService>();

        using (ChangeUser(usuario))
        {
            await GuardarPreferenciasAsync(new[] { "trigo" }, Array.Empty<string>());

            var guardado = await productoAppService.CreateAsync(new CreateUpdateProductoDto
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
}
