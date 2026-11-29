import type { TipoOperacionCatalogoExterno } from '../catalogo-externo/tipo-operacion-catalogo-externo.enum';

export interface GetMetricasCatalogoExternoInput {
  fechaDesdeUtc?: string | null;
  fechaHastaUtc?: string | null;
  tipoOperacion?: TipoOperacionCatalogoExterno | null;
}

export interface MetricasCatalogoExternoDto {
  fechaDesdeUtc?: string;
  fechaHastaUtc?: string;
  totalLlamadas?: number;
  llamadasExitosas?: number;
  llamadasNoEncontradas?: number;
  llamadasRateLimited?: number;
  llamadasTimeout?: number;
  llamadasError?: number;
  porcentajeExito?: number;
  porcentajeError?: number;
  latenciaPromedioMs?: number;
  latenciaP95Ms?: number;
  latenciaMaximaMs?: number;
  porOperacion?: MetricasPorOperacionDto[];
  serieDiaria?: MetricasPorDiaDto[];
}

export interface MetricasPorDiaDto {
  fechaUtc?: string;
  totalLlamadas?: number;
  exitosas?: number;
  fallidas?: number;
  latenciaPromedioMs?: number;
}

export interface MetricasPorOperacionDto {
  tipoOperacion?: TipoOperacionCatalogoExterno;
  totalLlamadas?: number;
  exitosas?: number;
  noEncontradas?: number;
  fallidas?: number;
  porcentajeExito?: number;
  porcentajeError?: number;
  latenciaPromedioMs?: number;
}
