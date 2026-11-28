import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';

export type OrigenDatosProducto = 'proveedor' | 'interno';

export type EstadoCompatibilidad =
  | 'ConAdvertencias'
  | 'SinCoincidenciasDetectadas'
  | 'NoVerificable';

export interface CoincidenciaCompatibilidad {
  tipo: 'alergeno' | 'ingrediente';
  termino: string;
  fuente?: string | null;
}

export interface EvaluacionCompatibilidadViewModel {
  estado: EstadoCompatibilidad;
  coincidencias: CoincidenciaCompatibilidad[];
  motivoNoVerificable?: string | null;
  ocultarPorPreferencia?: boolean;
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
  alergenos: string[];
  nutriScore: string | null;
  nova: number | null;
  /** En Fase 1 permanece en null; en Fase 2 se completa con el resultado del issue #36. */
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
    alergenos: parsearListaComas(dto.alergenos),
    nutriScore: normalizarNutriScore(dto.nutriScore),
    nova: normalizarNova(dto.nova),
    compatibilidad: null,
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
    alergenos: parsearListaComas(dto.alergenos),
    nutriScore: normalizarNutriScore(dto.nutriScore),
    nova: normalizarNova(dto.nova),
    compatibilidad: null,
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