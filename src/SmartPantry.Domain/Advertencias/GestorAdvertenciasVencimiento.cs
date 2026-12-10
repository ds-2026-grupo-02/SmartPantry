using SmartPantry.Despensa;
using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Timing;

namespace SmartPantry.Advertencias;

public class GestorAdvertenciasVencimiento : DomainService
{
    public const string TipoVencimientoProximo = "VencimientoProximo";
    private readonly IRepository<ItemDespensa, Guid> _pantryItemRepository;
    private readonly IRepository<AdvertenciaVencimiento, Guid> _expirationWarningRepository;
    private readonly IClock _clock;

    public GestorAdvertenciasVencimiento(
        IRepository<ItemDespensa, Guid> pantryItemRepository,
        IRepository<AdvertenciaVencimiento, Guid> expirationWarningRepository,
        IClock clock)
    {
        _pantryItemRepository = pantryItemRepository;
        _expirationWarningRepository = expirationWarningRepository;
        _clock = clock;
    }

    public async Task ProcessExpirationsAsync(DateTime? referenceDate = null, UmbralVencimiento? umbral = null)
    {
        var fechaReferencia = (referenceDate ?? _clock.Now).Date;
        var umbralEfectivo = umbral ?? UmbralVencimiento.PorDefecto();

        // 1. Consultar todos los ítems de despensa activos (no eliminados)
        var items = await _pantryItemRepository.GetListAsync();

        foreach (var item in items)
        {
            await SincronizarItemInternalAsync(item, fechaReferencia, umbralEfectivo);
        }

        // 2. Desactivar advertencias huérfanas cuyo ítem fue eliminado (soft-delete)
        var activeItemIds = items.Select(i => i.Id).ToHashSet();
        var activeWarnings = await _expirationWarningRepository.GetListAsync(
            x => x.TipoAdvertencia == TipoVencimientoProximo && x.EsActiva
        );

        foreach (var orphanWarning in activeWarnings.Where(x => !activeItemIds.Contains(x.ItemDespensaId)))
        {
            orphanWarning.Desactivar();
            await _expirationWarningRepository.UpdateAsync(orphanWarning, autoSave: true);
        }
    }

    public virtual async Task SincronizarItemAsync(
        ItemDespensa item,
        DateTime? referenceDate = null,
        UmbralVencimiento? umbral = null)
    {
        var fechaReferencia = (referenceDate ?? _clock.Now).Date;
        var umbralEfectivo = umbral ?? UmbralVencimiento.PorDefecto();
        await SincronizarItemInternalAsync(item, fechaReferencia, umbralEfectivo);
    }

    public virtual async Task DesactivarPorItemAsync(Guid itemDespensaId)
    {
        var advertenciasActivas = await _expirationWarningRepository.GetListAsync(
            x => x.ItemDespensaId == itemDespensaId && x.EsActiva
        );

        foreach (var advertencia in advertenciasActivas)
        {
            advertencia.Desactivar();
            await _expirationWarningRepository.UpdateAsync(advertencia, autoSave: true);
        }
    }

    private async Task SincronizarItemInternalAsync(
        ItemDespensa item,
        DateTime fechaReferencia,
        UmbralVencimiento umbralEfectivo)
    {
        var existingWarning = await _expirationWarningRepository.FirstOrDefaultAsync(
            x => x.ItemDespensaId == item.Id && x.TipoAdvertencia == TipoVencimientoProximo
        );

        // Si el ítem está consumido o no tiene fecha de vencimiento definida, no debe tener advertencia activa
        if (item.EsConsumido || !item.FechaVencimiento.HasValue)
        {
            if (existingWarning != null && existingWarning.EsActiva)
            {
                existingWarning.Desactivar();
                await _expirationWarningRepository.UpdateAsync(existingWarning, autoSave: true);
            }
            return;
        }

        var expirationDate = item.FechaVencimiento.Value.Date;
        var daysUntilExpiration = (expirationDate - fechaReferencia).Days;

        // Si está dentro del umbral (ej. entre 0 y 3 días de vencer, considerando día límite)
        if (daysUntilExpiration <= umbralEfectivo.Dias && daysUntilExpiration >= 0)
        {
            if (existingWarning == null)
            {
                var newWarning = new AdvertenciaVencimiento(
                    GuidGenerator.Create(),
                    item.UsuarioId,
                    item.Id,
                    TipoVencimientoProximo,
                    item.FechaVencimiento
                );
                await _expirationWarningRepository.InsertAsync(newWarning, autoSave: true);
            }
            else if (existingWarning.FechaVencimiento != item.FechaVencimiento)
            {
                // Si cambió la fecha de vencimiento, se reactiva y se resetea DescartadaPorUsuario
                existingWarning.Reactivar(item.FechaVencimiento);
                await _expirationWarningRepository.UpdateAsync(existingWarning, autoSave: true);
            }
            else if (!existingWarning.EsActiva && !existingWarning.DescartadaPorUsuario)
            {
                // Solo reactivar si fue desactivada por regla, nunca pisar un descarte del usuario
                existingWarning.Reactivar(item.FechaVencimiento);
                await _expirationWarningRepository.UpdateAsync(existingWarning, autoSave: true);
            }
        }
        else
        {
            // Si ya no está dentro del umbral (ej. vencido < 0 o fecha lejana > umbralEfectivo.Dias): desactivar advertencia
            if (existingWarning != null)
            {
                var cambioFecha = existingWarning.FechaVencimiento != item.FechaVencimiento;
                var estabaActiva = existingWarning.EsActiva;

                if (cambioFecha)
                {
                    existingWarning.ActualizarFechaVencimiento(item.FechaVencimiento);
                }

                if (estabaActiva)
                {
                    existingWarning.Desactivar();
                }

                if (cambioFecha || estabaActiva)
                {
                    await _expirationWarningRepository.UpdateAsync(existingWarning, autoSave: true);
                }
            }
        }
    }
}