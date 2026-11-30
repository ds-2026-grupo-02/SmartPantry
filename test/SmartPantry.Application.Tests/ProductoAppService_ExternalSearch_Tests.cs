using NSubstitute;
using Shouldly;
using SmartPantry.Advertencias;
using SmartPantry.CatalogoExterno;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Threading;
using Xunit;

namespace SmartPantry.Productos;

public class ProductoAppService_ExternalSearch_Tests
{
    private readonly IExternalProductCatalogClient _externalClientMock;
    private readonly IRepository<Producto, Guid> _productoRepositoryMock;
    private readonly IEvaluadorAdvertenciasAlimentarias _evaluadorMock;
    private readonly ProductoAppService _productoAppService;
    private readonly ICancellationTokenProvider _cancellationTokenProvider = Substitute.For<ICancellationTokenProvider>();

    public ProductoAppService_ExternalSearch_Tests()
    {
        _externalClientMock = Substitute.For<IExternalProductCatalogClient>();
        _productoRepositoryMock = Substitute.For<IRepository<Producto, Guid>>();
        _evaluadorMock = Substitute.For<IEvaluadorAdvertenciasAlimentarias>();
        _productoAppService = new ProductoAppService(
            _productoRepositoryMock,
            _externalClientMock,
            _evaluadorMock,
            _cancellationTokenProvider
        );
    }

    [Fact]
    public async Task SearchByBarcodeAsync_Deberia_Retornar_ProductoDto_Cuando_Existe_En_API_Externa()
    {
        var barcodeValido = "3017620422003";
        var mockExternalDto = new ExternalProductDto
        {
            CodigoBarras = barcodeValido,
            Nombre = "Nutella",
            NombreEs = "Nutella",
            Cantidad = "400 g",
            Marca = "Ferrero",
            ImagenUrl = "https://images.openfoodfacts.org/nutella.jpg",
            Categorias = "Untables, Chocolates",
            Ingredientes = "Azúcar, aceite de palma, avellanas",
            Alergenos = "milk, nuts, soybeans",
            NutriScore = "E",
            Nova = 4
        };

        _externalClientMock.GetByBarcodeAsync(barcodeValido, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ExternalProductDto?>(mockExternalDto));

        var result = await _productoAppService.SearchByBarcodeAsync(new SearchProductInputDto { CodigoBarras = barcodeValido });
        result.ShouldNotBeNull();
        result.CodigoBarras.ShouldBe(barcodeValido);
        result.Nombre.ShouldBe("Nutella");
    }

    [Fact]
    public async Task SearchByBarcodeAsync_Deberia_Adjuntar_La_Advertencia_Alimentaria_Del_Evaluador()
    {
        var barcode = "3017620422003";
        var externo = new ExternalProductDto
        {
            CodigoBarras = barcode,
            Nombre = "Nutella",
            Ingredientes = "Azúcar, leche",
            Alergenos = "milk"
        };
        var esperada = new AdvertenciaAlimentariaDto { Estado = EstadoAdvertenciaAlimentaria.ConAdvertencias };

        _externalClientMock.GetByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ExternalProductDto?>(externo));
        _evaluadorMock.EvaluarAsync("Azúcar, leche", "milk").Returns(Task.FromResult(esperada));

        var result = await _productoAppService.SearchByBarcodeAsync(new SearchProductInputDto { CodigoBarras = barcode });

        result.ShouldNotBeNull();
        result!.Advertencia.ShouldBeSameAs(esperada);
    }

    [Fact]
    public async Task SearchByBarcodeAsync_Deberia_Lanzar_UserFriendlyException_Cuando_Producto_No_Existe()
    {
        var barcodeInexistente = "0000000000000";

        _externalClientMock.GetByBarcodeAsync(barcodeInexistente, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ExternalProductDto?>(null));

        var input = new SearchProductInputDto { CodigoBarras = barcodeInexistente };

        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SearchByBarcodeAsync(input);
        });
    }

    [Fact]
    public async Task SearchByBarcodeAsync_Deberia_Lanzar_Excepcion_Si_Input_Es_Invalido_O_Vacio()
    {
        var inputVacio = new SearchProductInputDto { CodigoBarras = "" };

        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SearchByBarcodeAsync(inputVacio);
        });
    }

    [Fact]
    public async Task SearchByBarcodeAsync_Deberia_Preservar_Campos_Nulos_Cuando_Proveedor_No_Informa_Datos()
    {
        var barcode = "1234567890123";
        var mockExternalDto = new ExternalProductDto
        {
            Nombre = "Galletitas",
            Marca = null,
            ImagenUrl = null
        };

        _externalClientMock.GetByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ExternalProductDto?>(mockExternalDto));

        var result = await _productoAppService.SearchByBarcodeAsync(new SearchProductInputDto { CodigoBarras = barcode });

        result.ShouldNotBeNull();
        result.Nombre.ShouldBe("Galletitas");
        result.Marca.ShouldBeNull();
        result.ImagenUrl.ShouldBeNull();
    }

    [Fact]
    public async Task SaveFromExternalAsync_Deberia_Lanzar_UserFriendlyException_Si_Input_Es_Vacio()
    {
        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SaveFromExternalAsync(new SearchProductInputDto { CodigoBarras = "   " });
        });
    }

    [Fact]
    public async Task SaveFromExternalAsync_Deberia_Lanzar_UserFriendlyException_Cuando_Producto_No_Existe_En_API_Externa()
    {
        var barcode = "0000000000001";
        _productoRepositoryMock
            .FirstOrDefaultAsync(Arg.Any<Expression<Func<Producto, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Producto?>(null));
        _externalClientMock.GetByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ExternalProductDto?>(null));

        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SaveFromExternalAsync(new SearchProductInputDto { CodigoBarras = barcode });
        });
    }

    [Fact]
    public async Task SaveFromExternalAsync_Deberia_Lanzar_UserFriendlyException_Cuando_Producto_Externo_No_Tiene_Nombre()
    {
        var barcode = "0000000000002";
        _productoRepositoryMock
            .FirstOrDefaultAsync(Arg.Any<Expression<Func<Producto, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Producto?>(null));
        _externalClientMock.GetByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ExternalProductDto?>(new ExternalProductDto
            {
                CodigoBarras = barcode,
                Nombre = null,
                NombreEs = null,
                Marca = "Marca sin nombre"
            }));

        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SaveFromExternalAsync(new SearchProductInputDto { CodigoBarras = barcode });
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Retornar_Resultados_Paginados_Y_Normalizar_Parametros()
    {
        var esperado = new ResultadoBusquedaCatalogoExternoDto
        {
            Items = new[]
            {
                new ExternalProductDto
                {
                    CodigoBarras = "3017620422003",
                    Nombre = "Nutella",
                    NombreEs = "Nutella",
                    Marca = "ferrero",
                    Categorias = "untables, chocolates",
                    NutriScore = "E",
                    Nova = 4
                }
            },
            TotalResultados = 42,
            Pagina = 2,
            TamanioPagina = 10,
            TotalPaginas = 5
        };

        _externalClientMock
            .SearchByTextAsync(
                "nutella",
                2,
                10,
                Arg.Is<IReadOnlyList<string>?>(langs => langs != null && langs.SequenceEqual(new[] { "es", "en" })),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(esperado));

        var result = await _productoAppService.SearchByTextAsync(new BuscarProductoPorTextoInputDto
        {
            Texto = "  nutella  ",
            Pagina = 2,
            TamanioPagina = 10,
            Idiomas = new List<string> { " ES ", "en", "es", "   " }
        });

        result.ShouldNotBeNull();
        result.TotalResultados.ShouldBe(42);
        result.Pagina.ShouldBe(2);
        result.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Enviar_Idiomas_Nulos_Cuando_No_Se_Especifican()
    {
        var esperado = new ResultadoBusquedaCatalogoExternoDto
        {
            Items = Array.Empty<ExternalProductDto>(),
            TotalResultados = 0,
            Pagina = 1,
            TamanioPagina = 20,
            TotalPaginas = 0
        };

        _externalClientMock
            .SearchByTextAsync("cafe", 1, 20, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(esperado));

        var result = await _productoAppService.SearchByTextAsync(new BuscarProductoPorTextoInputDto
        {
            Texto = "cafe",
            Idiomas = new List<string> { "   ", "" }
        });

        result.Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("", 1, 20)]
    [InlineData("   ", 1, 20)]
    [InlineData("cafe", 0, 20)]
    [InlineData("cafe", 1, 0)]
    [InlineData("cafe", 1, 51)]
    [InlineData("cafe", 500, 50)]
    public async Task SearchByTextAsync_Deberia_Lanzar_UserFriendlyException_Ante_Entradas_Invalidas(
        string texto,
        int pagina,
        int tamanioPagina)
    {
        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SearchByTextAsync(new BuscarProductoPorTextoInputDto
            {
                Texto = texto,
                Pagina = pagina,
                TamanioPagina = tamanioPagina
            });
        });
    }

    [Fact]
    public async Task SearchByTextAsync_Deberia_Lanzar_UserFriendlyException_Cuando_Texto_Supera_200_Caracteres()
    {
        await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SearchByTextAsync(new BuscarProductoPorTextoInputDto
            {
                Texto = new string('a', 201)
            });
        });
    }

    [Theory]
    [InlineData(TipoErrorCatalogoExterno.RateLimited, SmartPantryDomainErrorCodes.CatalogoExternoRateLimit)]
    [InlineData(TipoErrorCatalogoExterno.Timeout, SmartPantryDomainErrorCodes.CatalogoExternoTimeout)]
    [InlineData(TipoErrorCatalogoExterno.ProveedorNoDisponible, SmartPantryDomainErrorCodes.CatalogoExternoNoDisponible)]
    public async Task SearchByTextAsync_Deberia_Traducir_Fallas_Externas_A_UserFriendlyException_Con_Codigo(
        TipoErrorCatalogoExterno tipoError,
        string codigoEsperado)
    {
        _externalClientMock
            .SearchByTextAsync("cafe", 1, 20, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ResultadoBusquedaCatalogoExternoDto>(
                new CatalogoExternoException(tipoError, "Error simulado")));

        var ex = await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SearchByTextAsync(new BuscarProductoPorTextoInputDto { Texto = "cafe" });
        });

        ex.Code.ShouldBe(codigoEsperado);
    }

    [Theory]
    [InlineData(TipoErrorCatalogoExterno.RateLimited, SmartPantryDomainErrorCodes.CatalogoExternoRateLimit)]
    [InlineData(TipoErrorCatalogoExterno.Timeout, SmartPantryDomainErrorCodes.CatalogoExternoTimeout)]
    [InlineData(TipoErrorCatalogoExterno.ProveedorNoDisponible, SmartPantryDomainErrorCodes.CatalogoExternoNoDisponible)]
    public async Task SearchByBarcodeAsync_Deberia_Traducir_Fallas_Externas_A_UserFriendlyException_Con_Codigo(
        TipoErrorCatalogoExterno tipoError,
        string codigoEsperado)
    {
        _externalClientMock
            .GetByBarcodeAsync("3017620422003", Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ExternalProductDto?>(
                new CatalogoExternoException(tipoError, "Error simulado")));

        var ex = await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SearchByBarcodeAsync(new SearchProductInputDto { CodigoBarras = "3017620422003" });
        });

        ex.Code.ShouldBe(codigoEsperado);
    }

    [Theory]
    [InlineData(TipoErrorCatalogoExterno.RateLimited, SmartPantryDomainErrorCodes.CatalogoExternoRateLimit)]
    [InlineData(TipoErrorCatalogoExterno.Timeout, SmartPantryDomainErrorCodes.CatalogoExternoTimeout)]
    [InlineData(TipoErrorCatalogoExterno.ProveedorNoDisponible, SmartPantryDomainErrorCodes.CatalogoExternoNoDisponible)]
    public async Task SaveFromExternalAsync_Deberia_Traducir_Fallas_Externas_A_UserFriendlyException_Con_Codigo(
        TipoErrorCatalogoExterno tipoError,
        string codigoEsperado)
    {
        var barcode = "3017620422003";
        _productoRepositoryMock
            .FirstOrDefaultAsync(Arg.Any<Expression<Func<Producto, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Producto?>(null));
        _externalClientMock
            .GetByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ExternalProductDto?>(
                new CatalogoExternoException(tipoError, "Error simulado")));

        var ex = await Should.ThrowAsync<UserFriendlyException>(async () =>
        {
            await _productoAppService.SaveFromExternalAsync(new SearchProductInputDto { CodigoBarras = barcode });
        });

        ex.Code.ShouldBe(codigoEsperado);
    }

    // --- NUEVOS TESTS ESPECÍFICOS PARA CUMPLIR CON LOS CRITERIOS DE PROPAGACIÓN DE TOKEN Y CANCELACIÓN ---

    [Fact]
    public async Task Should_Propagate_CancellationToken_On_SearchByBarcodeAsync()
    {
        using var cts = new CancellationTokenSource();
        _cancellationTokenProvider.Token.Returns(cts.Token);

        const string barcode = "3017620422099";
        _externalClientMock.GetByBarcodeAsync(barcode, cts.Token)
            .Returns(Task.FromResult<ExternalProductDto?>(new ExternalProductDto
            {
                CodigoBarras = barcode,
                NombreEs = "Test Token Barcode"
            }));

        await _productoAppService.SearchByBarcodeAsync(new SearchProductInputDto { CodigoBarras = barcode });

        await _externalClientMock.Received(1).GetByBarcodeAsync(barcode, cts.Token);
    }

    [Fact]
    public async Task Should_Propagate_CancellationToken_On_SearchByTextAsync()
    {
        using var cts = new CancellationTokenSource();
        _cancellationTokenProvider.Token.Returns(cts.Token);

        _externalClientMock.SearchByTextAsync("nutella", 1, 10, Arg.Any<IReadOnlyList<string>?>(), cts.Token)
            .Returns(Task.FromResult(new ResultadoBusquedaCatalogoExternoDto()));

        await _productoAppService.SearchByTextAsync(new BuscarProductoPorTextoInputDto
        {
            Texto = "nutella",
            Pagina = 1,
            TamanioPagina = 10
        });

        await _externalClientMock.Received(1)
            .SearchByTextAsync("nutella", 1, 10, Arg.Any<IReadOnlyList<string>?>(), cts.Token);
    }


    [Fact]
    public async Task Should_Propagate_OperationCanceledException_Without_Translating_To_Timeout()
    {
        using var cts = new CancellationTokenSource();
        _cancellationTokenProvider.Token.Returns(cts.Token);

        const string barcode = "3017620422099";

        _externalClientMock.GetByBarcodeAsync(barcode, cts.Token)
            .Returns(Task.FromException<ExternalProductDto?>(new OperationCanceledException(cts.Token)));

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await _productoAppService.SearchByBarcodeAsync(new SearchProductInputDto { CodigoBarras = barcode });
        });
    }
}