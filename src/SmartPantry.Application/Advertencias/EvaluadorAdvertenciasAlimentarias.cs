using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SmartPantry.Preferencias;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace SmartPantry.Advertencias;

public class EvaluadorAdvertenciasAlimentarias : IEvaluadorAdvertenciasAlimentarias, ITransientDependency
{
    private readonly IRepository<PreferenciaUsuario, Guid> _preferenciaRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ValidadorAdvertenciasAlimentarias _validador;

    public EvaluadorAdvertenciasAlimentarias(
        IRepository<PreferenciaUsuario, Guid> preferenciaRepository,
        ICurrentUser currentUser,
        ValidadorAdvertenciasAlimentarias validador)
    {
        _preferenciaRepository = preferenciaRepository;
        _currentUser = currentUser;
        _validador = validador;
    }

    public async Task<AdvertenciaAlimentariaDto> EvaluarAsync(string? ingredientes, string? alergenos)
    {
        var preferencia = await ObtenerPreferenciaActualAsync();
        return EvaluarConPreferencia(ingredientes, alergenos, preferencia);
    }

    public async Task<Dictionary<Guid, AdvertenciaAlimentariaDto>> EvaluarLoteAsync(
        IEnumerable<(Guid ProductoId, string? Ingredientes, string? Alergenos)> productos)
    {
        var lista = productos.ToList();
        var resultado = new Dictionary<Guid, AdvertenciaAlimentariaDto>();
        if (lista.Count == 0)
        {
            return resultado;
        }

        var preferencia = await ObtenerPreferenciaActualAsync();
        foreach (var (productoId, ingredientes, alergenos) in lista)
        {
            if (!resultado.ContainsKey(productoId))
            {
                resultado[productoId] = EvaluarConPreferencia(ingredientes, alergenos, preferencia);
            }
        }

        return resultado;
    }

    private async Task<PreferenciaUsuario?> ObtenerPreferenciaActualAsync()
    {
        // El usuario sale siempre de la sesión: nunca se recibe desde el cliente.
        if (!_currentUser.Id.HasValue)
        {
            return null;
        }

        var usuarioId = _currentUser.Id.Value;
        return await _preferenciaRepository.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
    }

    private AdvertenciaAlimentariaDto EvaluarConPreferencia(
        string? ingredientes,
        string? alergenos,
        PreferenciaUsuario? preferencia)
    {
        var resultado = _validador.Evaluar(
            new DatosAlimentariosProducto(ingredientes, alergenos),
            preferencia);

        // Sin preferencias guardadas se asume el valor por defecto (true), igual que PreferenciaAppService.
        var mostrarAlertas = preferencia?.MostrarAlertas ?? true;
        var hayAdvertencias = resultado.Estado == EstadoAdvertenciaAlimentaria.ConAdvertencias;

        return new AdvertenciaAlimentariaDto
        {
            Estado = resultado.Estado,
            MostrarAlertas = mostrarAlertas,
            DebeMostrarAlerta = mostrarAlertas && hayAdvertencias,
            DatosIncompletos = resultado.DatosIncompletos,
            PreferenciasConfiguradas = resultado.PreferenciasConfiguradas,
            Coincidencias = mostrarAlertas
                ? resultado.Coincidencias
                    .Select(c => new CoincidenciaAlimentariaDto
                    {
                        TipoVigilado = c.TipoVigilado,
                        TerminoVigilado = c.TerminoVigilado,
                        OrigenProducto = c.OrigenProducto,
                        TerminoProducto = c.TerminoProducto
                    })
                    .ToList()
                : new()
        };
    }
}
