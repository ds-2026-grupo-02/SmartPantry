import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CommonModule } from '@angular/common';
import { provideRouter } from '@angular/router';
import { LocalizationModule, LocalizationService, PagedResultDto } from '@abp/ng.core';
import { ToasterService, ThemeSharedModule } from '@abp/ng.theme.shared';
import { Subject, of, throwError } from 'rxjs';
import { vi, describe, it, expect, beforeEach } from 'vitest';
import { AlertsComponent } from './alerts.component';
import { DespensaService } from '../proxy/despensa/despensa.service';
import { DespensaDto } from '../proxy/despensa/models';
import { EstadoVencimiento } from '../proxy/despensa/estado-vencimiento.enum';
import { AdvertenciaVencimientoService } from '../proxy/advertencias/advertencia-vencimiento.service';
import { AdvertenciaVencimientoDto } from '../proxy/advertencias/models';
<<<<<<< HEAD
import { PreferenciaService } from '../proxy/preferencias/preferencia.service';
import { PreferenciaDto } from '../proxy/preferencias/models';
import { ProductoService } from '../proxy/productos/producto.service';
import { AlertaCompatibilidadService } from '../proxy/advertencias/alerta-compatibilidad.service';
=======
import { EstadoAdvertenciaAlimentaria } from '../proxy/advertencias/estado-advertencia-alimentaria.enum';
import { TipoDatoAlimentario } from '../proxy/advertencias/tipo-dato-alimentario.enum';
>>>>>>> a42a346 (refactor(alertas): consumir advertencia RF-12 desde backend y eliminar N+1 de productos (#74))

describe('AlertsComponent', () => {
  let component: AlertsComponent;
  let fixture: ComponentFixture<AlertsComponent>;

  let mockDespensaService: { getList: ReturnType<typeof vi.fn> };
  let mockAdvertenciaService: {
    getActivas: ReturnType<typeof vi.fn>;
    marcarComoVista: ReturnType<typeof vi.fn>;
  };
<<<<<<< HEAD
  let mockPreferenciaService: { get: ReturnType<typeof vi.fn> };
  let mockAlertaCompatibilidadService: {
    getClavesDescartadas: ReturnType<typeof vi.fn>;
    descartar: ReturnType<typeof vi.fn>;
  };
=======
>>>>>>> a42a346 (refactor(alertas): consumir advertencia RF-12 desde backend y eliminar N+1 de productos (#74))
  let mockToasterService: { error: ReturnType<typeof vi.fn> };
  let mockLocalizationService: { currentLang: string; instant: ReturnType<typeof vi.fn> };

  const sampleItems: DespensaDto[] = [
    {
      id: '11111111-1111-1111-1111-111111111111',
      usuarioId: 'user-1',
      productoId: 'prod-1',
      nombreProductoEs: 'Arroz',
      nombreProductoEn: 'Rice',
      cantidadProducto: '1 kg',
      fechaVencimiento: '2027-12-31T00:00:00Z',
      estadoVencimiento: EstadoVencimiento.Vigente,
      esConsumido: false,
      advertencia: {
        estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
        mostrarAlertas: true,
        debeMostrarAlerta: true,
        datosIncompletos: false,
        preferenciasConfiguradas: true,
        coincidencias: [
          {
            tipoVigilado: TipoDatoAlimentario.Alergeno,
            terminoVigilado: 'Arroz',
            origenProducto: TipoDatoAlimentario.Alergeno,
            terminoProducto: 'Arroz',
          },
        ],
      },
    },
  ];

  const sampleAlertas: AdvertenciaVencimientoDto[] = [
    {
      id: 'alert-1',
      itemDespensaId: '11111111-1111-1111-1111-111111111111',
      tipoAdvertencia: 'VencimientoProximo',
      estadoVencimiento: EstadoVencimiento.ProximoAVencer,
      fechaVencimiento: '2026-12-02',
    },
  ];

  beforeEach(async () => {
    mockDespensaService = {
      getList: vi.fn().mockReturnValue(
        of({
          items: sampleItems,
          totalCount: sampleItems.length,
        } as PagedResultDto<DespensaDto>)
      ),
    };

    mockAdvertenciaService = {
      getActivas: vi.fn().mockReturnValue(of({ items: sampleAlertas })),
      marcarComoVista: vi.fn().mockReturnValue(of({})),
    };

<<<<<<< HEAD
    mockPreferenciaService = {
      get: vi.fn().mockReturnValue(of(samplePreferencias)),
    };

    mockAlertaCompatibilidadService = {
      getClavesDescartadas: vi.fn().mockReturnValue(of({ items: [] })),
      descartar: vi.fn().mockReturnValue(of(undefined)),
    };

=======
>>>>>>> a42a346 (refactor(alertas): consumir advertencia RF-12 desde backend y eliminar N+1 de productos (#74))
    mockToasterService = {
      error: vi.fn(),
    };

    mockLocalizationService = {
      currentLang: 'es',
      instant: vi.fn((key: string) => key),
    };

    await TestBed.configureTestingModule({
      imports: [CommonModule, LocalizationModule, ThemeSharedModule, AlertsComponent],
      providers: [
        provideRouter([]),
        { provide: DespensaService, useValue: mockDespensaService },
        { provide: AdvertenciaVencimientoService, useValue: mockAdvertenciaService },
<<<<<<< HEAD
        { provide: PreferenciaService, useValue: mockPreferenciaService },
        { provide: AlertaCompatibilidadService, useValue: mockAlertaCompatibilidadService },
=======
>>>>>>> a42a346 (refactor(alertas): consumir advertencia RF-12 desde backend y eliminar N+1 de productos (#74))
        { provide: ToasterService, useValue: mockToasterService },
        { provide: LocalizationService, useValue: mockLocalizationService },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AlertsComponent);
    component = fixture.componentInstance;
  });

  it('debe crearse correctamente', () => {
    expect(component).toBeTruthy();
  });

  it('debe cargar alertas activas y compatibilidad al iniciar', () => {
    component.ngOnInit();

    expect(mockAdvertenciaService.getActivas).toHaveBeenCalledWith({ skipHandleError: true });
    expect(mockAlertaCompatibilidadService.getClavesDescartadas).toHaveBeenCalledWith({
      skipHandleError: true,
    });
    expect(component.alertasActivas).toEqual(sampleAlertas);
    expect(component.alertasCompatibilidad.length).toBe(1);
    expect(component.alertasCompatibilidad[0].coincidencia).toBe('Arroz');
  });

<<<<<<< HEAD
  it('debe omitir alertas de compatibilidad ya descartadas al cargar', () => {
    mockAlertaCompatibilidadService.getClavesDescartadas.mockReturnValue(
      of({
        items: ['compat-alergeno-11111111-1111-1111-1111-111111111111-arroz'],
      })
    );

    component.loadAlertas();

    expect(component.alertasCompatibilidad).toEqual([]);
  });

  it('no debe generar alertas de compatibilidad cuando mostrarAlertas es false', () => {
    mockPreferenciaService.get.mockReturnValue(
=======
  it('no debe generar alertas de compatibilidad cuando debeMostrarAlerta es false', () => {
    mockDespensaService.getList.mockReturnValue(
>>>>>>> a42a346 (refactor(alertas): consumir advertencia RF-12 desde backend y eliminar N+1 de productos (#74))
      of({
        items: [
          {
            ...sampleItems[0],
            advertencia: {
              estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
              mostrarAlertas: false,
              debeMostrarAlerta: false,
              coincidencias: [],
            },
          },
        ],
        totalCount: 1,
      } as PagedResultDto<DespensaDto>)
    );

    component.loadAlertas();

    expect(component.alertasCompatibilidad).toEqual([]);
  });

  it('debe construir y deduplicar alertas de compatibilidad desde item.advertencia sin consultar ProductoService', () => {
    mockDespensaService.getList.mockReturnValue(
      of({
        items: [
          {
            id: '44444444-4444-4444-4444-444444444444',
            usuarioId: 'user-1',
            productoId: 'prod-mix',
            nombreProductoEs: 'Snack',
            nombreProductoEn: 'Snack',
            cantidadProducto: '200 g',
            fechaVencimiento: null,
            estadoVencimiento: EstadoVencimiento.SinFecha,
            esConsumido: false,
            advertencia: {
              estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
              mostrarAlertas: true,
              debeMostrarAlerta: true,
              coincidencias: [
                {
                  tipoVigilado: TipoDatoAlimentario.Alergeno,
                  terminoVigilado: 'Maní',
                  origenProducto: TipoDatoAlimentario.Alergeno,
                  terminoProducto: 'Peanuts',
                },
                {
                  tipoVigilado: TipoDatoAlimentario.Alergeno,
                  terminoVigilado: 'Maní',
                  origenProducto: TipoDatoAlimentario.Ingrediente,
                  terminoProducto: 'Maní tostado',
                },
                {
                  tipoVigilado: TipoDatoAlimentario.Ingrediente,
                  terminoVigilado: 'Leche',
                  origenProducto: TipoDatoAlimentario.Ingrediente,
                  terminoProducto: 'Leche',
                },
              ],
            },
          },
        ],
        totalCount: 1,
      } as PagedResultDto<DespensaDto>)
    );

    component.loadAlertas();

    expect(component.alertasCompatibilidad).toEqual([
      {
        id: 'compat-alergeno-44444444-4444-4444-4444-444444444444-maní',
        itemDespensaId: '44444444-4444-4444-4444-444444444444',
        nombreProducto: 'Snack',
        tipo: 'alergeno',
        coincidencia: 'Maní',
      },
      {
        id: 'compat-ingrediente-44444444-4444-4444-4444-444444444444-leche',
        itemDespensaId: '44444444-4444-4444-4444-444444444444',
        nombreProducto: 'Snack',
        tipo: 'ingrediente',
        coincidencia: 'Leche',
      },
    ]);
  });

  it('no debe volver a consultar despensaService.getList cuando recibe items precargados', () => {
    mockDespensaService.getList.mockClear();

    component.loadAlertas(sampleItems);

    expect(mockDespensaService.getList).not.toHaveBeenCalled();
    expect(component.alertasCompatibilidad.length).toBe(1);
    expect(component.alertasCompatibilidad[0].coincidencia).toBe('Arroz');
  });

  it('debe persistir y descartar una alerta de compatibilidad de la lista', () => {
    const alertaADescartar = {
      id: 'compat-1',
      itemDespensaId: 'item-1',
      nombreProducto: 'Arroz',
      tipo: 'alergeno' as const,
      coincidencia: 'Arroz',
    };

    component.alertasCompatibilidad = [
      alertaADescartar,
      {
        id: 'compat-2',
        itemDespensaId: 'item-2',
        nombreProducto: 'Pan',
        tipo: 'ingrediente' as const,
        coincidencia: 'Gluten',
      },
    ];

    component.descartarAlertaCompatibilidad(alertaADescartar);

    expect(mockAlertaCompatibilidadService.descartar).toHaveBeenCalledWith(
      { alertaKey: 'compat-1' },
      { skipHandleError: true }
    );
    expect(component.alertasCompatibilidad.map((a) => a.id)).toEqual(['compat-2']);
  });

  it('debe mostrar error en toaster si falla descartarAlertaCompatibilidad', () => {
    mockAlertaCompatibilidadService.descartar.mockReturnValue(
      throwError(() => new Error('Error'))
    );

    const alertaADescartar = {
      id: 'compat-1',
      itemDespensaId: 'item-1',
      nombreProducto: 'Arroz',
      tipo: 'alergeno' as const,
      coincidencia: 'Arroz',
    };

    component.alertasCompatibilidad = [alertaADescartar];
    component.descartarAlertaCompatibilidad(alertaADescartar);

    expect(mockToasterService.error).toHaveBeenCalledWith(
      '::Pantry:Error:SaveFailed',
      '::Pantry:Error:ConnectionTitle'
    );
    expect(component.alertasCompatibilidad.length).toBe(1);
  });

  it('debe activar hasErrorAlertas y mostrar toaster cuando falla loadAlertas', () => {
    mockAdvertenciaService.getActivas.mockReturnValue(throwError(() => new Error('Error')));
    component.loadAlertas();

    expect(component.hasErrorAlertas).toBe(true);
    expect(mockToasterService.error).toHaveBeenCalledWith(
      '::Pantry:Error:LoadFailed',
      '::Pantry:Error:ConnectionTitle'
    );
  });

  it('debe marcar alerta como vista y recargar', () => {
    mockAdvertenciaService.getActivas.mockClear();
    component.marcarAlertaVista(sampleAlertas[0]);

    expect(mockAdvertenciaService.marcarComoVista).toHaveBeenCalledWith('alert-1', {
      skipHandleError: true,
    });
    expect(mockAdvertenciaService.getActivas).toHaveBeenCalled();
  });

  it('debe mostrar error en toaster si falla marcarAlertaVista', () => {
    mockAdvertenciaService.marcarComoVista.mockReturnValue(throwError(() => new Error('Error')));
    mockAdvertenciaService.getActivas.mockClear();

    component.marcarAlertaVista(sampleAlertas[0]);

    expect(mockToasterService.error).toHaveBeenCalled();
    expect(mockAdvertenciaService.getActivas).not.toHaveBeenCalled();
  });

  it('debe resolver el nombre del ítem desde el DTO o el mapa sin caer en el tipo de advertencia', () => {
    expect(
      component.getNombreAlerta({
        id: 'a-1',
        itemDespensaId: 'id-inexistente',
        productoId: 'prod-1',
        nombreProductoEs: 'Leche',
        nombreProductoEn: 'Milk',
        tipoAdvertencia: 'VencimientoProximo',
      })
    ).toBe('Leche');

    (component as unknown as { nombresItemsActivos: Map<string, string> }).nombresItemsActivos =
      new Map<string, string>([['11111111-1111-1111-1111-111111111111', 'Arroz']]);

    expect(
      component.getNombreProductoPorId('11111111-1111-1111-1111-111111111111')
    ).toBe('Arroz');
    expect(
      component.getNombreProductoPorId('id-inexistente')
    ).toBe('::Pantry:WithoutName');
  });

  it('debe resolver el productoId desde el DTO o el mapa para enlazar al detalle de producto', () => {
    component.ngOnInit();

    expect(
      component.getProductoIdAlerta({
        id: 'a-1',
        itemDespensaId: 'otro-item',
        productoId: 'prod-dto',
      })
    ).toBe('prod-dto');
    expect(component.getProductoIdPorItem('11111111-1111-1111-1111-111111111111')).toBe('prod-1');
    expect(component.getProductoIdPorItem('id-inexistente')).toBeNull();
  });

  it('debe normalizar alertaKey y evitar envíos duplicados mientras se descarta', () => {
    const requestEnVuelo$ = new Subject<void>();
    mockAlertaCompatibilidadService.descartar.mockReturnValue(requestEnVuelo$.asObservable());

    const alertaConFormato = {
      id: '  COMPAT-ALERGENO-ITEM-1-GLUTEN  ',
      itemDespensaId: 'item-1',
      nombreProducto: 'Pan',
      tipo: 'alergeno' as const,
      coincidencia: 'Gluten',
    };

    component.alertasCompatibilidad = [alertaConFormato];

    component.descartarAlertaCompatibilidad(alertaConFormato);
    component.descartarAlertaCompatibilidad(alertaConFormato);

    expect(mockAlertaCompatibilidadService.descartar).toHaveBeenCalledTimes(1);
    expect(mockAlertaCompatibilidadService.descartar).toHaveBeenCalledWith(
      { alertaKey: 'compat-alergeno-item-1-gluten' },
      { skipHandleError: true }
    );

    requestEnVuelo$.next();
    requestEnVuelo$.complete();

    expect(component.alertasCompatibilidad).toEqual([]);
  });

  it('debe conservar claves descartadas previas si falla getClavesDescartadas en una recarga', () => {
    mockAlertaCompatibilidadService.getClavesDescartadas.mockReturnValueOnce(
      of({
        items: ['compat-alergeno-11111111-1111-1111-1111-111111111111-arroz'],
      })
    );

    component.loadAlertas();
    expect(component.alertasCompatibilidad).toEqual([]);

    mockAlertaCompatibilidadService.getClavesDescartadas.mockReturnValueOnce(
      throwError(() => new Error('Error temporal'))
    );

    component.loadAlertas();
    expect(component.alertasCompatibilidad).toEqual([]);
  });

  it('debe renderizar la fecha de vencimiento en UTC sin desfase de día', () => {
    mockAdvertenciaService.getActivas.mockReturnValue(
      of({
        items: [
          {
            id: 'alert-utc',
            itemDespensaId: '11111111-1111-1111-1111-111111111111',
            productoId: 'prod-1',
            nombreProductoEs: 'Arroz',
            nombreProductoEn: 'Rice',
            tipoAdvertencia: 'VencimientoProximo',
            estadoVencimiento: EstadoVencimiento.ProximoAVencer,
            fechaVencimiento: '2026-12-02T00:00:00Z',
          },
        ],
      })
    );

    component.ngOnInit();
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Arroz');
    expect(text).toContain('12/2/26');
  });
});