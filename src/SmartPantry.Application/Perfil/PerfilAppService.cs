using System;
using System.Collections.Generic;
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

    private static readonly Dictionary<string, string> PrefijosMimePermitidos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["data:image/png;base64,"] = "image/png",
        ["data:image/jpeg;base64,"] = "image/jpeg",
        ["data:image/webp;base64,"] = "image/webp"
    };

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
        foreach (var prefijo in PrefijosMimePermitidos.Keys)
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

        var payloadBase64 = valor[prefijoCoincidente.Length..].Trim();
        if (string.IsNullOrWhiteSpace(payloadBase64))
        {
            throw new UserFriendlyException("El contenido de la imagen no es válido.");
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

        return $"{prefijoCoincidente.ToLowerInvariant()}{payloadBase64}";
    }
}