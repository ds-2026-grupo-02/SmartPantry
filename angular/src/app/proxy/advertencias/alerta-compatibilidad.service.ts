import type { DescartarAlertaCompatibilidadInput } from './models';
import { RestService, Rest } from '@abp/ng.core';
import type { ListResultDto } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class AlertaCompatibilidadService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  descartar = (input: DescartarAlertaCompatibilidadInput, config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>({
      method: 'POST',
      url: '/api/app/alerta-compatibilidad/descartar',
      body: input,
    },
    { apiName: this.apiName,...config });
  

  getClavesDescartadas = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, ListResultDto<string>>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/alerta-compatibilidad/claves-descartadas',
    },
    { apiName: this.apiName,...config });
}