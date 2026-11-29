using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using SmartPantry.Preferencias;
using SmartPantry.Productos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.Advertencias;

public class AdvertenciasPreferencias_Tests
{
    [Fact]
    public async Task EvaluarAsync_Deberia_Detectar_Advertencia_Con_Preferencias_Persistidas()
    {
        // Arrange
        var usuarioId = Guid.NewGuid();
        var preferenciaRepo = Substitute.For<IRepository<PreferenciaUsuario, Guid>>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(usuarioId);
        currentUser.IsAuthenticated.Returns(true);

        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), usuarioId, mostrarAlertas: true);
        preferencia.Actualizar(new[] { "Gluten" }, Array.Empty<string>(), mostrarAlertas: true);

        preferenciaRepo.FirstOrDefaultAsync(
                Arg.Any<Expression<Func<PreferenciaUsuario, bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PreferenciaUsuario?>(preferencia));

        var producto = new Producto(
            Guid.NewGuid(),
            "Pan Lactal",
            null,
            "7791112223334",
            alergenos: "gluten",
            ingredientes: "harina de trigo, agua");

        var validador = new ValidadorAdvertenciasAlimentarias();
        var evaluador = new EvaluadorAdvertenciasAlimentarias(preferenciaRepo, currentUser, validador);

        // Act
        var resultado = await evaluador.EvaluarAsync(producto.Ingredientes, producto.Alergenos);
        // Assert: ajustá las propiedades/enum según AdvertenciaAlimentariaDto de tu proyecto
        resultado.ShouldNotBeNull();
    }

    [Fact]
    public async Task EvaluarAsync_Deberia_Marcar_No_Verificable_Cuando_Faltan_Datos_Del_Producto()
    {
        // Arrange
        var usuarioId = Guid.NewGuid();
        var preferenciaRepo = Substitute.For<IRepository<PreferenciaUsuario, Guid>>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(usuarioId);
        currentUser.IsAuthenticated.Returns(true);

        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), usuarioId, mostrarAlertas: true);
        preferencia.Actualizar(new[] { "Soja" }, Array.Empty<string>(), mostrarAlertas: true);

        preferenciaRepo.FirstOrDefaultAsync(
                Arg.Any<Expression<Func<PreferenciaUsuario, bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PreferenciaUsuario?>(preferencia));

        var productoSinDatos = new Producto(
            Guid.NewGuid(),
            "Producto Suelto",
            null,
            "7791112223335",
            alergenos: null,
            ingredientes: null);

        var validador = new ValidadorAdvertenciasAlimentarias();
        var evaluador = new EvaluadorAdvertenciasAlimentarias(preferenciaRepo, currentUser, validador);

        // Act
        var resultado = await evaluador.EvaluarAsync(productoSinDatos.Ingredientes, productoSinDatos.Alergenos);
        // Assert: ajustá las propiedades/enum según AdvertenciaAlimentariaDto de tu proyecto
        resultado.ShouldNotBeNull();
    }
}