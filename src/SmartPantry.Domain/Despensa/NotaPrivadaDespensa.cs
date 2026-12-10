using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace SmartPantry.Despensa;

public class NotaPrivadaDespensa : FullAuditedEntity<Guid>
{
    public const int MaxContenidoLength = 500;

    public Guid ItemDespensaId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string Contenido { get; private set; } = string.Empty;

    protected NotaPrivadaDespensa() { }

    public NotaPrivadaDespensa(
        Guid id,
        Guid itemDespensaId,
        Guid usuarioId,
        string contenido)
        : base(id)
    {
        ItemDespensaId = itemDespensaId;
        UsuarioId = usuarioId;
        ActualizarContenido(contenido);
    }

    public void ActualizarContenido(string contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido))
        {
            throw new ArgumentException("La nota privada no puede estar vacía.", nameof(contenido));
        }

        var limpio = contenido.Trim();

        if (limpio.Length > MaxContenidoLength)
        {
            throw new ArgumentException(
                $"La nota privada no puede superar los {MaxContenidoLength} caracteres.",
                nameof(contenido));
        }

        Contenido = limpio;
    }
}