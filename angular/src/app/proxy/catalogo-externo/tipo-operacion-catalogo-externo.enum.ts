import { mapEnumToOptions } from '@abp/ng.core';

export enum TipoOperacionCatalogoExterno {
  BusquedaPorCodigo = 1,
  BusquedaPorTexto = 2,
}

export const tipoOperacionCatalogoExternoOptions = mapEnumToOptions(TipoOperacionCatalogoExterno);
