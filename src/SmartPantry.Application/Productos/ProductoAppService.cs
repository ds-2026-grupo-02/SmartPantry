using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;
using Microsoft.AspNetCore.Authorization;
using SmartPantry.Advertencias;
using SmartPantry.CatalogoExterno;
using SmartPantry.Localization;
using Volo.Abp.Threading;

namespace SmartPantry.Productos;

[Authorize]
public class ProductoAppService :
    CrudAppService<
        Producto,
        ProductoDto,
        Guid,
        PagedAndSortedResultRequestDto,
        CreateUpdateProductoDto>,
    IProductoAppService
{
    private readonly IRepository<Producto, Guid> _productoRepository;
    private readonly IExternalProductCatalogClient _externalProductCatalogClient;
    private readonly IEvaluadorAdvertenciasAlimentarias _evaluadorAdvertencias;
    private readonly ICancellationTokenProvider _cancellationTokenProvider;

    public ProductoAppService(
        IRepository<Producto, Guid> repository,
        IExternalProductCatalogClient externalProductCatalogClient,
        IEvaluadorAdvertenciasAlimentarias evaluadorAdvertencias,
        ICancellationTokenProvider cancellationTokenProvider)
        : base(repository)
    {
        _productoRepository = repository;
        _externalProductCatalogClient = externalProductCatalogClient;
        _evaluadorAdvertencias = evaluadorAdvertencias;
        _cancellationTokenProvider = cancellationTokenProvider;
        LocalizationResource = typeof(SmartPantryResource);
    }

    public override async Task<ProductoDto> CreateAsync(CreateUpdateProductoDto input)
    {
        var codigoBarras = input.CodigoBarras.Trim();

        if (await _productoRepository.AnyAsync(p => p.CodigoBarras == codigoBarras))
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoCodigoBarrasDuplicado)
                .WithData("CodigoBarras", codigoBarras);
        }

        var producto = new Producto(
            GuidGenerator.Create(),
            input.NombreEs,
            input.NombreEn,
            codigoBarras,
            input.Cantidad,
            input.Marca,
            input.ImagenUrl,
            input.Categorias,
            input.Ingredientes,
            input.Alergenos,
            input.NutriScore,
            input.Nova
        );

        await _productoRepository.InsertAsync(producto, autoSave: true);
        return await MapearConAdvertenciaAsync(producto);
    }

    public override async Task<ProductoDto> UpdateAsync(Guid id, CreateUpdateProductoDto input)
    {
        var producto = await _productoRepository.GetAsync(id);
        var codigoBarras = input.CodigoBarras.Trim();

        if (await _productoRepository.AnyAsync(p => p.CodigoBarras == codigoBarras && p.Id != id))
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoCodigoBarrasDuplicado)
                .WithData("CodigoBarras", codigoBarras);
        }

        producto.ModificarDatos(
            input.NombreEs,
            input.NombreEn,
            codigoBarras,
            input.Cantidad,
            input.Marca,
            input.ImagenUrl,
            input.Categorias,
            input.Ingredientes,
            input.Alergenos,
            input.NutriScore,
            input.Nova
        );

        await _productoRepository.UpdateAsync(producto, autoSave: true);
        return await MapearConAdvertenciaAsync(producto);
    }

    public override async Task<ProductoDto> GetAsync(Guid id)
    {
        var dto = await base.GetAsync(id);
        dto.Advertencia = await _evaluadorAdvertencias.EvaluarAsync(dto.Ingredientes, dto.Alergenos);
        return dto;
    }

    public async Task<ProductoDto?> FindByBarcodeAsync(string codigoBarras)
    {
        if (string.IsNullOrWhiteSpace(codigoBarras))
        {
            return null;
        }

        var codigoLimpio = codigoBarras.Trim();
        var producto = await _productoRepository.FirstOrDefaultAsync(
            p => p.CodigoBarras == codigoLimpio,
            _cancellationTokenProvider.Token);
        if (producto == null)
        {
            return null;
        }

        return await MapearConAdvertenciaAsync(producto);
    }

    public async Task<ExternalProductDto?> SearchByBarcodeAsync(SearchProductInputDto input)
    {
        if (input == null || string.IsNullOrWhiteSpace(input.CodigoBarras))
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoCodigoBarrasRequerido);
        }

        var externalProduct = await EjecutarConsultaCatalogoExternoAsync(
            () => _externalProductCatalogClient.GetByBarcodeAsync(input.CodigoBarras.Trim(), _cancellationTokenProvider.Token));

        if (externalProduct == null)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoNoEncontradoCatalogoExterno)
                .WithData("CodigoBarras", input.CodigoBarras);
        }

        externalProduct.Advertencia = await _evaluadorAdvertencias.EvaluarAsync(
            externalProduct.Ingredientes,
            externalProduct.Alergenos);

        return externalProduct;
    }

    public async Task<ResultadoBusquedaCatalogoExternoDto> SearchByTextAsync(BuscarProductoPorTextoInputDto input)
    {
        if (input == null || string.IsNullOrWhiteSpace(input.Texto))
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.TextoBusquedaRequerido);
        }

        var texto = input.Texto.Trim();
        if (texto.Length > 200)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.TextoBusquedaDemasiadoLargo);
        }

        if (input.Pagina < 1)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.PaginaInvalida);
        }

        if (input.TamanioPagina < 1 || input.TamanioPagina > BuscarProductoPorTextoInputDto.TamanioPaginaMaximo)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.TamanioPaginaInvalido);
        }

        if ((long)input.Pagina * input.TamanioPagina > BuscarProductoPorTextoInputDto.VentanaMaximaResultados)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.VentanaPaginacionExcedida);
        }

        IReadOnlyList<string>? idiomas = input.Idiomas?
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(i => i.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (idiomas != null && idiomas.Count == 0)
        {
            idiomas = null;
        }

        var resultado = await EjecutarConsultaCatalogoExternoAsync(
            () => _externalProductCatalogClient.SearchByTextAsync(
                texto,
                input.Pagina,
                input.TamanioPagina,
                idiomas,
                _cancellationTokenProvider.Token));

        return resultado ?? new ResultadoBusquedaCatalogoExternoDto
        {
            Items = Array.Empty<ExternalProductDto>(),
            TotalResultados = 0,
            Pagina = input.Pagina,
            TamanioPagina = input.TamanioPagina,
            TotalPaginas = 0
        };
    }

    public async Task<ProductoDto> SaveFromExternalAsync(SearchProductInputDto input)
    {
        if (input == null || string.IsNullOrWhiteSpace(input.CodigoBarras))
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoCodigoBarrasRequerido);
        }

        var codigoBarras = input.CodigoBarras.Trim();

        var existente = await _productoRepository.FirstOrDefaultAsync(p => p.CodigoBarras == codigoBarras);
        if (existente != null)
        {
            return await MapearConAdvertenciaAsync(existente);
        }

        var externalProduct = await EjecutarConsultaCatalogoExternoAsync(
            () => _externalProductCatalogClient.GetByBarcodeAsync(codigoBarras, _cancellationTokenProvider.Token));

        if (externalProduct == null)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoNoEncontradoCatalogoExterno)
                .WithData("CodigoBarras", codigoBarras);
        }

        if (string.IsNullOrWhiteSpace(externalProduct.NombreEs) && string.IsNullOrWhiteSpace(externalProduct.Nombre))
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.ProductoSinNombreValido)
                .WithData("CodigoBarras", codigoBarras);
        }

        var producto = new Producto(
            GuidGenerator.Create(),
            externalProduct.NombreEs,
            externalProduct.Nombre,
            codigoBarras,
            externalProduct.Cantidad,
            externalProduct.Marca,
            externalProduct.ImagenUrl,
            externalProduct.Categorias,
            externalProduct.Ingredientes,
            externalProduct.Alergenos,
            externalProduct.NutriScore,
            externalProduct.Nova
        );

        await _productoRepository.InsertAsync(producto, autoSave: true);
        return await MapearConAdvertenciaAsync(producto);
    }

    private async Task<ProductoDto> MapearConAdvertenciaAsync(Producto producto)
    {
        var dto = MapToGetOutputDto(producto);
        dto.Advertencia = await _evaluadorAdvertencias.EvaluarAsync(
            producto.Ingredientes,
            producto.Alergenos);
        return dto;
    }

    private static async Task<T> EjecutarConsultaCatalogoExternoAsync<T>(Func<Task<T>> accion)
    {
        try
        {
            return await accion();
        }
        catch (CatalogoExternoException ex)
        {
            throw TraducirErrorCatalogoExterno(ex);
        }
    }

    private static BusinessException TraducirErrorCatalogoExterno(CatalogoExternoException ex)
    {
        return ex.TipoError switch
        {
            TipoErrorCatalogoExterno.RateLimited => new BusinessException(SmartPantryDomainErrorCodes.CatalogoExternoRateLimit),
            TipoErrorCatalogoExterno.Timeout => new BusinessException(SmartPantryDomainErrorCodes.CatalogoExternoTimeout),
            _ => new BusinessException(SmartPantryDomainErrorCodes.CatalogoExternoNoDisponible)
        };
    }
}