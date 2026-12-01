import type {
  CreateUpdateProductoDto,
  ExternalProductDto,
  ProductoDto,
} from '../../proxy/productos/models';
import {
  normalizarNova,
  normalizarNutriScore,
  parsearListaComas,
} from './detalle-producto.models';

export type ClaveCampoProducto =
  | 'nombreEs'
  | 'nombreEn'
  | 'marca'
  | 'cantidad'
  | 'imagenUrl'
  | 'categorias'
  | 'ingredientes'
  | 'alergenos'
  | 'nutriScore'
  | 'nova';

export type TipoDiferenciaCampo = 'nuevo' | 'modificado' | 'eliminado';

export interface DiferenciaCampoProducto {
  clave: ClaveCampoProducto;
  etiquetaClave: string;
  valorActual: string | number | null;
  valorExterno: string | number | null;
  tipo: TipoDiferenciaCampo;
  seleccionadoPorDefecto: boolean;
  esImagen?: boolean;
}

interface DefinicionCampo {
  clave: ClaveCampoProducto;
  etiquetaClave: string;
  obtenerActual: (p: ProductoDto) => string | number | null;
  obtenerExterno: (e: ExternalProductDto) => string | number | null;
  sonIguales: (actual: string | number | null, externo: string | number | null) => boolean;
  esImagen?: boolean;
}

function limpiarTexto(valor?: string | null): string | null {
  if (typeof valor !== 'string') {
    return null;
  }
  const limpio = valor.trim();
  return limpio.length > 0 ? limpio : null;
}

function normalizarListaTexto(valor?: string | null): string | null {
  const items = parsearListaComas(valor);
  return items.length > 0 ? items.join(', ') : null;
}

function sonListasIguales(
  actual: string | number | null,
  externo: string | number | null
): boolean {
  const conjuntoActual = new Set(
    parsearListaComas(typeof actual === 'string' ? actual : null).map(item =>
      item.toLocaleLowerCase()
    )
  );
  const conjuntoExterno = new Set(
    parsearListaComas(typeof externo === 'string' ? externo : null).map(item =>
      item.toLocaleLowerCase()
    )
  );

  if (conjuntoActual.size !== conjuntoExterno.size) {
    return false;
  }

  for (const item of conjuntoActual) {
    if (!conjuntoExterno.has(item)) {
      return false;
    }
  }

  return true;
}

function sonValoresIguales(
  actual: string | number | null,
  externo: string | number | null
): boolean {
  return actual === externo;
}

const DEFINICIONES_CAMPOS: readonly DefinicionCampo[] = [
  {
    clave: 'nombreEs',
    etiquetaClave: '::ProductDetail:Field:NombreEs',
    obtenerActual: p => limpiarTexto(p.nombreEs),
    obtenerExterno: e => limpiarTexto(e.nombreEs),
    sonIguales: sonValoresIguales,
  },
  {
    clave: 'nombreEn',
    etiquetaClave: '::ProductDetail:Field:NombreEn',
    obtenerActual: p => limpiarTexto(p.nombreEn),
    obtenerExterno: e => limpiarTexto(e.nombre),
    sonIguales: sonValoresIguales,
  },
  {
    clave: 'marca',
    etiquetaClave: '::ProductDetail:Field:Marca',
    obtenerActual: p => limpiarTexto(p.marca),
    obtenerExterno: e => limpiarTexto(e.marca),
    sonIguales: sonValoresIguales,
  },
  {
    clave: 'cantidad',
    etiquetaClave: '::ProductDetail:Field:Cantidad',
    obtenerActual: p => limpiarTexto(p.cantidad),
    obtenerExterno: e => limpiarTexto(e.cantidad),
    sonIguales: sonValoresIguales,
  },
  {
    clave: 'imagenUrl',
    etiquetaClave: '::ProductDetail:Field:ImagenUrl',
    obtenerActual: p => limpiarTexto(p.imagenUrl),
    obtenerExterno: e => limpiarTexto(e.imagenUrl),
    sonIguales: sonValoresIguales,
    esImagen: true,
  },
  {
    clave: 'categorias',
    etiquetaClave: '::ProductDetail:Field:Categorias',
    obtenerActual: p => normalizarListaTexto(p.categorias),
    obtenerExterno: e => normalizarListaTexto(e.categorias),
    sonIguales: sonListasIguales,
  },
  {
    clave: 'ingredientes',
    etiquetaClave: '::ProductDetail:Field:Ingredientes',
    obtenerActual: p => limpiarTexto(p.ingredientes),
    obtenerExterno: e => limpiarTexto(e.ingredientes),
    sonIguales: sonValoresIguales,
  },
  {
    clave: 'alergenos',
    etiquetaClave: '::ProductDetail:Field:Alergenos',
    obtenerActual: p => normalizarListaTexto(p.alergenos),
    obtenerExterno: e => normalizarListaTexto(e.alergenos),
    sonIguales: sonListasIguales,
  },
  {
    clave: 'nutriScore',
    etiquetaClave: '::ProductDetail:Field:NutriScore',
    obtenerActual: p => normalizarNutriScore(p.nutriScore),
    obtenerExterno: e => normalizarNutriScore(e.nutriScore),
    sonIguales: sonValoresIguales,
  },
  {
    clave: 'nova',
    etiquetaClave: '::ProductDetail:Field:Nova',
    obtenerActual: p => normalizarNova(p.nova),
    obtenerExterno: e => normalizarNova(e.nova),
    sonIguales: sonValoresIguales,
  },
];

export function compararProductoConExterno(
  guardado: ProductoDto,
  externo: ExternalProductDto
): DiferenciaCampoProducto[] {
  const diferencias: DiferenciaCampoProducto[] = [];

  for (const def of DEFINICIONES_CAMPOS) {
    const valorActual = def.obtenerActual(guardado);
    const valorExterno = def.obtenerExterno(externo);

    if (def.sonIguales(valorActual, valorExterno)) {
      continue;
    }

    let tipo: TipoDiferenciaCampo;
    if (valorActual === null && valorExterno !== null) {
      tipo = 'nuevo';
    } else if (valorActual !== null && valorExterno === null) {
      tipo = 'eliminado';
    } else {
      tipo = 'modificado';
    }

    diferencias.push({
      clave: def.clave,
      etiquetaClave: def.etiquetaClave,
      valorActual,
      valorExterno,
      tipo,
      seleccionadoPorDefecto: tipo !== 'eliminado',
      esImagen: def.esImagen,
    });
  }

  return diferencias;
}

export function construirDtoActualizacionProducto(
  guardado: ProductoDto,
  externo: ExternalProductDto,
  camposSeleccionados: ReadonlySet<ClaveCampoProducto>
): CreateUpdateProductoDto {
  const elegirTexto = (
    clave: ClaveCampoProducto,
    actual?: string | null,
    ext?: string | null
  ): string | null =>
    camposSeleccionados.has(clave) ? limpiarTexto(ext) : limpiarTexto(actual);

  const elegirLista = (
    clave: ClaveCampoProducto,
    actual?: string | null,
    ext?: string | null
  ): string | null =>
    camposSeleccionados.has(clave) ? normalizarListaTexto(ext) : normalizarListaTexto(actual);

  const codigoBarras = limpiarTexto(guardado.codigoBarras) ?? limpiarTexto(externo.codigoBarras) ?? '';

  return {
    codigoBarras,
    nombreEs: elegirTexto('nombreEs', guardado.nombreEs, externo.nombreEs),
    nombreEn: elegirTexto('nombreEn', guardado.nombreEn, externo.nombre),
    marca: elegirTexto('marca', guardado.marca, externo.marca),
    cantidad: elegirTexto('cantidad', guardado.cantidad, externo.cantidad),
    imagenUrl: elegirTexto('imagenUrl', guardado.imagenUrl, externo.imagenUrl),
    categorias: elegirLista('categorias', guardado.categorias, externo.categorias),
    ingredientes: elegirTexto('ingredientes', guardado.ingredientes, externo.ingredientes),
    alergenos: elegirLista('alergenos', guardado.alergenos, externo.alergenos),
    nutriScore: camposSeleccionados.has('nutriScore')
      ? normalizarNutriScore(externo.nutriScore)
      : normalizarNutriScore(guardado.nutriScore),
    nova: camposSeleccionados.has('nova')
      ? normalizarNova(externo.nova)
      : normalizarNova(guardado.nova),
  };
}

export function resultadoConservaNombreValido(
  guardado: ProductoDto,
  externo: ExternalProductDto,
  camposSeleccionados: ReadonlySet<ClaveCampoProducto>
): boolean {
  const dto = construirDtoActualizacionProducto(guardado, externo, camposSeleccionados);
  return Boolean(limpiarTexto(dto.nombreEs) || limpiarTexto(dto.nombreEn));
}
