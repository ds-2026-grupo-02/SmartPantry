using Microsoft.AspNetCore.Authorization;
using SmartPantry.Despensa;
using SmartPantry.Productos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace SmartPantry.Advertencias;

[Authorize]
public class AdvertenciaVencimientoAppService : ApplicationService, IAdvertenciaVencimientoAppService
{
    private readonly IRepository<AdvertenciaVencimiento, Guid> _advertenciaRepository;
    private readonly IRepository<ItemDespensa, Guid> _itemDespensaRepository;
    private readonly IRepository<Producto, Guid> _productoRepository;

    public AdvertenciaVencimientoAppService(
        IRepository<AdvertenciaVencimiento, Guid> advertenciaRepository,
        IRepository<ItemDespensa, Guid> itemDespensaRepository,
        IRepository<Producto, Guid> productoRepository)
    {
        _advertenciaRepository = advertenciaRepository;
        _itemDespensaRepository = itemDespensaRepository;
        _productoRepository = productoRepository;
    }

    public async Task<ListResultDto<AdvertenciaVencimientoDto>> GetActivasAsync()
    {
        var currentUserId = CurrentUser.GetId();

        var queryable = await _advertenciaRepository.GetQueryableAsync();
        var query = queryable
            .Where(x => x.UsuarioId == currentUserId && x.EsActiva)
            .OrderBy(x => x.FechaVencimiento);

        var entidades = await AsyncExecuter.ToListAsync(query);

        if (entidades.Count == 0)
        {
            return new ListResultDto<AdvertenciaVencimientoDto>(new List<AdvertenciaVencimientoDto>());
        }

        var itemIds = entidades.Select(x => x.ItemDespensaId).Distinct().ToList();
        var itemsQueryable = await _itemDespensaRepository.GetQueryableAsync();
        var items = await AsyncExecuter.ToListAsync(
            itemsQueryable.Where(x => x.UsuarioId == currentUserId && itemIds.Contains(x.Id))
        );
        var itemsPorId = items.ToDictionary(x => x.Id);

        var advertenciasValidas = new List<AdvertenciaVencimiento>();
        foreach (var advertencia in entidades)
        {
            if (!itemsPorId.TryGetValue(advertencia.ItemDespensaId, out var item)
                || item.EsConsumido
                || !item.FechaVencimiento.HasValue)
            {
                advertencia.Desactivar();
                await _advertenciaRepository.UpdateAsync(advertencia, autoSave: true);
                continue;
            }

            advertenciasValidas.Add(advertencia);
        }

        if (advertenciasValidas.Count == 0)
        {
            return new ListResultDto<AdvertenciaVencimientoDto>(new List<AdvertenciaVencimientoDto>());
        }

        var productoIds = advertenciasValidas
            .Select(x => itemsPorId[x.ItemDespensaId].ProductoId)
            .Distinct()
            .ToList();

        var productosQueryable = await _productoRepository.GetQueryableAsync();
        var productos = await AsyncExecuter.ToListAsync(
            productosQueryable.Where(p => productoIds.Contains(p.Id))
        );
        var productosPorId = productos.ToDictionary(p => p.Id);

        var dtos = advertenciasValidas.Select(x =>
        {
            var item = itemsPorId[x.ItemDespensaId];
            productosPorId.TryGetValue(item.ProductoId, out var producto);
            var fechaEfectiva = item.FechaVencimiento ?? x.FechaVencimiento;

            return new AdvertenciaVencimientoDto
            {
                Id = x.Id,
                UsuarioId = x.UsuarioId,
                ItemDespensaId = x.ItemDespensaId,
                ProductoId = item.ProductoId,
                NombreProductoEs = producto?.NombreEs,
                NombreProductoEn = producto?.NombreEn,
                TipoAdvertencia = x.TipoAdvertencia,
                EsActiva = x.EsActiva,
                FechaVencimiento = fechaEfectiva,
                EstadoVencimiento = CalcularEstadoVencimiento(fechaEfectiva)
            };
        }).ToList();

        return new ListResultDto<AdvertenciaVencimientoDto>(dtos);
    }

    public async Task MarcarComoVistaAsync(Guid id)
    {
        var advertencia = await GetAdvertenciaDelUsuarioOThrowAsync(id);

        if (!advertencia.EsActiva && advertencia.DescartadaPorUsuario)
        {
            return;
        }

        advertencia.MarcarComoVista();
        await _advertenciaRepository.UpdateAsync(advertencia, autoSave: true);
    }

    private async Task<AdvertenciaVencimiento> GetAdvertenciaDelUsuarioOThrowAsync(Guid id)
    {
        var advertencia = await _advertenciaRepository.FindAsync(id);

        if (advertencia == null || advertencia.UsuarioId != CurrentUser.GetId())
        {
            throw new EntityNotFoundException(typeof(AdvertenciaVencimiento), id);
        }

        return advertencia;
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
}