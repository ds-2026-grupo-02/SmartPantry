using Microsoft.AspNetCore.Authorization;
using SmartPantry.Advertencias;
using SmartPantry.Productos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace SmartPantry.Despensa;

[Authorize]
public class DespensaAppService : SmartPantryAppService, IDespensaAppService
{
    private readonly IRepository<ItemDespensa, Guid> _itemDespensaRepository;
    private readonly IRepository<Producto, Guid> _productoRepository;
    private readonly IRepository<NotaPrivadaDespensa, Guid> _notaPrivadaRepository;
    private readonly IEvaluadorAdvertenciasAlimentarias _evaluadorAdvertencias;
    private readonly GestorAdvertenciasVencimiento _gestorAdvertencias;

    public DespensaAppService(
        IRepository<ItemDespensa, Guid> pantryItemRepository,
        IRepository<Producto, Guid> productoRepository,
        IRepository<NotaPrivadaDespensa, Guid> notaPrivadaRepository,
        IEvaluadorAdvertenciasAlimentarias evaluadorAdvertencias,
        GestorAdvertenciasVencimiento gestorAdvertencias)
    {
        _itemDespensaRepository = pantryItemRepository;
        _productoRepository = productoRepository;
        _notaPrivadaRepository = notaPrivadaRepository;
        _evaluadorAdvertencias = evaluadorAdvertencias;
        _gestorAdvertencias = gestorAdvertencias;
    }

    public async Task<PagedResultDto<DespensaDto>> GetListAsync(GetDespensaListInput input)
    {
        var currentUserId = CurrentUser.GetId();
        var queryable = await _itemDespensaRepository.GetQueryableAsync();
        var userQuery = queryable.Where(x => x.UsuarioId == currentUserId);

        if (input.SoloConsumidos == true)
        {
            userQuery = userQuery.Where(x => x.EsConsumido);
        }
        else
        {
            userQuery = userQuery.Where(x => !x.EsConsumido);
        }

        var totalCount = await AsyncExecuter.CountAsync(userQuery);

        var orderedQuery = userQuery
            .OrderBy(x => x.FechaVencimiento == null)
            .ThenBy(x => x.FechaVencimiento)
            .ThenByDescending(x => x.CreationTime)
            .ThenBy(x => x.Id);

        var items = await AsyncExecuter.ToListAsync(
            orderedQuery.Skip(input.SkipCount).Take(input.MaxResultCount)
        );

        var productoIds = items.Select(x => x.ProductoId).Distinct().ToList();
        var productos = (productoIds.Count > 0
            ? await _productoRepository.GetListAsync(p => productoIds.Contains(p.Id))
            : null) ?? new List<Producto>();

        var productosPorId = productos.ToDictionary(p => p.Id);

        var advertenciasPorProducto = input.SoloConsumidos != true
            ? await _evaluadorAdvertencias.EvaluarLoteAsync(
                  productos.Select(p => (p.Id, p.Ingredientes, p.Alergenos)))
              ?? new Dictionary<Guid, AdvertenciaAlimentariaDto>()
            : new Dictionary<Guid, AdvertenciaAlimentariaDto>();

        var dtos = items.Select(item =>
        {
            var dto = ObjectMapper.Map<ItemDespensa, DespensaDto>(item);
            if (productosPorId.TryGetValue(dto.ProductoId, out var producto))
            {
                dto.NombreProductoEs = producto.NombreEs;
                dto.NombreProductoEn = producto.NombreEn;
                dto.CantidadProducto = producto.Cantidad;
            }

            if (advertenciasPorProducto.TryGetValue(dto.ProductoId, out var advertencia))
            {
                dto.Advertencia = advertencia;
            }

            dto.EstadoVencimiento = CalcularEstadoVencimiento(dto.FechaVencimiento);
            return dto;
        }).ToList();

        return new PagedResultDto<DespensaDto>(totalCount, dtos);
    }

    public async Task<DespensaDto> CreateAsync(CreateDespensaDto input)
    {
        var currentUserId = CurrentUser.GetId();

        // Validar que el producto exista (lanza EntityNotFoundException/404 si no existe)
        var producto = await _productoRepository.GetAsync(input.ProductoId);

        var item = new ItemDespensa(
            GuidGenerator.Create(),
            currentUserId,
            input.ProductoId,
            input.FechaVencimiento
        );

        await _itemDespensaRepository.InsertAsync(item);
        await _gestorAdvertencias.SincronizarItemAsync(item);

        var dto = ObjectMapper.Map<ItemDespensa, DespensaDto>(item);
        dto.NombreProductoEs = producto.NombreEs;
        dto.NombreProductoEn = producto.NombreEn;
        dto.CantidadProducto = producto.Cantidad;
        dto.EstadoVencimiento = CalcularEstadoVencimiento(dto.FechaVencimiento);

        // Contrastar el producto con las preferencias del usuario (RF-12)
        dto.Advertencia = await _evaluadorAdvertencias.EvaluarAsync(
            producto.Ingredientes,
            producto.Alergenos);

        return dto;
    }

    public async Task<DespensaDto> UpdateAsync(Guid id, UpdateDespensaDto input)
    {
        var item = await GetItemDelUsuarioOThrowAsync(id);
        item.ActualizarFechaVencimiento(input.FechaVencimiento);

        await _itemDespensaRepository.UpdateAsync(item);
        await _gestorAdvertencias.SincronizarItemAsync(item);

        var dto = ObjectMapper.Map<ItemDespensa, DespensaDto>(item);
        var producto = await _productoRepository.FindAsync(dto.ProductoId);
        if (producto != null)
        {
            dto.NombreProductoEs = producto.NombreEs;
            dto.NombreProductoEn = producto.NombreEn;
            dto.CantidadProducto = producto.Cantidad;
            dto.Advertencia = await _evaluadorAdvertencias.EvaluarAsync(
                producto.Ingredientes,
                producto.Alergenos);
        }

        dto.EstadoVencimiento = CalcularEstadoVencimiento(dto.FechaVencimiento);
        return dto;
    }

    public async Task MarcarConsumidoAsync(Guid id)
    {
        var item = await GetItemDelUsuarioOThrowAsync(id);
        item.MarcarComoConsumido();
        await _itemDespensaRepository.UpdateAsync(item);
        await _gestorAdvertencias.DesactivarPorItemAsync(item.Id);
    }

    public async Task DeleteAsync(Guid id)
    {
        var item = await GetItemDelUsuarioOThrowAsync(id);
        await _itemDespensaRepository.DeleteAsync(item);
        await _gestorAdvertencias.DesactivarPorItemAsync(item.Id);
    }

    public async Task<NotaPrivadaDto?> GetNotaPrivadaAsync(Guid itemId)
    {
        await GetItemDelUsuarioOThrowAsync(itemId);
        var currentUserId = CurrentUser.GetId();
        var nota = await _notaPrivadaRepository.FirstOrDefaultAsync(x =>
            x.ItemDespensaId == itemId && x.UsuarioId == currentUserId);

        if (nota == null)
        {
            return null;
        }

        return new NotaPrivadaDto
        {
            Id = nota.Id,
            ItemDespensaId = nota.ItemDespensaId,
            Contenido = nota.Contenido
        };
    }

    public async Task<NotaPrivadaDto> GuardarNotaPrivadaAsync(Guid itemId, GuardarNotaPrivadaDto input)
    {
        await GetItemDelUsuarioOThrowAsync(itemId);
        var currentUserId = CurrentUser.GetId();
        var nota = await _notaPrivadaRepository.FirstOrDefaultAsync(x =>
            x.ItemDespensaId == itemId && x.UsuarioId == currentUserId);

        if (nota == null)
        {
            nota = new NotaPrivadaDespensa(
                GuidGenerator.Create(),
                itemId,
                currentUserId,
                input.Contenido
            );
            await _notaPrivadaRepository.InsertAsync(nota, autoSave: true);
        }
        else
        {
            nota.ActualizarContenido(input.Contenido);
            await _notaPrivadaRepository.UpdateAsync(nota, autoSave: true);
        }

        return new NotaPrivadaDto
        {
            Id = nota.Id,
            ItemDespensaId = nota.ItemDespensaId,
            Contenido = nota.Contenido
        };
    }

    public async Task EliminarNotaPrivadaAsync(Guid itemId)
    {
        await GetItemDelUsuarioOThrowAsync(itemId);
        var currentUserId = CurrentUser.GetId();
        var nota = await _notaPrivadaRepository.FirstOrDefaultAsync(x =>
            x.ItemDespensaId == itemId && x.UsuarioId == currentUserId);

        if (nota != null)
        {
            await _notaPrivadaRepository.DeleteAsync(nota, autoSave: true);
        }
    }

    private EstadoVencimiento CalcularEstadoVencimiento(DateTime? fechaVencimiento)
    {
        if (!fechaVencimiento.HasValue)
        {
            return EstadoVencimiento.SinFecha;
        }

        var hoy = Clock.Now.Date;
        var vencimiento = fechaVencimiento.Value.Date;
        var diasRestantes = (vencimiento - hoy).Days;

        if (diasRestantes < 0)
        {
            return EstadoVencimiento.Vencido;
        }

        if (diasRestantes <= UmbralVencimiento.DiasPorDefecto)
        {
            return EstadoVencimiento.ProximoAVencer;
        }

        return EstadoVencimiento.Vigente;
    }

    private async Task<ItemDespensa> GetItemDelUsuarioOThrowAsync(Guid id)
    {
        var item = await _itemDespensaRepository.FindAsync(id);
        if (item == null || item.UsuarioId != CurrentUser.GetId())
        {
            throw new EntityNotFoundException(typeof(ItemDespensa), id);
        }

        return item;
    }
}