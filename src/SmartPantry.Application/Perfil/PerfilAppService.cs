using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Identity;
using Volo.Abp.Users;

namespace SmartPantry.Perfil;

[Authorize]
public class PerfilAppService : SmartPantryAppService, IPerfilAppService
{
    private const string FotoPerfilKey = "FotoPerfil";
    private const int MaxTamanoFotoBytes = 2 * 1024 * 1024; // ~2 MB decodificados

    private static readonly string[] PrefijosMimePermitidos =
    [
        "data:image/png;base64,",
        "data:image/jpeg;base64,",
        "data:image/webp;base64,"
    ];

    private static readonly byte[] PngMagicBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegMagicBytes = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] RiffMagicBytes = [0x52, 0x49, 0x46, 0x46]; // "RIFF"
    private static readonly byte[] WebpMagicBytes = [0x57, 0x45, 0x42, 0x50]; // "WEBP"

    private readonly IdentityUserManager _userManager;

    public PerfilAppService(IdentityUserManager userManager)
    {
        _userManager = userManager;
    }

    public async Task<PerfilDto> GetAsync()
    {
        var userId = CurrentUser.GetId();
        var user = await _userManager.GetByIdAsync(userId);

        return new PerfilDto
        {
            Id = user.Id,
            UserName = user.UserName,
            Name = user.Name ?? string.Empty,
            Surname = user.Surname ?? string.Empty,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            FotoPerfil = user.GetProperty<string>(FotoPerfilKey)
        };
    }

    public async Task<PerfilDto> ActualizarPerfilAsync(ActualizarPerfilDto input)
    {
        var userId = CurrentUser.GetId();
        var user = await _userManager.GetByIdAsync(userId);

        user.Name = input.Name;
        user.Surname = input.Surname;

        if (user.Email != input.Email)
        {
            var setEmailResult = await _userManager.SetEmailAsync(user, input.Email);
            if (!setEmailResult.Succeeded)
            {
                throw new BusinessException(SmartPantryDomainErrorCodes.PerfilActualizarEmailError);
            }
        }

        if (user.PhoneNumber != input.PhoneNumber)
        {
            var setPhoneResult = await _userManager.SetPhoneNumberAsync(user, input.PhoneNumber);
            if (!setPhoneResult.Succeeded)
            {
                throw new BusinessException(SmartPantryDomainErrorCodes.PerfilActualizarTelefonoError);
            }
        }

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.PerfilActualizarError);
        }

        return new PerfilDto
        {
            Id = user.Id,
            UserName = user.UserName,
            Name = user.Name ?? string.Empty,
            Surname = user.Surname ?? string.Empty,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            FotoPerfil = user.GetProperty<string>(FotoPerfilKey)
        };
    }

    public async Task<string?> ActualizarFotoAsync(ActualizarFotoDto input)
    {
        var fotoNormalizada = ValidarYNormalizarFotoBase64(input?.FotoBase64);

        var userId = CurrentUser.GetId();
        var user = await _userManager.GetByIdAsync(userId);

        user.SetProperty(FotoPerfilKey, fotoNormalizada);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new BusinessException(SmartPantryDomainErrorCodes.PerfilActualizarFotoError);
        }

        return fotoNormalizada;
    }

    public async Task EliminarFotoAsync()
    {
        var userId = CurrentUser.GetId();
        var user = await _userManager.GetByIdAsync(userId);

        user.RemoveProperty(FotoPerfilKey);
        await _userManager.UpdateAsync(user);
    }

    private static string ValidarYNormalizarFotoBase64(string? fotoBase64)
    {
        if (string.IsNullOrWhiteSpace(fotoBase64))
        {
            throw new UserFriendlyException("La foto enviada no es válida.");
        }

        var valor = fotoBase64.Trim();

        string? prefijoCoincidente = null;
        foreach (var prefijo in PrefijosMimePermitidos)
        {
            if (valor.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
            {
                prefijoCoincidente = prefijo;
                break;
            }
        }

        if (prefijoCoincidente == null)
        {
            throw new UserFriendlyException("Solo se permiten imágenes en formato PNG, JPEG o WEBP.");
        }

        var payloadBase64 = valor[prefijoCoincidente.Length..];
        if (string.IsNullOrEmpty(payloadBase64))
        {
            throw new UserFriendlyException("El contenido de la imagen no es válido.");
        }

        if (payloadBase64.Any(char.IsWhiteSpace))
        {
            throw new UserFriendlyException("El contenido Base64 de la imagen no puede contener espacios ni saltos de línea.");
        }

        byte[] bytesDecodificados;
        try
        {
            bytesDecodificados = Convert.FromBase64String(payloadBase64);
        }
        catch (FormatException)
        {
            throw new UserFriendlyException("El formato Base64 de la imagen no es válido.");
        }

        if (bytesDecodificados.Length == 0)
        {
            throw new UserFriendlyException("La imagen está vacía.");
        }

        if (bytesDecodificados.Length > MaxTamanoFotoBytes)
        {
            throw new UserFriendlyException("La imagen no puede superar los 2 MB.");
        }

        var prefijoMinuscula = prefijoCoincidente.ToLowerInvariant();
        if (!TieneMagicBytesValidos(prefijoMinuscula, bytesDecodificados))
        {
            throw new UserFriendlyException("El archivo no corresponde a una imagen PNG, JPEG o WEBP válida.");
        }

        var base64Limpio = Convert.ToBase64String(bytesDecodificados);
        return $"{prefijoMinuscula}{base64Limpio}";
    }

    private static bool TieneMagicBytesValidos(string prefijoMinuscula, byte[] bytes)
    {
        if (prefijoMinuscula.StartsWith("data:image/png", StringComparison.Ordinal))
        {
            return bytes.Length >= PngMagicBytes.Length &&
                   bytes.AsSpan(0, PngMagicBytes.Length).SequenceEqual(PngMagicBytes);
        }

        if (prefijoMinuscula.StartsWith("data:image/jpeg", StringComparison.Ordinal))
        {
            return bytes.Length >= JpegMagicBytes.Length &&
                   bytes.AsSpan(0, JpegMagicBytes.Length).SequenceEqual(JpegMagicBytes);
        }

        if (prefijoMinuscula.StartsWith("data:image/webp", StringComparison.Ordinal))
        {
            return bytes.Length >= 12 &&
                   bytes.AsSpan(0, 4).SequenceEqual(RiffMagicBytes) &&
                   bytes.AsSpan(8, 4).SequenceEqual(WebpMagicBytes);
        }

        return false;
    }
}