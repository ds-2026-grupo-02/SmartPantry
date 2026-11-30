import { ChangeDetectorRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LocalizationService } from '@abp/ng.core';
import { NEVER, of, throwError } from 'rxjs';
import { vi, describe, it, expect, beforeEach } from 'vitest';

import { AdminMetricsComponent } from './admin-metrics.component';
import { MetricasCatalogoExternoService } from '../proxy/metricas/metricas-catalogo-externo.service';
import { MetricasCatalogoExternoDto } from '../proxy/metricas/models';
import { TipoOperacionCatalogoExterno } from '../proxy/catalogo-externo/tipo-operacion-catalogo-externo.enum';

describe('AdminMetricsComponent', () => {
  let component: AdminMetricsComponent;
  let fixture: ComponentFixture<AdminMetricsComponent>;

  let mockMetricasService: { getResumen: ReturnType<typeof vi.fn> };
  let mockLocalizationService: { currentLang: string; instant: ReturnType<typeof vi.fn> };

  const opciones = { skipHandleError: true };

  // Primer valor real del enum: no se asume que exista el 0.
  const primeraOperacion: TipoOperacionCatalogoExterno = Number(
    Object.keys(TipoOperacionCatalogoExterno).find(clave => !isNaN(Number(clave))),
  );

  const dtoConDatos: MetricasCatalogoExternoDto = {
    fechaDesdeUtc: '2026-11-21T00:00:00Z',
    fechaHastaUtc: '2026-11-28T00:00:00Z',
    totalLlamadas: 100,
    llamadasExitosas: 70,
    llamadasNoEncontradas: 10,
    llamadasRateLimited: 6,
    llamadasTimeout: 4,
    llamadasError: 10,
    porcentajeExito: 70,
    porcentajeError: 20,
    latenciaPromedioMs: 350.5,
    latenciaP95Ms: 1200,
    latenciaMaximaMs: 2500,
    porOperacion: [
      {
        tipoOperacion: primeraOperacion,
        totalLlamadas: 100,
        exitosas: 70,
        noEncontradas: 10,
        fallidas: 20,
        porcentajeExito: 70,
        porcentajeError: 20,
        latenciaPromedioMs: 350.5,
      },
    ],
    serieDiaria: [
      {
        fechaUtc: '2026-11-26T00:00:00Z',
        totalLlamadas: 40,
        exitosas: 30,
        fallidas: 5,
        latenciaPromedioMs: 300,
      },
      {
        fechaUtc: '2026-11-27T00:00:00Z',
        totalLlamadas: 60,
        exitosas: 40,
        fallidas: 15,
        latenciaPromedioMs: 380,
      },
    ],
  };

  const dtoVacio: MetricasCatalogoExternoDto = {
    fechaDesdeUtc: '2026-11-21T00:00:00Z',
    fechaHastaUtc: '2026-11-28T00:00:00Z',
    totalLlamadas: 0,
    llamadasExitosas: 0,
    llamadasNoEncontradas: 0,
    llamadasRateLimited: 0,
    llamadasTimeout: 0,
    llamadasError: 0,
    porcentajeExito: 0,
    porcentajeError: 0,
    latenciaPromedioMs: 0,
    latenciaP95Ms: 0,
    latenciaMaximaMs: 0,
    porOperacion: [],
    serieDiaria: [],
  };

  const refrescar = () => fixture.componentRef.injector.get(ChangeDetectorRef).detectChanges();
  const buscar = (testId: string) =>
    fixture.nativeElement.querySelector(`[data-testid="${testId}"]`) as HTMLElement | null;

  beforeEach(async () => {
    mockMetricasService = {
      getResumen: vi.fn().mockReturnValue(of(dtoConDatos)),
    };

    mockLocalizationService = {
      currentLang: 'es',
      instant: vi.fn((key: string) => key),
    };

    await TestBed.configureTestingModule({
      imports: [AdminMetricsComponent],
      providers: [
        { provide: MetricasCatalogoExternoService, useValue: mockMetricasService },
        { provide: LocalizationService, useValue: mockLocalizationService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AdminMetricsComponent);
    component = fixture.componentInstance;
  });

  it('debería crearse correctamente el componente', () => {
    expect(component).toBeTruthy();
  });

  describe('Carga inicial', () => {
    it('debería consultar las métricas sin filtros usando el rango por defecto del servidor', () => {
      fixture.detectChanges();

      expect(mockMetricasService.getResumen).toHaveBeenCalledTimes(1);
      expect(mockMetricasService.getResumen).toHaveBeenCalledWith({}, opciones);
      expect(component.isLoading).toBe(false);
      expect(component.hasError).toBe(false);
      expect(component.metricas).toEqual(dtoConDatos);
    });

    it('debería mostrar el estado de carga mientras no responde el servicio', () => {
      mockMetricasService.getResumen.mockReturnValue(NEVER);
      fixture.detectChanges();

      expect(buscar('loading-state')).toBeTruthy();
      expect(buscar('tarjetas')).toBeNull();
    });

    it('debería deshabilitar los botones mientras carga', () => {
      mockMetricasService.getResumen.mockReturnValue(NEVER);
      fixture.detectChanges();

      expect((buscar('btn-aplicar') as HTMLButtonElement).disabled).toBe(true);
      expect((buscar('btn-limpiar') as HTMLButtonElement).disabled).toBe(true);
      expect((buscar('btn-recargar') as HTMLButtonElement).disabled).toBe(true);
    });
  });

  describe('Tarjetas y tablas', () => {
    beforeEach(() => {
      fixture.detectChanges();
    });

    it('debería mostrar las siete tarjetas con sus valores', () => {
      expect(component.tarjetas.length).toBe(7);
      expect(buscar('card-Total')?.textContent).toContain('100');
      expect(buscar('card-Success')?.textContent).toContain('70');
      expect(buscar('card-NotFound')?.textContent).toContain('10');
      expect(buscar('card-Errors')?.textContent).toContain('10');
      expect(buscar('card-RateLimit')?.textContent).toContain('6');
      expect(buscar('card-Timeouts')?.textContent).toContain('4');
      expect(buscar('card-AvgDuration')?.textContent).toContain('350.5');
      expect(buscar('card-AvgDuration')?.textContent).toContain('ms');
    });

    it('debería mostrar el resumen de porcentajes y latencias', () => {
      const resumen = buscar('resumen')?.textContent ?? '';
      expect(resumen).toContain('70%');
      expect(resumen).toContain('20%');
      expect(resumen).toContain('1,200');
      expect(resumen).toContain('2,500');
    });

    it('debería mostrar una fila por operación y una por día', () => {
      expect(fixture.nativeElement.querySelectorAll('[data-testid="fila-operacion"]').length).toBe(
        1,
      );
      expect(fixture.nativeElement.querySelectorAll('[data-testid="fila-dia"]').length).toBe(2);
    });

    it('debería mostrar el período consultado en UTC', () => {
      expect(buscar('periodo')?.textContent).toContain('21/11/2026');
      expect(buscar('periodo')?.textContent).toContain('UTC');
    });

    it('no debería mostrar el estado vacío ni el de error cuando hay datos', () => {
      expect(buscar('empty-state')).toBeNull();
      expect(buscar('error-state')).toBeNull();
    });
  });

  describe('Estado vacío', () => {
    it('debería mostrar el estado vacío cuando no hay llamadas registradas', () => {
      mockMetricasService.getResumen.mockReturnValue(of(dtoVacio));
      fixture.detectChanges();

      expect(buscar('empty-state')).toBeTruthy();
      expect(buscar('tarjetas')).toBeNull();
      expect(component.estaVacio).toBe(true);
    });
  });

  describe('Errores', () => {
    it('debería mostrar el estado de error y reintentar con el botón', () => {
      mockMetricasService.getResumen.mockReturnValueOnce(
        throwError(() => new Error('sin conexión')),
      );
      fixture.detectChanges();

      expect(buscar('error-state')).toBeTruthy();
      expect(buscar('error-state')?.textContent).toContain('::Metrics:Error:Load');

      mockMetricasService.getResumen.mockReturnValueOnce(of(dtoConDatos));
      (buscar('btn-reintentar') as HTMLButtonElement).click();
      refrescar();

      expect(mockMetricasService.getResumen).toHaveBeenCalledTimes(2);
      expect(buscar('error-state')).toBeNull();
      expect(buscar('tarjetas')).toBeTruthy();
    });

    it('debería mostrar un mensaje de permiso, sin reintento, si el servidor responde 403 de autorización', () => {
      mockMetricasService.getResumen.mockReturnValueOnce(
        throwError(() => ({
          status: 403,
          error: { error: { code: 'Volo.Authorization:010001' } },
        })),
      );
      fixture.detectChanges();

      expect(component.esErrorDePermiso).toBe(true);
      expect(buscar('error-state')?.textContent).toContain('::Metrics:Error:Forbidden');
      expect(buscar('btn-reintentar')).toBeNull();
    });

    it('no debería tratar como error de permiso un 403 de negocio con mensaje de ABP', () => {
      mockMetricasService.getResumen.mockReturnValueOnce(
        throwError(() => ({
          status: 403,
          error: {
            error: {
              code: null,
              message: 'La fecha de inicio no puede ser posterior a la fecha de fin.',
            },
          },
        })),
      );
      fixture.detectChanges();

      expect(component.esErrorDePermiso).toBe(false);
      expect(component.errorKey).toBe('::Metrics:Error:Load');
      expect(component.errorDetalle).toBe(
        'La fecha de inicio no puede ser posterior a la fecha de fin.',
      );
    });

    it('debería tratar un 401 como falta de permiso', () => {
      mockMetricasService.getResumen.mockReturnValueOnce(throwError(() => ({ status: 401 })));
      fixture.detectChanges();

      expect(component.esErrorDePermiso).toBe(true);
    });
  });

  describe('Filtros y recarga', () => {
    beforeEach(() => {
      fixture.detectChanges();
      mockMetricasService.getResumen.mockClear();
    });

    it('debería enviar las fechas en UTC y el tipo de operación al aplicar filtros', () => {
      component.form.patchValue({
        desde: '2026-11-01',
        hasta: '2026-11-15',
        tipoOperacion: primeraOperacion,
      });
      component.aplicarFiltros();

      expect(mockMetricasService.getResumen).toHaveBeenCalledTimes(1);
      expect(mockMetricasService.getResumen).toHaveBeenCalledWith(
        {
          fechaDesdeUtc: '2026-11-01T00:00:00Z',
          fechaHastaUtc: '2026-11-15T23:59:59.999Z',
          tipoOperacion: primeraOperacion,
        },
        opciones,
      );
    });

    it('debería enviar solo los filtros completados', () => {
      component.form.patchValue({ hasta: '2026-11-15' });
      component.aplicarFiltros();

      expect(mockMetricasService.getResumen).toHaveBeenCalledWith(
        { fechaHastaUtc: '2026-11-15T23:59:59.999Z' },
        opciones,
      );
    });

    it('no debería consultar y debería avisar si la fecha de inicio es posterior a la de fin', () => {
      component.form.patchValue({ desde: '2026-11-20', hasta: '2026-11-10' });
      component.aplicarFiltros();
      refrescar();

      expect(mockMetricasService.getResumen).not.toHaveBeenCalled();
      expect(component.filtroError).toBe('::Metrics:Validation:InvalidRange');
      expect(buscar('filtro-error')).toBeTruthy();
    });

    it('debería recargar manteniendo los filtros aplicados', () => {
      component.form.patchValue({
        desde: '2026-11-01',
        hasta: '2026-11-15',
        tipoOperacion: primeraOperacion,
      });
      component.aplicarFiltros();
      mockMetricasService.getResumen.mockClear();

      component.recargar();

      expect(mockMetricasService.getResumen).toHaveBeenCalledTimes(1);
      expect(mockMetricasService.getResumen).toHaveBeenCalledWith(
        {
          fechaDesdeUtc: '2026-11-01T00:00:00Z',
          fechaHastaUtc: '2026-11-15T23:59:59.999Z',
          tipoOperacion: primeraOperacion,
        },
        opciones,
      );
    });

    it('debería recargar con los filtros ya aplicados aunque se haya editado el formulario sin aplicar', () => {
      component.form.patchValue({ desde: '2026-11-01' });
      component.aplicarFiltros();
      mockMetricasService.getResumen.mockClear();

      component.form.patchValue({ desde: '2026-10-01' });
      component.recargar();

      expect(mockMetricasService.getResumen).toHaveBeenCalledWith(
        { fechaDesdeUtc: '2026-11-01T00:00:00Z' },
        opciones,
      );
    });

    it('debería limpiar los filtros y volver a consultar sin ellos', () => {
      component.form.patchValue({
        desde: '2026-11-01',
        hasta: '2026-11-15',
        tipoOperacion: primeraOperacion,
      });
      component.aplicarFiltros();
      mockMetricasService.getResumen.mockClear();

      component.limpiarFiltros();

      expect(component.form.value).toEqual({ desde: '', hasta: '', tipoOperacion: null });
      expect(mockMetricasService.getResumen).toHaveBeenCalledWith({}, opciones);
    });
  });

  describe('Operaciones', () => {
    it('debería ofrecer en el filtro cada operación del catálogo externo', () => {
      expect(component.operaciones.length).toBeGreaterThan(0);
      expect(component.operaciones.every(o => typeof o.valor === 'number')).toBe(true);
    });

    it('debería mostrar el nombre localizado o técnico de la operación, o el número si no se conoce', () => {
      const nombreTecnico = TipoOperacionCatalogoExterno[primeraOperacion];
      expect(component.etiquetaOperacion(primeraOperacion)).toBe(nombreTecnico);

      mockLocalizationService.instant.mockReturnValueOnce('Búsqueda por código');
      expect(component.etiquetaOperacion(primeraOperacion)).toBe('Búsqueda por código');

      expect(component.etiquetaOperacion(999 as unknown as TipoOperacionCatalogoExterno)).toBe(
        '999',
      );
      expect(component.etiquetaOperacion(undefined)).toBe('-');
    });
  });
});
