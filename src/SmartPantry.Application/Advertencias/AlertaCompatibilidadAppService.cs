using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Data;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace SmartPantry.Advertencias;

[Authorize]
public class AlertaCompatibilidadAppService : SmartPantryAppService, IAlertaCompatibilidadAppService
{
    private readonly IRepository<AlertaCompatibilidadDescartada, Guid> _alertaDescartadaRepository;

    public AlertaCompatibilidadAppService(
        IRepository<AlertaCompatibilidadDescartada, Guid> alertaDescartadaRepository)
    {
        _alertaDescartadaRepository = alertaDescartadaRepository;
    }

    public async Task<ListResultDto<string>> GetClavesDescartadasAsync()
    {
        var userId = CurrentUser.GetId();
        var queryable = await _alertaDescartadaRepository.GetQueryableAsync();

        var query = queryable
            .Where(x => x.UsuarioId == userId)
            .Select(x => x.AlertaKey);

        var claves = await AsyncExecuter.ToListAsync(query);

        return new ListResultDto<string>(claves);
    }

    public async Task DescartarAsync(DescartarAlertaCompatibilidadInput input)
    {
        Check.NotNull(input, nameof(input));

        var userId = CurrentUser.GetId();
        var alertaKey = Check.NotNullOrWhiteSpace(
            input.AlertaKey,
            nameof(input.AlertaKey),
            AlertaCompatibilidadDescartadaConsts.MaxAlertaKeyLength).Trim().ToLowerInvariant();

        var existente = await _alertaDescartadaRepository.FirstOrDefaultAsync(
            x => x.UsuarioId == userId && x.AlertaKey == alertaKey);

        if (existente != null)
        {
            return;
        }

        var entidad = new AlertaCompatibilidadDescartada(
            GuidGenerator.Create(),
            userId,
            alertaKey);

        try
        {
            await _alertaDescartadaRepository.InsertAsync(entidad, autoSave: true);
        }
        catch (AbpDbConcurrencyException)
        {
            var yaExiste = await _alertaDescartadaRepository.AnyAsync(
                x => x.UsuarioId == userId && x.AlertaKey == alertaKey);

            if (!yaExiste)
            {
                throw;
            }
        }
    }
}