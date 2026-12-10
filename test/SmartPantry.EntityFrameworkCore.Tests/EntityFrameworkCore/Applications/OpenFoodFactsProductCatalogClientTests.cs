using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using SmartPantry.CatalogoExterno;
using SmartPantry.Productos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Xunit;

namespace SmartPantry.EntityFrameworkCore.Applications;

[Collection(SmartPantryTestConsts.CollectionDefinitionName)]
public class OpenFoodFactsProductCatalogClientTests : SmartPantryEntityFrameworkCoreTestBase
{
    private readonly IRepository<RegistroLlamadaExterna, Guid> _registroRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;

    public OpenFoodFactsProductCatalogClientTests()
    {
        _registroRepository = GetRequiredService<IRepository<RegistroLlamadaExterna, Guid>>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        _guidGenerator = GetRequiredService<IGuidGenerator>();
        _clock = GetRequiredService<IClock>();
    }

    private OpenFoodFactsProductCatalogClient CrearClienteConHandler(
        HttpMessageHandler handler,
        IRepository<RegistroLlamadaExterna, Guid>? customRepo = null,
        ILogger<OpenFoodFactsProductCatalogClient>? logger = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://world.openfoodfacts.org/api/v3/")
        };

        return new OpenFoodFactsProductCatalogClient(
            httpClient,
            customRepo ?? _registroRepository,
            _unitOfWorkManager,
            _guidGenerator,
            _clock,
            logger ?? NullLogger<OpenFoodFactsProductCatalogClient>.Instance
        );
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_Success_Cuando_Responde_200()
    {
        var jsonValido = """
        {
          "status": "success",
          "product": {
            "code": "3017620422003",
            "product_name": "Nutella",
            "brands": "Ferrero"
          }
        }
        """;

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonValido, Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var producto = await client.GetByBarcodeAsync("3017620422003");

        producto.ShouldNotBeNull();
        producto.Nombre.ShouldBe("Nutella");

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Success);
            registros[0].CodigoHttp.ShouldBe(200);
            registros[0].DuracionMs.ShouldBeGreaterThanOrEqualTo(0);
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Loguear_Information_Con_Propiedades_Sin_Cuerpo_Json_Cuando_Responde_200()
    {
        var cuerpoJsonSensible = """
        {
          "status": "success",
          "product": {
            "code": "3017620422003",
            "product_name": "Nutella",
            "ingredients_text": "TOKEN_SECRETO_NO_LOGUEAR"
          }
        }
        """;

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(cuerpoJsonSensible, Encoding.UTF8, "application/json")
            });

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        var producto = await client.GetByBarcodeAsync("3017620422003");

        producto.ShouldNotBeNull();
        logger.Entries.Count.ShouldBe(1);

        var entry = logger.Entries[0];
        entry.LogLevel.ShouldBe(LogLevel.Information);
        entry.Message.ShouldContain("Operacion");
        entry.Message.ShouldContain("DuracionMs");
        entry.Message.ShouldContain("CodigoHttp");
        entry.Message.ShouldContain("Resultado");
        entry.Message.ShouldNotContain("TOKEN_SECRETO_NO_LOGUEAR");
        entry.Message.ShouldNotContain("Nutella");

        entry.StateProperties["Operacion"].ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
        entry.StateProperties["CodigoHttp"].ShouldBe(200);
        entry.StateProperties["Resultado"].ShouldBe(ResultadoLlamadaExterna.Success);
        ((long)entry.StateProperties["DuracionMs"]!).ShouldBeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Loguear_Information_Cuando_Responde_404_NotFound()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.NotFound));

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        var producto = await client.GetByBarcodeAsync("0000000000000");

        producto.ShouldBeNull();
        logger.Entries.Count.ShouldBe(1);

        var entry = logger.Entries[0];
        entry.LogLevel.ShouldBe(LogLevel.Information);
        entry.Message.ShouldNotContain("incidencia");
        entry.StateProperties["Operacion"].ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
        entry.StateProperties["CodigoHttp"].ShouldBe(404);
        entry.StateProperties["Resultado"].ShouldBe(ResultadoLlamadaExterna.NotFound);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Loguear_Warning_Cuando_Responde_429_RateLimited()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });

        logger.Entries.Count.ShouldBe(1);
        var entry = logger.Entries[0];
        entry.LogLevel.ShouldBe(LogLevel.Warning);
        entry.StateProperties["Operacion"].ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
        entry.StateProperties["CodigoHttp"].ShouldBe(429);
        entry.StateProperties["Resultado"].ShouldBe(ResultadoLlamadaExterna.RateLimited);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Loguear_Warning_Cuando_Responde_500_Error()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });

        logger.Entries.Count.ShouldBe(1);
        var entry = logger.Entries[0];
        entry.LogLevel.ShouldBe(LogLevel.Warning);
        entry.StateProperties["Operacion"].ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
        entry.StateProperties["CodigoHttp"].ShouldBe(500);
        entry.StateProperties["Resultado"].ShouldBe(ResultadoLlamadaExterna.Error);
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Loguear_Warning_Cuando_Json_Es_Invalido()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{ json invalido", Encoding.UTF8, "application/json")
            });

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.SearchByTextAsync("cafe");
        });

        logger.Entries.Count.ShouldBe(1);
        var entry = logger.Entries[0];
        entry.LogLevel.ShouldBe(LogLevel.Warning);
        entry.StateProperties["Operacion"].ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
        entry.StateProperties["CodigoHttp"].ShouldBe(200);
        entry.StateProperties["Resultado"].ShouldBe(ResultadoLlamadaExterna.Error);
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Loguear_Warning_Cuando_Ocurre_Timeout()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new TaskCanceledException("Timeout simulado"));

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });

        logger.Entries.Count.ShouldBe(1);
        var entry = logger.Entries[0];
        entry.LogLevel.ShouldBe(LogLevel.Warning);
        entry.StateProperties["Operacion"].ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
        entry.StateProperties["CodigoHttp"].ShouldBeNull();
        entry.StateProperties["Resultado"].ShouldBe(ResultadoLlamadaExterna.Timeout);
    }

    [Fact]
    public async Task GetByBarcodeAsync_No_Deberia_Loguear_Finalizacion_Cuando_Caller_Cancela()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var handler = new FakeHttpMessageHandler(_ =>
            throw new TaskCanceledException("Cancelado por el llamador", null, cts.Token));

        var logger = new FakeLogger();
        var client = CrearClienteConHandler(handler, logger: logger);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003", cancellationToken: cts.Token);
        });

        logger.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_NotFound_Cuando_Responde_404()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.NotFound));

        var client = CrearClienteConHandler(handler);

        var producto = await client.GetByBarcodeAsync("0000000000000");

        producto.ShouldBeNull();

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.NotFound);
            registros[0].CodigoHttp.ShouldBe(404);
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_NotFound_Cuando_Responde_200_Pero_Status_No_Es_Success()
    {
        var jsonSinProducto = """
        {
          "status": "failure",
          "product": null
        }
        """;

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonSinProducto, Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var producto = await client.GetByBarcodeAsync("9999999999999");

        producto.ShouldBeNull();

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.NotFound);
            registros[0].CodigoHttp.ShouldBe(200);
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_RateLimited_Cuando_Responde_429()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.RateLimited);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.RateLimited);
            registros[0].CodigoHttp.ShouldBe(429);
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_Error_Cuando_Responde_500()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.ProveedorNoDisponible);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Error);
            registros[0].CodigoHttp.ShouldBe(500);
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_Timeout_Cuando_Lanza_TaskCanceledException()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new TaskCanceledException("Timeout simulado"));

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.Timeout);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Timeout);
            registros[0].CodigoHttp.ShouldBeNull();
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Registrar_Metrica_Error_Sin_CodigoHttp_Cuando_Lanza_HttpRequestException()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new HttpRequestException("Fallo de red simulado"));

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.ProveedorNoDisponible);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Error);
            registros[0].CodigoHttp.ShouldBeNull();
        });
    }

    [Fact]
    public async Task GetByBarcodeAsync_No_Deberia_Interrumpir_Respuesta_Si_Falla_Persistencia_De_Metrica()
    {
        var jsonValido = """
        {
          "status": "success",
          "product": {
            "code": "3017620422003",
            "product_name": "Nutella"
          }
        }
        """;

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonValido, Encoding.UTF8, "application/json")
            });

        var failingRepo = Substitute.For<IRepository<RegistroLlamadaExterna, Guid>>();
        failingRepo.InsertAsync(Arg.Any<RegistroLlamadaExterna>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Error simulado de base de datos"));

        var client = CrearClienteConHandler(handler, failingRepo);

        var producto = await client.GetByBarcodeAsync("3017620422003");

        producto.ShouldNotBeNull();
        producto.Nombre.ShouldBe("Nutella");
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Propagar_Cancelacion_Sin_Registrar_Metrica_Cuando_Caller_Cancela()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var handler = new FakeHttpMessageHandler(_ =>
            throw new TaskCanceledException("Cancelado por el llamador", null, cts.Token));

        var client = CrearClienteConHandler(handler);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await client.GetByBarcodeAsync("3017620422003", cancellationToken: cts.Token);
        });

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Enviar_Post_Mapear_Hits_Y_Registrar_Metrica_Success()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var jsonRespuesta = """
        {
          "count": 25,
          "page": 2,
          "page_size": 5,
          "page_count": 5,
          "hits": [
            {
              "code": "3017620422003",
              "product_name": "Nutella",
              "product_name_es": "Nutella Crema",
              "quantity": "400 g",
              "brands": ["xx:ferrero", "xx:la-virginia"],
              "image_url": "https://images.openfoodfacts.org/nutella.jpg",
              "categories_tags": ["en:spreads", "es:cremas-de-chocolate"],
              "ingredients_text_es": "Azúcar, avellanas",
              "allergens_tags": ["en:milk", "en:nuts"],
              "nutriscore_grade": "e",
              "nova_group": "4"
            },
            {
              "code": "7790001000001",
              "product_name": "Producto Incompleto",
              "nova_group": "unknown"
            }
          ]
        }
        """;

        var handler = new FakeHttpMessageHandler(req =>
        {
            capturedRequest = req;
            capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonRespuesta, Encoding.UTF8, "application/json")
            };
        });

        var client = CrearClienteConHandler(handler);

        var resultado = await client.SearchByTextAsync("nutella", pagina: 2, tamanioPagina: 5);

        capturedRequest.ShouldNotBeNull();
        capturedRequest.Method.ShouldBe(HttpMethod.Post);
        capturedRequest.RequestUri.ShouldBe(new Uri("https://search.openfoodfacts.org/search"));

        capturedBody.ShouldNotBeNull();
        using (var doc = JsonDocument.Parse(capturedBody))
        {
            var root = doc.RootElement;
            root.GetProperty("q").GetString().ShouldBe("nutella");
            root.GetProperty("page").GetInt32().ShouldBe(2);
            root.GetProperty("page_size").GetInt32().ShouldBe(5);
            root.TryGetProperty("langs", out _).ShouldBeFalse();
            root.GetProperty("fields").EnumerateArray().Select(e => e.GetString()).ShouldContain("brands");
        }

        resultado.TotalResultados.ShouldBe(25);
        resultado.Pagina.ShouldBe(2);
        resultado.TamanioPagina.ShouldBe(5);
        resultado.TotalPaginas.ShouldBe(5);
        resultado.Items.Count.ShouldBe(2);

        var primero = resultado.Items[0];
        primero.CodigoBarras.ShouldBe("3017620422003");
        primero.Nombre.ShouldBe("Nutella");
        primero.NombreEs.ShouldBe("Nutella Crema");
        primero.Cantidad.ShouldBe("400 g");
        primero.Marca.ShouldBe("ferrero, la virginia");
        primero.ImagenUrl.ShouldBe("https://images.openfoodfacts.org/nutella.jpg");
        primero.Categorias.ShouldBe("spreads, cremas de chocolate");
        primero.Ingredientes.ShouldBe("Azúcar, avellanas");
        primero.Alergenos.ShouldBe("milk, nuts");
        primero.NutriScore.ShouldBe("E");
        primero.Nova.ShouldBe(4);

        var segundo = resultado.Items[1];
        segundo.CodigoBarras.ShouldBe("7790001000001");
        segundo.Nombre.ShouldBe("Producto Incompleto");
        segundo.NombreEs.ShouldBeNull();
        segundo.Marca.ShouldBeNull();
        segundo.ImagenUrl.ShouldBeNull();
        segundo.Categorias.ShouldBeNull();
        segundo.Ingredientes.ShouldBeNull();
        segundo.Alergenos.ShouldBeNull();
        segundo.NutriScore.ShouldBeNull();
        segundo.Nova.ShouldBeNull();

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Success);
            registros[0].CodigoHttp.ShouldBe(200);
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Incluir_Langs_En_Payload_Cuando_Se_Especifican()
    {
        string? capturedBody = null;

        var handler = new FakeHttpMessageHandler(req =>
        {
            capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"count":0,"page":1,"page_size":10,"page_count":0,"hits":[]}""", Encoding.UTF8, "application/json")
            };
        });

        var client = CrearClienteConHandler(handler);

        await client.SearchByTextAsync("yerba", pagina: 1, tamanioPagina: 10, idiomas: new[] { "ES", "en", "es" });

        capturedBody.ShouldNotBeNull();
        using var doc = JsonDocument.Parse(capturedBody);
        var langs = doc.RootElement.GetProperty("langs").EnumerateArray().Select(e => e.GetString()).ToArray();
        langs.ShouldBe(new[] { "es", "en" });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Retornar_Vacio_Y_Registrar_NotFound_Cuando_No_Hay_Hits()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"count":0,"page":1,"page_size":20,"page_count":0,"hits":[]}""", Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var resultado = await client.SearchByTextAsync("sinresultados123");

        resultado.Items.ShouldBeEmpty();
        resultado.TotalResultados.ShouldBe(0);
        resultado.TotalPaginas.ShouldBe(0);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.NotFound);
            registros[0].CodigoHttp.ShouldBe(200);
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Lanzar_RateLimited_Y_Registrar_Metrica_Cuando_Responde_429()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.SearchByTextAsync("cafe");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.RateLimited);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.RateLimited);
            registros[0].CodigoHttp.ShouldBe(429);
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Lanzar_Timeout_Y_Registrar_Metrica_Cuando_Ocurre_Timeout()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            throw new TaskCanceledException("Timeout simulado"));

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.SearchByTextAsync("cafe");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.Timeout);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Timeout);
            registros[0].CodigoHttp.ShouldBeNull();
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Lanzar_ProveedorNoDisponible_Y_Registrar_Error_Cuando_Json_Es_Invalido()
    {
        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{ json invalido", Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var ex = await Should.ThrowAsync<CatalogoExternoException>(async () =>
        {
            await client.SearchByTextAsync("cafe");
        });
        ex.TipoError.ShouldBe(TipoErrorCatalogoExterno.ProveedorNoDisponible);

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.Count.ShouldBe(1);
            registros[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
            registros[0].Resultado.ShouldBe(ResultadoLlamadaExterna.Error);
            registros[0].CodigoHttp.ShouldBe(200);
        });
    }
    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Truncar_Campos_A_Limites_De_ProductoConsts()
    {
        var codigoLargo = new string('1', ProductoConsts.MaxCodigoBarrasLength + 30);
        var nombreLargo = new string('A', ProductoConsts.MaxNombreLength + 50);
        var nombreEsLargo = new string('B', ProductoConsts.MaxNombreLength + 50);
        var cantidadLarga = new string('C', ProductoConsts.MaxCantidadLength + 30);
        var marcaLarga = new string('D', ProductoConsts.MaxMarcaLength + 80);
        var imagenUrlLarga = "https://example.com/" + new string('E', ProductoConsts.MaxImagenUrlLength + 100);
        var categoriasLargas = string.Join(
            ", ",
            Enumerable.Range(1, 120).Select(i => $"en:categoria-muy-larga-{i:D3}"));
        var ingredientesLargos = new string('G', ProductoConsts.MaxIngredientesLength + 500);
        var alergenosLargos = string.Join(
            ", ",
            Enumerable.Range(1, 120).Select(i => $"es:alergeno-muy-largo-{i:D3}"));

        var jsonConCamposLargos = JsonSerializer.Serialize(new
        {
            status = "success",
            product = new
            {
                code = codigoLargo,
                product_name = nombreLargo,
                product_name_es = nombreEsLargo,
                quantity = cantidadLarga,
                brands = marcaLarga,
                image_front_url = imagenUrlLarga,
                categories = categoriasLargas,
                ingredients_text_es = ingredientesLargos,
                allergens = alergenosLargos,
                nutriscore_grade = "b",
                nova_group = 2
            }
        });

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonConCamposLargos, Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var producto = await client.GetByBarcodeAsync("3017620422003");

        producto.ShouldNotBeNull();
        producto.CodigoBarras!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCodigoBarrasLength);
        producto.Nombre!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxNombreLength);
        producto.NombreEs!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxNombreLength);
        producto.Cantidad!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCantidadLength);
        producto.Marca!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxMarcaLength);
        producto.ImagenUrl.ShouldBeNull();

        producto.Categorias.ShouldNotBeNull();
        producto.Categorias!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCategoriasLength);
        producto.Categorias.Length.ShouldBeGreaterThan(200);
        producto.Categorias.ShouldContain("categoria muy larga 001");
        producto.Categorias.ShouldNotContain("en:");
        producto.Categorias.ShouldNotContain("-");

        producto.Ingredientes!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxIngredientesLength);

        producto.Alergenos.ShouldNotBeNull();
        producto.Alergenos!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxAlergenosLength);
        producto.Alergenos.Length.ShouldBeGreaterThan(200);
        producto.Alergenos.ShouldContain("alergeno muy largo 001");
        producto.Alergenos.ShouldNotContain("es:");
        producto.Alergenos.ShouldNotContain("-");
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Truncar_Hits_A_Limites_De_ProductoConsts()
    {
        var nombreLargo = new string('N', ProductoConsts.MaxNombreLength + 60);
        var ingredientesLargos = new string('I', ProductoConsts.MaxIngredientesLength + 600);
        var marcasLargas = string.Join(
            ", ",
            Enumerable.Range(1, 40).Select(i => $"en:marca-muy-larga-{i:D3}"));
        var categoriasLargas = string.Join(
            ", ",
            Enumerable.Range(1, 120).Select(i => $"es:categoria-muy-larga-{i:D3}"));
        var alergenosLargos = string.Join(
            ", ",
            Enumerable.Range(1, 120).Select(i => $"en:alergeno-muy-largo-{i:D3}"));

        var jsonRespuesta = JsonSerializer.Serialize(new
        {
            count = 1,
            page = 1,
            page_size = 10,
            page_count = 1,
            hits = new[]
            {
                new
                {
                    code = new string('9', ProductoConsts.MaxCodigoBarrasLength + 20),
                    product_name = nombreLargo,
                    product_name_es = nombreLargo,
                    quantity = new string('Q', ProductoConsts.MaxCantidadLength + 20),
                    brands = marcasLargas,
                    image_url = "https://example.com/" + new string('U', ProductoConsts.MaxImagenUrlLength + 100),
                    categories = categoriasLargas,
                    ingredients_text_es = ingredientesLargos,
                    allergens = alergenosLargos,
                    nutriscore_grade = "a",
                    nova_group = 1
                }
            }
        });

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonRespuesta, Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var resultado = await client.SearchByTextAsync("prueba");

        resultado.Items.Count.ShouldBe(1);
        var item = resultado.Items[0];
        item.CodigoBarras!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCodigoBarrasLength);
        item.Nombre!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxNombreLength);
        item.NombreEs!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxNombreLength);
        item.Cantidad!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCantidadLength);

        item.Marca.ShouldNotBeNull();
        item.Marca!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxMarcaLength);
        item.Marca.Length.ShouldBeGreaterThan(100);

        item.ImagenUrl.ShouldBeNull();

        item.Categorias.ShouldNotBeNull();
        item.Categorias!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCategoriasLength);
        item.Categorias.Length.ShouldBeGreaterThan(200);
        item.Categorias.ShouldContain("categoria muy larga 001");
        item.Categorias.ShouldNotContain("es:");
        item.Categorias.ShouldNotContain("-");

        item.Ingredientes!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxIngredientesLength);

        item.Alergenos.ShouldNotBeNull();
        item.Alergenos!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxAlergenosLength);
        item.Alergenos.Length.ShouldBeGreaterThan(200);
        item.Alergenos.ShouldContain("alergeno muy largo 001");
        item.Alergenos.ShouldNotContain("en:");
        item.Alergenos.ShouldNotContain("-");
    }

    [Fact]
    public async Task GetByBarcodeAsync_Deberia_Mapear_IngredientesEn_Y_Truncar_Listas_Por_Item_Completo()
    {
        var ingredientesEnLargos = new string('E', ProductoConsts.MaxIngredientesLength + 100);
        var categoriasConComasSinEspacio = string.Join(
            ",",
            Enumerable.Range(1, 120).Select(i => $"en:categoria-item-largo-{i:D3}"));

        var jsonRespuesta = JsonSerializer.Serialize(new
        {
            status = "success",
            product = new
            {
                code = "3017620422003",
                product_name = "Producto Test",
                ingredients_text_en = ingredientesEnLargos,
                categories = categoriasConComasSinEspacio,
                nutriscore_grade = "b",
                nova_group = 2
            }
        });

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonRespuesta, Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);

        var dto = await client.GetByBarcodeAsync("3017620422003");

        dto.ShouldNotBeNull();
        dto.IngredientesEn.ShouldNotBeNull();
        dto.IngredientesEn!.Length.ShouldBe(ProductoConsts.MaxIngredientesLength);

        dto.Categorias.ShouldNotBeNull();
        dto.Categorias!.Length.ShouldBeLessThanOrEqualTo(ProductoConsts.MaxCategoriasLength);
        dto.Categorias.Length.ShouldBeGreaterThan(200);
        dto.Categorias.ShouldContain("categoria item largo 001");
        dto.Categorias.ShouldNotContain("en:");
        dto.Categorias.ShouldNotContain("-");
        dto.Categorias.ShouldNotEndWith(", ");
    }

    [Fact]
    public async Task GetByBarcodeAsync_Dto_Truncado_Deberia_Permitir_Instanciar_Producto_Sin_Excepcion()
    {
        var jsonConCamposLargos = JsonSerializer.Serialize(new
        {
            status = "success",
            product = new
            {
                code = new string('1', ProductoConsts.MaxCodigoBarrasLength + 30),
                product_name = new string('A', ProductoConsts.MaxNombreLength + 50),
                product_name_es = new string('B', ProductoConsts.MaxNombreLength + 50),
                quantity = new string('C', ProductoConsts.MaxCantidadLength + 30),
                brands = new string('D', ProductoConsts.MaxMarcaLength + 80),
                image_front_url = "https://example.com/" + new string('E', ProductoConsts.MaxImagenUrlLength + 100),
                categories = string.Join(", ", Enumerable.Range(1, 120).Select(i => $"categoria-muy-larga-{i:D3}")),
                ingredients_text_es = new string('G', ProductoConsts.MaxIngredientesLength + 500),
                allergens = string.Join(", ", Enumerable.Range(1, 120).Select(i => $"alergeno-muy-largo-{i:D3}")),
                nutriscore_grade = "b",
                nova_group = 2
            }
        });

        var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonConCamposLargos, Encoding.UTF8, "application/json")
            });

        var client = CrearClienteConHandler(handler);
        var dto = await client.GetByBarcodeAsync("3017620422003");
        dto.ShouldNotBeNull();

        var producto = Should.NotThrow(() => new Producto(
            Guid.NewGuid(),
            dto!.NombreEs,
            dto.Nombre,
            dto.CodigoBarras!,
            dto.Cantidad,
            dto.Marca,
            dto.ImagenUrl,
            dto.Categorias,
            dto.Ingredientes,
            dto.Alergenos,
            dto.NutriScore,
            dto.Nova));

        producto.ShouldNotBeNull();
        producto.ImagenUrl.ShouldBeNull();
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Propagar_Cancelacion_Sin_Registrar_Metrica_Cuando_Caller_Cancela()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var handler = new FakeHttpMessageHandler(_ =>
            throw new TaskCanceledException("Cancelado por el llamador", null, cts.Token));

        var client = CrearClienteConHandler(handler);

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await client.SearchByTextAsync("cafe", cancellationToken: cts.Token);
        });

        await WithUnitOfWorkAsync(async () =>
        {
            var registros = await _registroRepository.GetListAsync();
            registros.ShouldBeEmpty();
        });
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(_handler(request));
        }
    }

    private sealed class FakeLogger : ILogger<OpenFoodFactsProductCatalogClient>
    {
        public List<CapturedLogEntry> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var props = new Dictionary<string, object?>(StringComparer.Ordinal);
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (var kvp in pairs)
                {
                    if (kvp.Key != "{OriginalFormat}")
                    {
                        props[kvp.Key] = kvp.Value;
                    }
                }
            }

            Entries.Add(new CapturedLogEntry(
                logLevel,
                formatter(state, exception),
                props));
        }
    }

    private sealed record CapturedLogEntry(
        LogLevel LogLevel,
        string Message,
        IReadOnlyDictionary<string, object?> StateProperties);
}