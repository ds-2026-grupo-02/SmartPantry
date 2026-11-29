import type { GetMetricasCatalogoExternoInput, MetricasCatalogoExternoDto } from './models';
import { RestService, Rest } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';

@Injectable({
  providedIn: 'root',
})
export class MetricasCatalogoExternoService {
  private restService = inject(RestService);
  apiName = 'Default';
  

  getResumen = (input: GetMetricasCatalogoExternoInput, config?: Partial<Rest.Config>) =>
    this.restService.request<any, MetricasCatalogoExternoDto>({
      method: 'GET',
      headers: { Accept: 'application/json' },
      url: '/api/app/metricas-catalogo-externo/resumen',
      params: { fechaDesdeUtc: input.fechaDesdeUtc, fechaHastaUtc: input.fechaHastaUtc, tipoOperacion: input.tipoOperacion },
    },
    { apiName: this.apiName,...config });
}