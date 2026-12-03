using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using SmartPantry.CatalogoExterno;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Timing;
using Xunit;

namespace SmartPantry.Metricas;

public class MetricasCatalogoExternoAppService_Tests
{
    private readonly DateTime _ahoraUtc = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
    private readonly IRepository<RegistroLlamadaExterna, Guid> _registroRepo = Substitute.For<IRepository<RegistroLlamadaExterna, Guid>>();
    private readonly IClock _clock = Substitute.For<IClock>();

    private MetricasCatalogoExternoAppService CrearServicio(List<RegistroLlamadaExterna> registros)
    {
        _clock.Now.Returns(_ahoraUtc);
        _registroRepo.GetQueryableAsync().Returns(_ => Task.FromResult(registros.AsQueryable()));

        // Sin proveedores async, el executer de ABP evalúa las consultas en memoria (LINQ to Objects).
        var asyncExecuter = new AsyncQueryableExecuter(Array.Empty<IAsyncQueryableProvider>());

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider.GetService(typeof(IAsyncQueryableExecuter)).Returns(asyncExecuter);
        serviceProvider.GetService(typeof(IClock)).Returns(_clock);

        return new MetricasCatalogoExternoAppService(_registroRepo, _clock)
        {
            LazyServiceProvider = new AbpLazyServiceProvider(serviceProvider)
        };
    }

    private RegistroLlamadaExterna Registro(
        TipoOperacionCatalogoExterno tipo,
        DateTime fechaUtc,
        long duracionMs,
        ResultadoLlamadaExterna resultado)
    {
        return new RegistroLlamadaExterna(Guid.NewGuid(), tipo, fechaUtc, duracionMs, resultado);
    }

    /// <summary>
    /// Cinco llamadas dentro de los últimos 7 días (una por cada resultado posible) y una fuera de rango.
    /// </summary>
    private List<RegistroLlamadaExterna> RegistrosDeEjemplo()
    {
        return new List<RegistroLlamadaExterna>
        {
            Registro(TipoOperacionCatalogoExterno.BusquedaPorCodigo, _ahoraUtc.AddDays(-1), 100, ResultadoLlamadaExterna.Success),
            Registro(TipoOperacionCatalogoExterno.BusquedaPorCodigo, _ahoraUtc.AddDays(-1).AddHours(1), 200, ResultadoLlamadaExterna.NotFound),
            Registro(TipoOperacionCatalogoExterno.BusquedaPorCodigo, _ahoraUtc.AddHours(-2), 300, ResultadoLlamadaExterna.Timeout),
            Registro(TipoOperacionCatalogoExterno.BusquedaPorTexto, _ahoraUtc.AddHours(-3), 400, ResultadoLlamadaExterna.RateLimited),
            Registro(TipoOperacionCatalogoExterno.BusquedaPorTexto, _ahoraUtc.AddHours(-4), 1000, ResultadoLlamadaExterna.Error),
            // Fuera del rango por defecto (últimos 7 días): no debe contarse
            Registro(TipoOperacionCatalogoExterno.BusquedaPorTexto, _ahoraUtc.AddDays(-10), 5000, ResultadoLlamadaExterna.Success)
        };
    }

    [Fact]
    public async Task GetResumenAsync_Sin_Registros_Deberia_Retornar_Resumen_Vacio_Con_Rango_Por_Defecto()
    {
        var servicio = CrearServicio(new List<RegistroLlamadaExterna>());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput());

        resultado.TotalLlamadas.ShouldBe(0);
        resultado.PorcentajeExito.ShouldBe(0);
        resultado.PorOperacion.ShouldBeEmpty();
        resultado.SerieDiaria.ShouldBeEmpty();
        resultado.FechaHastaUtc.ShouldBe(_ahoraUtc);
        resultado.FechaDesdeUtc.ShouldBe(_ahoraUtc.AddDays(-7));
    }

    [Fact]
    public async Task GetResumenAsync_Con_Input_Nulo_Deberia_Usar_Valores_Por_Defecto()
    {
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(null!);

        resultado.TotalLlamadas.ShouldBe(5);
        resultado.FechaHastaUtc.ShouldBe(_ahoraUtc);
        resultado.FechaDesdeUtc.ShouldBe(_ahoraUtc.AddDays(-7));
    }

    [Fact]
    public async Task GetResumenAsync_Deberia_Calcular_Totales_Porcentajes_Y_Latencias()
    {
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput());

        resultado.TotalLlamadas.ShouldBe(5);
        resultado.LlamadasExitosas.ShouldBe(1);
        resultado.LlamadasNoEncontradas.ShouldBe(1);
        resultado.LlamadasRateLimited.ShouldBe(1);
        resultado.LlamadasTimeout.ShouldBe(1);
        resultado.LlamadasError.ShouldBe(1);

        // NotFound no cuenta como fallo real: 3 fallos (RateLimited + Timeout + Error) sobre 5
        resultado.PorcentajeExito.ShouldBe(20);
        resultado.PorcentajeError.ShouldBe(60);

        resultado.LatenciaPromedioMs.ShouldBe(400);
        resultado.LatenciaP95Ms.ShouldBe(1000);
        resultado.LatenciaMaximaMs.ShouldBe(1000);
    }

    [Fact]
    public async Task GetResumenAsync_Deberia_Agrupar_Por_Operacion_Ordenado_Por_Tipo()
    {
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput());

        resultado.PorOperacion.Count.ShouldBe(2);

        var porCodigo = resultado.PorOperacion[0];
        porCodigo.TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorCodigo);
        porCodigo.TotalLlamadas.ShouldBe(3);
        porCodigo.Exitosas.ShouldBe(1);
        porCodigo.NoEncontradas.ShouldBe(1);
        porCodigo.Fallidas.ShouldBe(1);
        porCodigo.PorcentajeExito.ShouldBe(33.33);
        porCodigo.PorcentajeError.ShouldBe(33.33);
        porCodigo.LatenciaPromedioMs.ShouldBe(200);

        var porTexto = resultado.PorOperacion[1];
        porTexto.TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
        porTexto.TotalLlamadas.ShouldBe(2);
        porTexto.Exitosas.ShouldBe(0);
        porTexto.Fallidas.ShouldBe(2);
        porTexto.PorcentajeError.ShouldBe(100);
        porTexto.LatenciaPromedioMs.ShouldBe(700);
    }

    [Fact]
    public async Task GetResumenAsync_Deberia_Generar_Serie_Diaria_En_Utc()
    {
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput());

        resultado.SerieDiaria.Count.ShouldBe(2);

        var ayer = resultado.SerieDiaria[0];
        ayer.FechaUtc.ShouldBe(new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc));
        ayer.FechaUtc.Kind.ShouldBe(DateTimeKind.Utc);
        ayer.TotalLlamadas.ShouldBe(2);
        ayer.Exitosas.ShouldBe(1);
        ayer.Fallidas.ShouldBe(0);
        ayer.LatenciaPromedioMs.ShouldBe(150);

        var hoy = resultado.SerieDiaria[1];
        hoy.FechaUtc.ShouldBe(new DateTime(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc));
        hoy.TotalLlamadas.ShouldBe(3);
        hoy.Exitosas.ShouldBe(0);
        hoy.Fallidas.ShouldBe(3);
        hoy.LatenciaPromedioMs.ShouldBe(566.67);
    }

    [Fact]
    public async Task GetResumenAsync_Con_Filtro_De_Operacion_Deberia_Contar_Solo_Esa_Operacion()
    {
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput
        {
            TipoOperacion = TipoOperacionCatalogoExterno.BusquedaPorTexto
        });

        resultado.TotalLlamadas.ShouldBe(2);
        resultado.PorOperacion.Count.ShouldBe(1);
        resultado.PorOperacion[0].TipoOperacion.ShouldBe(TipoOperacionCatalogoExterno.BusquedaPorTexto);
    }

    [Fact]
    public async Task GetResumenAsync_Con_Rango_Explicito_Deberia_Incluir_Los_Limites()
    {
        var desde = _ahoraUtc.AddDays(-1);
        var hasta = _ahoraUtc.AddDays(-1).AddHours(1);
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput
        {
            FechaDesdeUtc = desde,
            FechaHastaUtc = hasta
        });

        // Ambos registros caen exactamente en los límites del rango (>= desde y <= hasta)
        resultado.TotalLlamadas.ShouldBe(2);
        resultado.FechaDesdeUtc.ShouldBe(desde);
        resultado.FechaHastaUtc.ShouldBe(hasta);
    }

    [Fact]
    public async Task GetResumenAsync_Con_Una_Sola_Llamada_Deberia_Usar_Esa_Latencia_Como_P95()
    {
        var servicio = CrearServicio(new List<RegistroLlamadaExterna>
        {
            Registro(TipoOperacionCatalogoExterno.BusquedaPorCodigo, _ahoraUtc.AddHours(-1), 250, ResultadoLlamadaExterna.Success)
        });

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput());

        resultado.TotalLlamadas.ShouldBe(1);
        resultado.PorcentajeExito.ShouldBe(100);
        resultado.PorcentajeError.ShouldBe(0);
        resultado.LatenciaP95Ms.ShouldBe(250);
        resultado.LatenciaMaximaMs.ShouldBe(250);
    }

    [Fact]
    public async Task GetResumenAsync_Con_FechaDesde_Posterior_A_FechaHasta_Deberia_Lanzar_BusinessException()
    {
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var ex = await Should.ThrowAsync<BusinessException>(() => servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput
        {
            FechaDesdeUtc = _ahoraUtc,
            FechaHastaUtc = _ahoraUtc.AddDays(-1)
        }));

        ex.Code.ShouldBe(SmartPantryDomainErrorCodes.RangoFechasInvalido);
        await _registroRepo.DidNotReceive().GetQueryableAsync();
    }

    [Fact]
    public async Task GetResumenAsync_Deberia_Normalizar_Fechas_Sin_Kind_Como_Utc()
    {
        var desdeSinKind = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Unspecified);
        var hastaSinKind = new DateTime(2026, 11, 29, 23, 59, 59, DateTimeKind.Unspecified);
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput
        {
            FechaDesdeUtc = desdeSinKind,
            FechaHastaUtc = hastaSinKind
        });

        resultado.FechaDesdeUtc.Kind.ShouldBe(DateTimeKind.Utc);
        resultado.FechaHastaUtc.Kind.ShouldBe(DateTimeKind.Utc);
        resultado.FechaDesdeUtc.Ticks.ShouldBe(desdeSinKind.Ticks);
        resultado.FechaHastaUtc.Ticks.ShouldBe(hastaSinKind.Ticks);
    }

    [Fact]
    public async Task GetResumenAsync_Deberia_Convertir_Fechas_Locales_A_Utc()
    {
        var hastaLocal = new DateTime(2026, 11, 29, 9, 0, 0, DateTimeKind.Local);
        var servicio = CrearServicio(RegistrosDeEjemplo());

        var resultado = await servicio.GetResumenAsync(new GetMetricasCatalogoExternoInput
        {
            FechaHastaUtc = hastaLocal
        });

        resultado.FechaHastaUtc.Kind.ShouldBe(DateTimeKind.Utc);
        resultado.FechaHastaUtc.ShouldBe(hastaLocal.ToUniversalTime());
        resultado.FechaDesdeUtc.ShouldBe(hastaLocal.ToUniversalTime().AddDays(-7));
    }
}
