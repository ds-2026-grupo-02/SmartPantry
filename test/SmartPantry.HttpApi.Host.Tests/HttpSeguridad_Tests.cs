using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace SmartPantry.HttpApi.Host.Tests;

public class HttpSeguridad_Tests : IClassFixture<SmartPantryWebApplicationFactory>
{
    private readonly HttpClient _client;

    public HttpSeguridad_Tests(SmartPantryWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task Endpoint_Protegido_Sin_Autenticar_Deberia_Devolver_401()
    {
        var response = await _client.GetAsync("/api/app/despensa");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Metricas_Catalogo_Externo_Sin_Permiso_Deberia_Devolver_403()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/app/metricas-catalogo-externo/resumen");
        request.Headers.Add("X-Test-Authenticated", "true");
        request.Headers.Add("X-Test-UserId", Guid.NewGuid().ToString());

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}