using System.Threading.Tasks;

namespace SmartPantry.Advertencias;

/// <summary>
/// Evalúa un producto contra las preferencias del usuario autenticado. Lo comparten el detalle
/// externo, el guardado de productos y el alta en la despensa, para aplicar la misma regla.
/// </summary>
public interface IEvaluadorAdvertenciasAlimentarias
{
    Task<AdvertenciaAlimentariaDto> EvaluarAsync(string? ingredientes, string? alergenos);
}
