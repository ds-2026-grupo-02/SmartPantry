import type {
  AdvertenciaAlimentariaDto,
  CoincidenciaAlimentariaDto,
} from '../../proxy/advertencias/models';
import { EstadoAdvertenciaAlimentaria } from '../../proxy/advertencias/estado-advertencia-alimentaria.enum';
import { TipoDatoAlimentario } from '../../proxy/advertencias/tipo-dato-alimentario.enum';
import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';

export type OrigenDatosProducto = 'proveedor' | 'interno';

export type EstadoProductoGuardado =
  | 'no-verificado'
  | 'verificando'
  | 'no-existe'
  | 'al-dia'
  | 'desactualizado';

export type EstadoCompatibilidad =
  | 'ConAdvertencias'
  | 'SinCoincidenciasDetectadas'
  | 'NoVerificable';

export interface CoincidenciaCompatibilidad {
  tipoVigilado: 'alergeno' | 'ingrediente';
  terminoVigilado: string;
  origenProducto: 'alergeno' | 'ingrediente';
  terminoProducto: string;
}

export interface DetalleCoincidenciaCompatibilidad {
  origenProducto: 'alergeno' | 'ingrediente';
  terminoProducto: string;
}

export interface CoincidenciaAgrupadaCompatibilidad {
  tipoVigilado: 'alergeno' | 'ingrediente';
  terminoVigilado: string;
  detalles: DetalleCoincidenciaCompatibilidad[];
}

export interface EvaluacionCompatibilidadViewModel {
  estado: EstadoCompatibilidad;
  mostrarAlertas: boolean;
  debeMostrarAlerta: boolean;
  datosIncompletos: boolean;
  preferenciasConfiguradas: boolean;
  coincidencias: CoincidenciaCompatibilidad[];
  coincidenciasAgrupadas: CoincidenciaAgrupadaCompatibilidad[];
}

export interface DetalleProductoViewModel {
  origen: OrigenDatosProducto;
  productoId: string | null;
  codigoBarras: string | null;
  nombreEs: string | null;
  nombreEn: string | null;
  marca: string | null;
  cantidad: string | null;
  imagenUrl: string | null;
  categorias: string[];
  ingredientes: string | null;
  ingredientesEn: string | null;
  alergenos: string[];
  nutriScore: string | null;
  nova: number | null;
  compatibilidad: EvaluacionCompatibilidadViewModel | null;
}

export interface ProgresoLoteDespensa {
  completados: number;
  total: number;
}

export const CANTIDAD_UNIDADES_MIN = 1;
export const CANTIDAD_UNIDADES_MAX = 50;

function limpiarTextoONull(valor?: string | null): string | null {
  if (typeof valor !== 'string') {
    return null;
  }
  const limpio = valor.trim();
  return limpio.length > 0 ? limpio : null;
}

export function parsearListaComas(valor?: string | null): string[] {
  const limpio = limpiarTextoONull(valor);
  if (!limpio) {
    return [];
  }

  const vistos = new Set<string>();
  const resultado: string[] = [];

  for (const parte of limpio.split(',')) {
    const item = parte.trim();
    if (!item) continue;
    const clave = item.toLowerCase();
    if (!vistos.has(clave)) {
      vistos.add(clave);
      resultado.push(item);
    }
  }

  return resultado;
}

export function normalizarNutriScore(valor?: string | null): string | null {
  const limpio = limpiarTextoONull(valor)?.toUpperCase();
  if (!limpio || limpio.length !== 1) {
    return null;
  }
  return limpio >= 'A' && limpio <= 'E' ? limpio : null;
}

export function normalizarNova(valor?: number | null): number | null {
  if (typeof valor !== 'number' || !Number.isInteger(valor)) {
    return null;
  }
  return valor >= 1 && valor <= 4 ? valor : null;
}

export function normalizarEstadoCompatibilidad(
  estado?: EstadoAdvertenciaAlimentaria | string | number | null
): EstadoCompatibilidad {
  if (estado === EstadoAdvertenciaAlimentaria.ConAdvertencias || estado === 'ConAdvertencias') {
    return 'ConAdvertencias';
  }
  if (
    estado === EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas ||
    estado === 'SinCoincidenciasDetectadas'
  ) {
    return 'SinCoincidenciasDetectadas';
  }
  return 'NoVerificable';
}

function normalizarTipoDatoAlimentario(
  tipo?: TipoDatoAlimentario | string | number | null
): 'alergeno' | 'ingrediente' {
  if (tipo === TipoDatoAlimentario.Alergeno) {
    return 'alergeno';
  }
  if (typeof tipo === 'string' && tipo.toLowerCase().includes('alerg')) {
    return 'alergeno';
  }
  return 'ingrediente';
}

function mapearCoincidencia(dto: CoincidenciaAlimentariaDto): CoincidenciaCompatibilidad | null {
  const terminoVigilado = limpiarTextoONull(dto.terminoVigilado);
  const terminoProducto = limpiarTextoONull(dto.terminoProducto) ?? terminoVigilado;

  if (!terminoVigilado || !terminoProducto) {
    return null;
  }

  return {
    tipoVigilado: normalizarTipoDatoAlimentario(dto.tipoVigilado),
    terminoVigilado,
    origenProducto: normalizarTipoDatoAlimentario(dto.origenProducto),
    terminoProducto,
  };
}

function agruparCoincidencias(
  coincidencias: CoincidenciaCompatibilidad[]
): CoincidenciaAgrupadaCompatibilidad[] {
  const mapa = new Map<string, CoincidenciaAgrupadaCompatibilidad>();

  for (const c of coincidencias) {
    const clave = `${c.tipoVigilado}|${c.terminoVigilado.toLocaleLowerCase()}`;
    let grupo = mapa.get(clave);
    if (!grupo) {
      grupo = {
        tipoVigilado: c.tipoVigilado,
        terminoVigilado: c.terminoVigilado,
        detalles: [],
      };
      mapa.set(clave, grupo);
    }

    grupo.detalles.push({
      origenProducto: c.origenProducto,
      terminoProducto: c.terminoProducto,
    });
  }

  return Array.from(mapa.values());
}

export function mapearAdvertenciaAlimentaria(
  dto?: AdvertenciaAlimentariaDto | null
): EvaluacionCompatibilidadViewModel | null {
  if (!dto) {
    return null;
  }

  const estado = normalizarEstadoCompatibilidad(dto.estado);
  const mostrarAlertas = dto.mostrarAlertas !== false;
  const debeMostrarAlerta =
    dto.debeMostrarAlerta !== undefined
      ? Boolean(dto.debeMostrarAlerta)
      : mostrarAlertas && estado === 'ConAdvertencias';

  const coincidencias = (dto.coincidencias ?? [])
    .map(mapearCoincidencia)
    .filter((c): c is CoincidenciaCompatibilidad => c !== null);

  return {
    estado,
    mostrarAlertas,
    debeMostrarAlerta,
    datosIncompletos: Boolean(dto.datosIncompletos),
    preferenciasConfiguradas: Boolean(dto.preferenciasConfiguradas),
    coincidencias,
    coincidenciasAgrupadas: agruparCoincidencias(coincidencias),
  };
}

export function mapearDesdeProductoExterno(dto: ExternalProductDto): DetalleProductoViewModel {
  return {
    origen: 'proveedor',
    productoId: null,
    codigoBarras: limpiarTextoONull(dto.codigoBarras),
    nombreEs: limpiarTextoONull(dto.nombreEs),
    nombreEn: limpiarTextoONull(dto.nombre),
    marca: limpiarTextoONull(dto.marca),
    cantidad: limpiarTextoONull(dto.cantidad),
    imagenUrl: limpiarTextoONull(dto.imagenUrl),
    categorias: parsearListaComas(dto.categorias),
    ingredientes: limpiarTextoONull(dto.ingredientes),
    ingredientesEn: limpiarTextoONull(dto.ingredientesEn),
    alergenos: parsearListaComas(dto.alergenos),
    nutriScore: normalizarNutriScore(dto.nutriScore),
    nova: normalizarNova(dto.nova),
    compatibilidad: mapearAdvertenciaAlimentaria(dto.advertencia),
  };
}

export function mapearDesdeProductoGuardado(dto: ProductoDto): DetalleProductoViewModel {
  return {
    origen: 'interno',
    productoId: dto.id ?? null,
    codigoBarras: limpiarTextoONull(dto.codigoBarras),
    nombreEs: limpiarTextoONull(dto.nombreEs),
    nombreEn: limpiarTextoONull(dto.nombreEn),
    marca: limpiarTextoONull(dto.marca),
    cantidad: limpiarTextoONull(dto.cantidad),
    imagenUrl: limpiarTextoONull(dto.imagenUrl),
    categorias: parsearListaComas(dto.categorias),
    ingredientes: limpiarTextoONull(dto.ingredientes),
    ingredientesEn: null,
    alergenos: parsearListaComas(dto.alergenos),
    nutriScore: normalizarNutriScore(dto.nutriScore),
    nova: normalizarNova(dto.nova),
    compatibilidad: mapearAdvertenciaAlimentaria(dto.advertencia),
  };
}

export function resolverNombreSegunIdioma(
  producto: Pick<DetalleProductoViewModel, 'nombreEs' | 'nombreEn'>,
  idiomaActual?: string | null
): string | null {
  const lang = (idiomaActual || '').toLowerCase();
  if (lang.startsWith('en')) {
    return producto.nombreEn || producto.nombreEs || null;
  }
  return producto.nombreEs || producto.nombreEn || null;
}

export function resolverIngredientesSegunIdioma(
  producto: Pick<DetalleProductoViewModel, 'ingredientes' | 'ingredientesEn'>,
  idiomaActual?: string | null
): string | null {
  const lang = (idiomaActual || '').toLowerCase();
  if (lang.startsWith('en')) {
    return producto.ingredientesEn || producto.ingredientes || null;
  }
  return producto.ingredientes || producto.ingredientesEn || null;
}