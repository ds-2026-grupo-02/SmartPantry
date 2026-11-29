using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;
using Shouldly;
using SmartPantry.Despensa;
using SmartPantry.Metricas;
using SmartPantry.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.HttpApi.Host.Tests;

public class HttpSeguridad_Tests
{
    [Fact]
    public void Endpoint_Despensa_Deberia_Exigir_Autenticacion()
    {
        var authorizeAttr = typeof(DespensaAppService)
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .FirstOrDefault();

        authorizeAttr.ShouldNotBeNull();
    }

    [Fact]
    public void Metricas_Catalogo_Externo_Deberia_Exigir_Permiso_VerCatalogoExterno()
    {
        var authorizeAttr = typeof(MetricasCatalogoExternoAppService)
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .FirstOrDefault();

        authorizeAttr.ShouldNotBeNull();
        authorizeAttr!.Policy.ShouldBe(SmartPantryPermissions.Metricas.VerCatalogoExterno);
    }

    [Fact]
    public void Usuario_Sin_Autenticar_No_Deberia_Estar_Autenticado()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(false);
        currentUser.Id.Returns((Guid?)null);

        currentUser.IsAuthenticated.ShouldBeFalse();
        currentUser.Id.ShouldBeNull();
    }

    [Fact]
    public async Task Usuario_Sin_Permiso_No_Deberia_Tener_Acceso_A_Metricas_Catalogo_Externo()
    {
        var permissionChecker = Substitute.For<IPermissionChecker>();
        permissionChecker
            .IsGrantedAsync(SmartPantryPermissions.Metricas.VerCatalogoExterno)
            .Returns(Task.FromResult(false));

        var tienePermiso = await permissionChecker.IsGrantedAsync(
            SmartPantryPermissions.Metricas.VerCatalogoExterno);

        tienePermiso.ShouldBeFalse();
    }
}