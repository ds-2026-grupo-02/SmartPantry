using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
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

        var claves = queryable
            .Where(x => x.UsuarioId == userId)
            .Select(x => x.AlertaKey)
            .Distinct()
            .ToList();

        return new ListResultDto<string>(claves);
    }

    public async Task DescartarAsync(DescartarAlertaCompatibilidadInput input)
    {
        var userId = CurrentUser.GetId();
        var alertaKey = input.AlertaKey?.Trim();   //lo normaliza

        if (string.IsNullOrWhiteSpace(alertaKey))
        {
            return;
        }

        var existente = await _alertaDescartadaRepository.FirstOrDefaultAsync(
            x => x.UsuarioId == userId && x.AlertaKey == alertaKey);

        if (existente != null)
        {
            return;
        }

        // si no existe registro para (userId, alertaKey) lo crea

        var entidad = new AlertaCompatibilidadDescartada(
            GuidGenerator.Create(),
            userId,
            alertaKey);

        await _alertaDescartadaRepository.InsertAsync(entidad, autoSave: true);
    }
}