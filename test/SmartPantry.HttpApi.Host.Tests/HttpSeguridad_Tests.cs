using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartPantry.Despensa;
using SmartPantry.Productos;
using System.Net;
using System.Net.Http.Json;
using Volo.Abp.Domain.Repositories;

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
        Guid? userId = null,
        params string[] permissions)
    {
        var request = new HttpRequestMessage(method, url);

        if (userId.HasValue)
        {
            request.Headers.Add(SmartPantryWebApplicationFactory.UserIdHeader, userId.Value.ToString());
        }

        if (permissions.Length > 0)
        {
            request.Headers.Add(
                SmartPantryWebApplicationFactory.PermissionsHeader,
                string.Join(",", permissions));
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

    private async Task<Guid> SembrarProductoAsync(string codigoBarras, string nombre = "Producto de Prueba")
    {
        using var scope = _factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRepository<Producto, Guid>>();
        var productoId = Guid.NewGuid();

        await repo.InsertAsync(
            new Producto(productoId, nombre, nombre, codigoBarras, "500 g"),
            autoSave: true);

        return productoId;
    }

    [Fact]
    public async Task Endpoint_Protegido_Deberia_Retornar_401_Cuando_No_Esta_Autenticado()
    {
        var request = CrearRequest(HttpMethod.Get, "/api/app/despensa");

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

    private async Task<Guid> SembrarItemDespensaAsync(Guid usuarioId, Guid productoId, DateTime? fechaVencimiento = null)
    {
        using var scope = _factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRepository<ItemDespensa, Guid>>();
        var itemId = Guid.NewGuid();

        await repo.InsertAsync(
            new ItemDespensa(itemId, usuarioId, productoId, fechaVencimiento ?? DateTime.Today.AddDays(10)),
            autoSave: true);

        return itemId;
    }

    [Fact]
    public async Task Operar_Recurso_De_Otro_Usuario_Deberia_Retornar_404()
    {
        var usuarioA = Guid.NewGuid();
        var usuarioB = Guid.NewGuid();
        var productoId = await SembrarProductoAsync($"779{Random.Shared.Next(100000000, 999999999)}", "Yerba");

        // Se siembra el ítem de Usuario A directamente en la DB de prueba
        var itemUsuarioAId = await SembrarItemDespensaAsync(usuarioA, productoId);

        // Usuario B intenta consultar el ítem de Usuario A por HTTP -> debe responder 404
        var getAjeno = await _client.SendAsync(
            CrearRequest(HttpMethod.Get, $"/api/app/despensa/{itemUsuarioAId}", userId: usuarioB));
        await AssertStatusAsync(getAjeno, HttpStatusCode.NotFound);
    }
}