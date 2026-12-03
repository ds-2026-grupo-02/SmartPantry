using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SmartPantry.Advertencias;

/// <summary>
/// Evalúa un producto contra las preferencias del usuario autenticado. Lo comparten el detalle
/// externo, el guardado de productos, el alta en la despensa y el listado de la despensa,
/// para aplicar la misma regla.
/// </summary>
public interface IEvaluadorAdvertenciasAlimentarias
{
    Task<AdvertenciaAlimentariaDto> EvaluarAsync(string? ingredientes, string? alergenos);

    Task<Dictionary<Guid, AdvertenciaAlimentariaDto>> EvaluarLoteAsync(
        IEnumerable<(Guid ProductoId, string? Ingredientes, string? Alergenos)> productos);
}
