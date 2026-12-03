import type { EstadoAdvertenciaAlimentaria } from './estado-advertencia-alimentaria.enum';
import type { EntityDto } from '@abp/ng.core';
import type { EstadoVencimiento } from '../despensa/estado-vencimiento.enum';
import type { TipoDatoAlimentario } from './tipo-dato-alimentario.enum';

export interface AdvertenciaAlimentariaDto {
  estado?: EstadoAdvertenciaAlimentaria;
  mostrarAlertas?: boolean;
  debeMostrarAlerta?: boolean;
  datosIncompletos?: boolean;
  preferenciasConfiguradas?: boolean;
  coincidencias?: CoincidenciaAlimentariaDto[];
}

export interface AdvertenciaVencimientoDto extends EntityDto<string> {
  usuarioId?: string;
  itemDespensaId?: string;
  productoId?: string;
  nombreProductoEs?: string | null;
  nombreProductoEn?: string | null;
  tipoAdvertencia?: string;
  esActiva?: boolean;
  fechaVencimiento?: string | null;
  estadoVencimiento?: EstadoVencimiento;
}

export interface CoincidenciaAlimentariaDto {
  tipoVigilado?: TipoDatoAlimentario;
  terminoVigilado?: string;
  origenProducto?: TipoDatoAlimentario;
  terminoProducto?: string;
}

export interface DescartarAlertaCompatibilidadInput {
  alertaKey: string;
}
