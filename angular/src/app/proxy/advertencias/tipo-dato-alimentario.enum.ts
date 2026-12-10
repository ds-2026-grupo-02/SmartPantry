import { mapEnumToOptions } from '@abp/ng.core';

export enum TipoDatoAlimentario {
  Alergeno = 0,
  Ingrediente = 1,
}

export const tipoDatoAlimentarioOptions = mapEnumToOptions(TipoDatoAlimentario);
