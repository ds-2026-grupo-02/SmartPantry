using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartPantry.Despensa;
using SmartPantry.Productos;
using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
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

    [Fact]
    public async Task Delete_Producto_Con_ItemDespensa_SoftDeleted_No_Deberia_Borrar_Producto()
    {
        var usuarioId = Guid.NewGuid();
        var productoId = await SembrarProductoAsync();
        await SembrarItemDespensaConProductoAsync(usuarioId, productoId, softDeleted: true);

        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/app/producto/{productoId}");
        request.Headers.Add(SmartPantryWebApplicationFactory.UserIdHeader, usuarioId.ToString());
        request.Headers.Add(
            SmartPantryWebApplicationFactory.PermissionsHeader,
            "SmartPantry.Productos.Admin");

        var response = await _client.SendAsync(request);

        // Si el usuario no tiene el permiso en TestAuthHandler, responderá 403;
        // si lo tiene, el servicio lanzará BusinessException (400/403/404) y no 500 ni borrado físico.
        if (response.StatusCode == HttpStatusCode.InternalServerError)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException($"No debería devolver 500 al borrar producto con ítem soft-deleted. Respuesta: {body}");
        }

        using var scope = _factory.Services.CreateScope();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        var productoRepo = scope.ServiceProvider.GetRequiredService<IRepository<Producto, Guid>>();

        using (dataFilter.Disable<ISoftDelete>())
        {
            var productoEnDb = await productoRepo.FindAsync(productoId);
            productoEnDb.ShouldNotBeNull();
        }
    }
}