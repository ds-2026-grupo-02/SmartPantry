import { mapEnumToOptions } from '@abp/ng.core';

export enum EstadoAdvertenciaAlimentaria {
  ConAdvertencias = 0,
  SinCoincidenciasDetectadas = 1,
  NoVerificable = 2,
}

export const estadoAdvertenciaAlimentariaOptions = mapEnumToOptions(EstadoAdvertenciaAlimentaria);
