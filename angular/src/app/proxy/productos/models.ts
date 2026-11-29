import type { AdvertenciaAlimentariaDto } from '../advertencias/models';
import type { EntityDto } from '@abp/ng.core';
import type { AdvertenciaAlimentariaDto } from '../advertencias/models';

export interface BuscarProductoPorTextoInputDto {
  texto: string;
  pagina?: number;
  tamanioPagina?: number;
  idiomas?: string[] | null;
}

export interface CreateUpdateProductoDto {
  nombreEs?: string | null;
  nombreEn?: string | null;
  cantidad?: string | null;
  codigoBarras: string;
  marca?: string | null;
  imagenUrl?: string | null;
  categorias?: string | null;
  ingredientes?: string | null;
  alergenos?: string | null;
  nutriScore?: string | null;
  nova?: number | null;
}

export interface ExternalProductDto {
  nombre?: string | null;
  nombreEs?: string | null;
  cantidad?: string | null;
  marca?: string | null;
  imagenUrl?: string | null;
  codigoBarras?: string | null;
  categorias?: string | null;
  ingredientes?: string | null;
  ingredientesEn?: string | null;
  alergenos?: string | null;
  nutriScore?: string | null;
  nova?: number | null;
  advertencia?: AdvertenciaAlimentariaDto | null;
}

export interface ProductoDto extends EntityDto<string> {
  nombreEs?: string | null;
  nombreEn?: string | null;
  cantidad?: string | null;
  codigoBarras?: string;
  marca?: string | null;
  imagenUrl?: string | null;
  categorias?: string | null;
  ingredientes?: string | null;
  alergenos?: string | null;
  nutriScore?: string | null;
  nova?: number | null;
  advertencia?: AdvertenciaAlimentariaDto | null;
}

export interface ResultadoBusquedaCatalogoExternoDto {
  items?: ExternalProductDto[];
  totalResultados?: number;
  pagina?: number;
  tamanioPagina?: number;
  totalPaginas?: number;
}

export interface SearchProductInputDto {
  codigoBarras: string;
}
