using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace SmartPantry.Advertencias;

public class AlertaCompatibilidadDescartada : CreationAuditedEntity<Guid>
{
    public Guid UsuarioId { get; private set; }
    public string AlertaKey { get; private set; } = string.Empty;

    protected AlertaCompatibilidadDescartada()
    {
    }

    public AlertaCompatibilidadDescartada(
        Guid id,
        Guid usuarioId,
        string alertaKey)
        : base(id)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El ID de usuario no puede estar vacío.", nameof(usuarioId));
        }

        UsuarioId = usuarioId;
        AlertaKey = Check.NotNullOrWhiteSpace(
            alertaKey,
            nameof(alertaKey),
            AlertaCompatibilidadDescartadaConsts.MaxAlertaKeyLength).Trim().ToLowerInvariant();
    }
}