using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using SmartPantry.Preferencias;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Users;
using Xunit;

namespace SmartPantry.Advertencias;

public class EvaluadorAdvertenciasAlimentarias_Tests
{
    private readonly IRepository<PreferenciaUsuario, Guid> _preferenciaRepo = Substitute.For<IRepository<PreferenciaUsuario, Guid>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAsyncQueryableExecuter _asyncExecuter = Substitute.For<IAsyncQueryableExecuter>();
    private readonly ValidadorAdvertenciasAlimentarias _validador = new();

    private EvaluadorAdvertenciasAlimentarias CrearEvaluador(PreferenciaUsuario? preferencia = null)
    {
        var lista = preferencia != null ? new List<PreferenciaUsuario> { preferencia } : new List<PreferenciaUsuario>();

        _preferenciaRepo.GetQueryableAsync()
            .Returns(Task.FromResult(lista.AsQueryable()));

        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<PreferenciaUsuario>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<IQueryable<PreferenciaUsuario>>().FirstOrDefault()));

        _asyncExecuter.FirstOrDefaultAsync(Arg.Any<IQueryable<PreferenciaUsuario>>(), Arg.Any<Expression<Func<PreferenciaUsuario, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var q = call.Arg<IQueryable<PreferenciaUsuario>>();
                var p = call.Arg<Expression<Func<PreferenciaUsuario, bool>>>().Compile();
                return Task.FromResult(q.FirstOrDefault(p));
            });

        _preferenciaRepo.AsyncExecuter.Returns(_asyncExecuter);

        return new EvaluadorAdvertenciasAlimentarias(_preferenciaRepo, _currentUser, _validador);
    }

    [Fact]
    public async Task EvaluarAsync_Usuario_No_Autenticado_Deberia_Evaluar_Con_Preferencias_Por_Defecto()
    {
        _currentUser.Id.Returns((Guid?)null);

        var evaluador = CrearEvaluador();
        var resultado = await evaluador.EvaluarAsync("Agua, Azúcar", "Gluten");

        resultado.ShouldNotBeNull();
        resultado.MostrarAlertas.ShouldBeTrue();
        resultado.DebeMostrarAlerta.ShouldBeFalse();
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
        resultado.Coincidencias.ShouldBeEmpty();

        // Sin usuario en sesión no se consultan preferencias
        await _preferenciaRepo.DidNotReceive().GetQueryableAsync();
    }

    [Fact]
    public async Task EvaluarAsync_Usuario_Autenticado_Sin_Preferencias_Guardadas_Deberia_Usar_Valores_Por_Defecto()
    {
        var usuarioId = Guid.NewGuid();
        _currentUser.Id.Returns(usuarioId);

        var evaluador = CrearEvaluador(null);
        var resultado = await evaluador.EvaluarAsync("Agua, Azúcar", "Gluten");

        resultado.ShouldNotBeNull();
        resultado.MostrarAlertas.ShouldBeTrue();
        resultado.DebeMostrarAlerta.ShouldBeFalse();
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
    }

    [Fact]
    public async Task EvaluarAsync_Usuario_Con_Preferencias_Y_Coincidencias_Deberia_Generar_Alerta()
    {
        var usuarioId = Guid.NewGuid();
        _currentUser.Id.Returns(usuarioId);

        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), usuarioId, mostrarAlertas: true);
        preferencia.Actualizar(new[] { "Gluten" }, new[] { "Azúcar" }, mostrarAlertas: true);

        var evaluador = CrearEvaluador(preferencia);
        var resultado = await evaluador.EvaluarAsync("Harina de trigo, azúcar", "Gluten");

        resultado.ShouldNotBeNull();
        resultado.MostrarAlertas.ShouldBeTrue();
        resultado.DebeMostrarAlerta.ShouldBeTrue();
        resultado.PreferenciasConfiguradas.ShouldBeTrue();
        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBeGreaterThan(0);

        // Los campos de cada coincidencia se mapean desde el validador de dominio
        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Alergeno &&
            c.TerminoVigilado == "Gluten" &&
            c.OrigenProducto == TipoDatoAlimentario.Alergeno &&
            c.TerminoProducto.Equals("Gluten", StringComparison.OrdinalIgnoreCase));

        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Ingrediente &&
            c.TerminoVigilado == "Azúcar" &&
            c.OrigenProducto == TipoDatoAlimentario.Ingrediente);
    }

    [Fact]
    public async Task EvaluarAsync_Usuario_Con_MostrarAlertas_Falso_No_Debe_Mostrar_Alerta_Ni_Coincidencias()
    {
        var usuarioId = Guid.NewGuid();
        _currentUser.Id.Returns(usuarioId);

        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), usuarioId, mostrarAlertas: false);
        preferencia.Actualizar(new[] { "Gluten" }, new[] { "Azúcar" }, mostrarAlertas: false);

        var evaluador = CrearEvaluador(preferencia);
        var resultado = await evaluador.EvaluarAsync("Harina de trigo, azúcar", "Gluten");

        resultado.ShouldNotBeNull();
        resultado.MostrarAlertas.ShouldBeFalse();
        resultado.DebeMostrarAlerta.ShouldBeFalse();
        resultado.Coincidencias.ShouldBeEmpty();

        // El estado se informa igual aunque el usuario haya desactivado las alertas
        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
    }

    [Fact]
    public async Task EvaluarAsync_Datos_Incompletos_Deberia_Marcar_Flag()
    {
        _currentUser.Id.Returns((Guid?)null);

        var evaluador = CrearEvaluador();
        var resultado = await evaluador.EvaluarAsync(null, null);

        resultado.DatosIncompletos.ShouldBeTrue();
    }

    [Fact]
    public async Task EvaluarLoteAsync_Lista_Vacia_No_Deberia_Consultar_Preferencias()
    {
        var usuarioId = Guid.NewGuid();
        _currentUser.Id.Returns(usuarioId);

        var evaluador = CrearEvaluador();
        var resultado = await evaluador.EvaluarLoteAsync(
            Array.Empty<(Guid ProductoId, string? Ingredientes, string? Alergenos)>());

        resultado.ShouldBeEmpty();
        await _preferenciaRepo.DidNotReceive().GetQueryableAsync();
    }

    [Fact]
    public async Task EvaluarLoteAsync_Deberia_Cargar_Preferencia_Una_Sola_Vez_Y_Evaluar_Todos_Los_Productos()
    {
        var usuarioId = Guid.NewGuid();
        _currentUser.Id.Returns(usuarioId);

        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), usuarioId, mostrarAlertas: true);
        preferencia.Actualizar(new[] { "Maní" }, new[] { "Sal" }, mostrarAlertas: true);

        var prodConAlerta = Guid.NewGuid();
        var prodSinAlerta = Guid.NewGuid();

        var evaluador = CrearEvaluador(preferencia);
        var resultado = await evaluador.EvaluarLoteAsync(new[]
        {
            (prodConAlerta, (string?)"Azúcar, peanuts", (string?)"Peanuts"),
            (prodSinAlerta, (string?)"Salsa de tomate, chocolate", (string?)null),
            (prodConAlerta, (string?)"Azúcar, peanuts", (string?)"Peanuts")
        });

        resultado.Count.ShouldBe(2);
        resultado[prodConAlerta].DebeMostrarAlerta.ShouldBeTrue();
        resultado[prodConAlerta].Coincidencias.ShouldContain(c => c.TerminoVigilado == "Maní");
        resultado[prodSinAlerta].DebeMostrarAlerta.ShouldBeFalse();
        resultado[prodSinAlerta].Coincidencias.ShouldBeEmpty();

        // Una única consulta de preferencias para todo el lote
        await _preferenciaRepo.Received(1).GetQueryableAsync();
    }
}
