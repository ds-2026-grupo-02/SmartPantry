using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartPantry.CatalogoExterno;
using SmartPantry.Despensa;
using SmartPantry.Metricas;
using SmartPantry.Permissions;
using SmartPantry.Productos;
using System.Net;
using System.Net.Http.Json;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.PermissionManagement;
using Xunit;

namespace SmartPantry.HttpApi.Host.Tests;

public class HttpSeguridad_Tests : IClassFixture<SmartPantryWebApplicationFactory>
{
    private readonly SmartPantryWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public HttpSeguridad_Tests(SmartPantryWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private static HttpRequestMessage CrearRequest(
        HttpMethod method,
        string url,
        Guid? userId = null)
    {
        var request = new HttpRequestMessage(method, url);

        if (userId.HasValue)
        {
            request.Headers.Add(SmartPantryWebApplicationFactory.UserIdHeader, userId.Value.ToString());
        }

        return request;
    }

    private static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException(
                $"Esperado {expected} ({(int)expected}), pero se obtuvo {response.StatusCode} ({(int)response.StatusCode}). Respuesta: {body}");
        }
    }

    private static async Task AssertForbiddenOrNotFoundAsync(HttpResponseMessage response, string operacion)
    {
        if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException(
                $"En '{operacion}' se esperaba Forbidden (403) o NotFound (404), pero se obtuvo {response.StatusCode} ({(int)response.StatusCode}). Respuesta: {body}");
        }
    }

    private async Task<Guid> SembrarItemDespensaAsync(Guid usuarioId, DateTime? fechaVencimiento = null)
    {
        using var scope = _factory.Services.CreateScope();
        var productoRepo = scope.ServiceProvider.GetRequiredService<IRepository<Producto, Guid>>();
        var itemRepo = scope.ServiceProvider.GetRequiredService<IRepository<ItemDespensa, Guid>>();

        var itemId = Guid.NewGuid();
        var productoId = Guid.NewGuid();
        var codigoBarras = $"789{Guid.NewGuid().ToString("N")[..10]}";

        await productoRepo.InsertAsync(
            new Producto(
                productoId,
                "Producto Prueba",
                "Test Product",
                codigoBarras,
                cantidad: null,
                marca: null,
                imagenUrl: null,
                categorias: null,
                ingredientes: null,
                alergenos: null,
                nutriScore: null,
                nova: null),
            autoSave: true);

        await itemRepo.InsertAsync(
            new ItemDespensa(itemId, usuarioId, productoId, fechaVencimiento ?? DateTime.Today.AddDays(10)),
            autoSave: true);

        return itemId;
    }

    private async Task<Guid> SembrarProductoAsync(string? codigoBarras = null, string nombre = "Producto Prueba")
    {
        using var scope = _factory.Services.CreateScope();
        var productoRepo = scope.ServiceProvider.GetRequiredService<IRepository<Producto, Guid>>();
        var productoId = Guid.NewGuid();
        var codigo = codigoBarras ?? $"789{Guid.NewGuid().ToString("N")[..10]}";

        await productoRepo.InsertAsync(
            new Producto(
                productoId,
                nombre,
                nombre,
                codigo,
                cantidad: null,
                marca: null,
                imagenUrl: null,
                categorias: null,
                ingredientes: null,
                alergenos: null,
                nutriScore: null,
                nova: null),
            autoSave: true);

        return productoId;
    }

    private async Task<Guid> SembrarItemDespensaConProductoAsync(
        Guid usuarioId,
        Guid productoId,
        bool softDeleted = false,
        DateTime? fechaVencimiento = null)
    {
        using var scope = _factory.Services.CreateScope();
        var itemRepo = scope.ServiceProvider.GetRequiredService<IRepository<ItemDespensa, Guid>>();
        var itemId = Guid.NewGuid();

        var item = new ItemDespensa(
            itemId,
            usuarioId,
            productoId,
            fechaVencimiento ?? DateTime.Today.AddDays(10));

        if (softDeleted)
        {
            item.IsDeleted = true;
        }

        await itemRepo.InsertAsync(item, autoSave: true);
        return itemId;
    }

    [Fact]
    public async Task Delete_Producto_Con_ItemDespensa_SoftDeleted_No_Deberia_Borrar_Producto()
    {
        var usuarioId = Guid.NewGuid();
        var productoId = await SembrarProductoAsync();
        await SembrarItemDespensaConProductoAsync(usuarioId, productoId, softDeleted: true);

        using (var scope = _factory.Services.CreateScope())
        {
            var permissionManager = scope.ServiceProvider.GetRequiredService<IPermissionManager>();
            await permissionManager.SetForUserAsync(usuarioId, SmartPantryPermissions.Productos.Admin, isGranted: true);
        }

        var request = CrearRequest(HttpMethod.Delete, $"/api/app/producto/{productoId}", userId: usuarioId);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
        response.StatusCode.ShouldNotBe(HttpStatusCode.NoContent);
        response.StatusCode.ShouldNotBe(HttpStatusCode.InternalServerError);

        using var checkScope = _factory.Services.CreateScope();
        var dataFilter = checkScope.ServiceProvider.GetRequiredService<IDataFilter>();
        var productoRepo = checkScope.ServiceProvider.GetRequiredService<IRepository<Producto, Guid>>();

        using (dataFilter.Disable<ISoftDelete>())
        {
            var productoEnDb = await productoRepo.FindAsync(productoId);
            productoEnDb.ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Endpoint_Protegido_Deberia_Retornar_401_Cuando_No_Esta_Autenticado()
    {
        var request = CrearRequest(HttpMethod.Get, "/api/app/despensa");

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Nota_Privada_Deberia_Retornar_401_Cuando_No_Esta_Autenticado()
    {
        var request = CrearRequest(HttpMethod.Get, $"/api/app/despensa/nota-privada/{Guid.NewGuid()}");

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SearchByBarcode_Deberia_Retornar_401_Cuando_No_Esta_Autenticado()
    {
        var request = CrearRequest(HttpMethod.Post, "/api/app/producto/search-by-barcode");
        request.Content = JsonContent.Create(new SearchProductInputDto { CodigoBarras = "3017620422003" });

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SearchByText_Deberia_Retornar_401_Cuando_No_Esta_Autenticado()
    {
        var request = CrearRequest(HttpMethod.Post, "/api/app/producto/search-by-text");
        request.Content = JsonContent.Create(new BuscarProductoPorTextoInputDto { Texto = "nutella" });

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Metricas_Catalogo_Externo_Deberia_Retornar_401_Cuando_No_Esta_Autenticado()
    {
        var request = CrearRequest(HttpMethod.Get, "/api/app/metricas-catalogo-externo/resumen");

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Metricas_Catalogo_Externo_Deberia_Retornar_403_Sin_Permiso()
    {
        var usuarioSinPermiso = Guid.NewGuid();
        var request = CrearRequest(
            HttpMethod.Get,
            "/api/app/metricas-catalogo-externo/resumen",
            userId: usuarioSinPermiso);

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Metricas_Catalogo_Externo_Deberia_Retornar_200_Con_Permiso_Admin()
    {
        var usuarioAdmin = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var permissionManager = scope.ServiceProvider.GetRequiredService<IPermissionManager>();
            await permissionManager.SetForUserAsync(
                usuarioAdmin,
                SmartPantryPermissions.Metricas.VerCatalogoExterno,
                isGranted: true);

            var registroRepo = scope.ServiceProvider.GetRequiredService<IRepository<RegistroLlamadaExterna, Guid>>();
            await registroRepo.InsertAsync(
                new RegistroLlamadaExterna(
                    Guid.NewGuid(),
                    TipoOperacionCatalogoExterno.BusquedaPorCodigo,
                    DateTime.UtcNow,
                    duracionMs: 120,
                    ResultadoLlamadaExterna.Success,
                    codigoHttp: 200),
                autoSave: true);
        }

        var request = CrearRequest(
            HttpMethod.Get,
            "/api/app/metricas-catalogo-externo/resumen",
            userId: usuarioAdmin);

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.OK);

        var resumen = await response.Content.ReadFromJsonAsync<MetricasCatalogoExternoDto>();
        resumen.ShouldNotBeNull();
        resumen.TotalLlamadas.ShouldBeGreaterThanOrEqualTo(1);
        resumen.LlamadasExitosas.ShouldBeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task Operar_Recurso_De_Otro_Usuario_Deberia_Retornar_404()
    {
        var usuarioA = Guid.NewGuid();
        var usuarioB = Guid.NewGuid();
        var fechaOriginal = DateTime.Today.AddDays(10);

        var itemUsuarioAId = await SembrarItemDespensaAsync(usuarioA, fechaOriginal);

        var deleteAjeno = await _client.SendAsync(
            CrearRequest(HttpMethod.Delete, $"/api/app/despensa/{itemUsuarioAId}", userId: usuarioB));
        await AssertForbiddenOrNotFoundAsync(deleteAjeno, "DELETE /api/app/despensa/{id}");

        var putRequest = CrearRequest(HttpMethod.Put, $"/api/app/despensa/{itemUsuarioAId}", userId: usuarioB);
        putRequest.Content = JsonContent.Create(new UpdateDespensaDto
        {
            FechaVencimiento = DateTime.Today.AddDays(25)
        });
        var putAjeno = await _client.SendAsync(putRequest);
        await AssertForbiddenOrNotFoundAsync(putAjeno, "PUT /api/app/despensa/{id}");

        var marcarConsumidoAjeno = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/app/despensa/{itemUsuarioAId}/marcar-consumido", userId: usuarioB));
        await AssertForbiddenOrNotFoundAsync(marcarConsumidoAjeno, "POST /api/app/despensa/{id}/marcar-consumido");

        var getNotaAjena = await _client.SendAsync(
            CrearRequest(HttpMethod.Get, $"/api/app/despensa/nota-privada/{itemUsuarioAId}", userId: usuarioB));
        await AssertForbiddenOrNotFoundAsync(getNotaAjena, "GET /api/app/despensa/nota-privada/{id}");

        using var scope = _factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRepository<ItemDespensa, Guid>>();
        var itemEnDb = await repo.FindAsync(itemUsuarioAId);
        if (itemEnDb == null)
        {
            throw new Xunit.Sdk.XunitException("El ítem de Usuario A no debería haber sido eliminado.");
        }

        if (itemEnDb.FechaVencimiento?.Date != fechaOriginal.Date)
        {
            throw new Xunit.Sdk.XunitException(
                $"La fecha de vencimiento del ítem de Usuario A no debería haberse modificado. Esperada: {fechaOriginal:yyyy-MM-dd}, actual: {itemEnDb.FechaVencimiento:yyyy-MM-dd}.");
        }
    }

    [Fact]
    public async Task Delete_Producto_Deberia_Retornar_403_Sin_Permiso_Admin()
    {
        var usuarioSinPermiso = Guid.NewGuid();
        var productoId = await SembrarProductoAsync();

        var request = CrearRequest(
            HttpMethod.Delete,
            $"/api/app/producto/{productoId}",
            userId: usuarioSinPermiso);

        var response = await _client.SendAsync(request);

        await AssertStatusAsync(response, HttpStatusCode.Forbidden);
    }
}