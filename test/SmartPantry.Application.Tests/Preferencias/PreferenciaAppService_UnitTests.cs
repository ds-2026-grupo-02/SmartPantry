using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Linq;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.Preferencias;

public class PreferenciaAppService_UnitTests
{
    private readonly Guid _usuarioId = Guid.NewGuid();
    private readonly IRepository<PreferenciaUsuario, Guid> _preferenciaRepo = Substitute.For<IRepository<PreferenciaUsuario, Guid>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IGuidGenerator _guidGenerator = Substitute.For<IGuidGenerator>();
    private readonly IAsyncQueryableExecuter _asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();

    private PreferenciaAppService CrearServicio(List<PreferenciaUsuario> listaInicial)
    {
        _currentUser.Id.Returns(_usuarioId);
        _currentUser.IsAuthenticated.Returns(true);
        _guidGenerator.Create().Returns(_ => Guid.NewGuid());

        _preferenciaRepo.GetQueryableAsync()
            .Returns(Task.FromResult(listaInicial.AsQueryable()));

        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<PreferenciaUsuario>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<PreferenciaUsuario>>().FirstOrDefault()));

        _preferenciaRepo.InsertAsync(Arg.Any<PreferenciaUsuario>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var p = call.Arg<PreferenciaUsuario>();
                listaInicial.Add(p);
                return Task.FromResult(p);
            });

        _preferenciaRepo.UpdateAsync(Arg.Any<PreferenciaUsuario>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<PreferenciaUsuario>()));

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(ICurrentUser)).Returns(_currentUser);
        serviceProvider.GetService(typeof(IGuidGenerator)).Returns(_guidGenerator);
        serviceProvider.GetService(typeof(IAsyncQueryableExecuter)).Returns(_asyncExecuter);

        var lazyProvider = new AbpLazyServiceProvider(serviceProvider);

        return new PreferenciaAppService(_preferenciaRepo)
        {
            LazyServiceProvider = lazyProvider
        };
    }

    [Fact]
    public async Task GetAsync_Sin_Preferencia_Previa_Deberia_Retornar_Valores_Por_Defecto()
    {
        var servicio = CrearServicio(new List<PreferenciaUsuario>());

        var result = await servicio.GetAsync();

        result.ShouldNotBeNull();
        result.MostrarAlertas.ShouldBeTrue();
        result.Alergenos.ShouldBeEmpty();
        result.Ingredientes.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAsync_Con_Preferencia_Previa_Deberia_Mapear_Correctamente()
    {
        var pref = new PreferenciaUsuario(Guid.NewGuid(), _usuarioId, mostrarAlertas: false);
        pref.Actualizar(new[] { "Gluten", "Lactosa" }, new[] { "Azúcar" }, mostrarAlertas: false);

        var servicio = CrearServicio(new List<PreferenciaUsuario> { pref });

        var result = await servicio.GetAsync();

        result.ShouldNotBeNull();
        result.MostrarAlertas.ShouldBeFalse();
        result.Alergenos.ShouldContain("Gluten");
        result.Alergenos.ShouldContain("Lactosa");
        result.Ingredientes.ShouldContain("Azúcar");
    }

    [Fact]
    public async Task UpdateAsync_Sin_Preferencia_Previa_Deberia_Crear_Nueva_Entidad()
    {
        var list = new List<PreferenciaUsuario>();
        var servicio = CrearServicio(list);

        var input = new UpdatePreferenciaDto
        {
            Alergenos = new List<string> { "Maní" },
            Ingredientes = new List<string> { "Aceite de palma" },
            MostrarAlertas = true
        };

        var result = await servicio.UpdateAsync(input);

        result.ShouldNotBeNull();
        result.MostrarAlertas.ShouldBeTrue();
        result.Alergenos.ShouldContain("Maní");
        result.Ingredientes.ShouldContain("Aceite de palma");

        list.Count.ShouldBe(1);
        list[0].UsuarioId.ShouldBe(_usuarioId);
        await _preferenciaRepo.Received(1).InsertAsync(Arg.Any<PreferenciaUsuario>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _preferenciaRepo.DidNotReceive().UpdateAsync(Arg.Any<PreferenciaUsuario>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_Con_Preferencia_Existente_Deberia_Actualizarla()
    {
        var pref = new PreferenciaUsuario(Guid.NewGuid(), _usuarioId, mostrarAlertas: true);
        pref.Actualizar(new[] { "Gluten" }, new[] { "Sal" }, mostrarAlertas: true);

        var list = new List<PreferenciaUsuario> { pref };
        var servicio = CrearServicio(list);

        var input = new UpdatePreferenciaDto
        {
            Alergenos = new List<string> { "Huevo" },
            Ingredientes = new List<string> { "Azúcar" },
            MostrarAlertas = false
        };

        var result = await servicio.UpdateAsync(input);

        result.MostrarAlertas.ShouldBeFalse();
        result.Alergenos.ShouldContain("Huevo");
        result.Alergenos.ShouldNotContain("Gluten");
        result.Ingredientes.ShouldContain("Azúcar");

        list.Count.ShouldBe(1);
        await _preferenciaRepo.Received(1).UpdateAsync(pref, Arg.Any<bool>(), Arg.Any<CancellationToken>());
        await _preferenciaRepo.DidNotReceive().InsertAsync(Arg.Any<PreferenciaUsuario>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_Con_Listas_Nulas_Deberia_Tratarlas_Como_Vacias()
    {
        var list = new List<PreferenciaUsuario>();
        var servicio = CrearServicio(list);

        var input = new UpdatePreferenciaDto
        {
            Alergenos = null!,
            Ingredientes = null!,
            MostrarAlertas = true
        };

        var result = await servicio.UpdateAsync(input);

        result.Alergenos.ShouldBeEmpty();
        result.Ingredientes.ShouldBeEmpty();
    }
}
