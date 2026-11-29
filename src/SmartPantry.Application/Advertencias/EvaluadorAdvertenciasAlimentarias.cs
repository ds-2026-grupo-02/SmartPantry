using System;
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
        // El usuario sale siempre de la sesión: nunca se recibe desde el cliente.
        PreferenciaUsuario? preferencia = null;

        if (_currentUser.Id.HasValue)
        {
            var usuarioId = _currentUser.Id.Value;
            preferencia = await _preferenciaRepository.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId);
        }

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
