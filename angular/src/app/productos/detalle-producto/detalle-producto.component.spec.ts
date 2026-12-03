import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Pipe, PipeTransform } from '@angular/core';
import { ActivatedRoute, convertToParamMap, ParamMap, provideRouter, Router } from '@angular/router';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { BehaviorSubject, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { DetalleProductoComponent } from './detalle-producto.component';
import { DetalleProductoPanelComponent } from './detalle-producto-panel.component';
import { ModalActualizarProductoComponent } from './modal-actualizar-producto.component';
import { ProductoService } from '../../proxy/productos/producto.service';
import { DespensaService } from '../../proxy/despensa/despensa.service';
import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';
import { EstadoAdvertenciaAlimentaria } from '../../proxy/advertencias/estado-advertencia-alimentaria.enum';
import { TipoDatoAlimentario } from '../../proxy/advertencias/tipo-dato-alimentario.enum';

@Pipe({
  name: 'abpLocalization',
  standalone: true,
})
class MockLocalizationPipe implements PipeTransform {
  transform(value: string, ...args: unknown[]): string {
    if (!args || args.length === 0) {
      return value;
    }
    return `${value}:${args.join(',')}`;
  }
}

describe('DetalleProductoComponent', () => {
  let component: DetalleProductoComponent;
  let fixture: ComponentFixture<DetalleProductoComponent>;
  let paramMap$: BehaviorSubject<ParamMap>;

  let mockProductoService: {
    searchByBarcode: ReturnType<typeof vi.fn>;
    findByBarcode: ReturnType<typeof vi.fn>;
    get: ReturnType<typeof vi.fn>;
    saveFromExternal: ReturnType<typeof vi.fn>;
    update: ReturnType<typeof vi.fn>;
  };

  let mockDespensaService: {
    create: ReturnType<typeof vi.fn>;
  };

  let mockToasterService: {
    success: ReturnType<typeof vi.fn>;
    error: ReturnType<typeof vi.fn>;
    warn: ReturnType<typeof vi.fn>;
    info: ReturnType<typeof vi.fn>;
  };

  let mockLocalizationService: {
    currentLang: string;
    instant: ReturnType<typeof vi.fn>;
  };

  const productoExternoCompleto: ExternalProductDto = {
    codigoBarras: '7790895000997',
    nombreEs: 'Gaseosa Cola',
    nombre: 'Cola Soda',
    marca: 'Coca-Cola',
    cantidad: '354 mL',
    imagenUrl: 'https://images.openfoodfacts.org/coca.jpg',
    categorias: 'Bebidas, Gaseosas',
    ingredientes: 'Agua carbonatada, azúcar, colorante caramelo',
    alergenos: 'Sulfitos',
    nutriScore: 'E',
    nova: 4,
  };

  const productoExternoConFaltantes: ExternalProductDto = {
    codigoBarras: '0000111122223',
    nombreEs: 'Producto Básico',
    nombre: null,
    marca: null,
    cantidad: null,
    imagenUrl: null,
    categorias: null,
    ingredientes: null,
    alergenos: null,
    nutriScore: null,
    nova: null,
  };

  const productoGuardadoDto: ProductoDto = {
    id: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
    codigoBarras: '7790895000997',
    nombreEs: 'Gaseosa Cola',
    nombreEn: 'Cola Soda',
    marca: 'Coca-Cola',
    cantidad: '354 mL',
    imagenUrl: 'https://images.openfoodfacts.org/coca.jpg',
    categorias: 'Bebidas, Gaseosas',
    ingredientes: 'Agua carbonatada, azúcar, colorante caramelo',
    alergenos: 'Sulfitos',
    nutriScore: 'E',
    nova: 4,
  };

  beforeEach(async () => {
    window.history.replaceState({}, '');
    paramMap$ = new BehaviorSubject<ParamMap>(
      convertToParamMap({ codigoBarras: '7790895000997' })
    );

    mockProductoService = {
      searchByBarcode: vi.fn().mockReturnValue(of(productoExternoCompleto)),
      findByBarcode: vi.fn().mockReturnValue(of(null)),
      get: vi.fn().mockReturnValue(of(productoGuardadoDto)),
      saveFromExternal: vi.fn().mockReturnValue(of(productoGuardadoDto)),
      update: vi.fn().mockReturnValue(of(productoGuardadoDto)),
    };

    mockDespensaService = {
      create: vi.fn().mockReturnValue(of({ id: 'item-1' })),
    };

    mockToasterService = {
      success: vi.fn(),
      error: vi.fn(),
      warn: vi.fn(),
      info: vi.fn(),
    };

    mockLocalizationService = {
      currentLang: 'es',
      instant: vi.fn((key: string, ...args: unknown[]) =>
        args.length ? `${key}:${args.join(',')}` : key
      ),
    };

    await TestBed.configureTestingModule({
      imports: [DetalleProductoComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { paramMap: paramMap$.asObservable() },
        },
        { provide: ProductoService, useValue: mockProductoService },
        { provide: DespensaService, useValue: mockDespensaService },
        { provide: ToasterService, useValue: mockToasterService },
        { provide: LocalizationService, useValue: mockLocalizationService },
      ],
    })
      .overrideComponent(DetalleProductoPanelComponent, {
        remove: { imports: [LocalizationPipe] },
        add: { imports: [MockLocalizationPipe] },
      })
      .overrideComponent(ModalActualizarProductoComponent, {
        remove: { imports: [LocalizationPipe] },
        add: { imports: [MockLocalizationPipe] },
      })
      .compileComponents();

    fixture = TestBed.createComponent(DetalleProductoComponent);
    component = fixture.componentInstance;
  });

  it('debe crearse correctamente', () => {
    fixture.detectChanges();
    expect(component).toBeTruthy();
  });

  // =========================================================================
  // 1. DATOS COMPLETOS (PROVEEDOR vs GUARDADO INTERNAMENTE)
  // =========================================================================
  describe('Datos completos y diferenciación de origen', () => {
    it('debe cargar producto del proveedor por código de barras y mostrar todos sus campos', () => {
      fixture.detectChanges();

      expect(mockProductoService.searchByBarcode).toHaveBeenCalledWith(
        { codigoBarras: '7790895000997' },
        { skipHandleError: true }
      );
      expect(component.producto?.origen).toBe('proveedor');

      const el: HTMLElement = fixture.nativeElement;
      const origenBadge = el.querySelector('[data-testid="origen-badge"]');
      expect(origenBadge?.textContent).toContain('::ProductDetail:Origin:Provider');
      expect(origenBadge?.querySelector('.fa-cloud')).toBeTruthy();
      expect(el.querySelector('[data-testid="origen-tooltip"]')?.textContent).toContain(
        '::ProductDetail:Origin:ProviderHint'
      );
      expect(el.querySelector('[data-testid="producto-nombre"]')?.textContent).toContain(
        'Gaseosa Cola'
      );
      expect(el.querySelector('[data-testid="producto-marca"]')?.textContent).toContain(
        'Coca-Cola'
      );
      expect(el.querySelector('[data-testid="producto-cantidad"]')?.textContent).toContain(
        '354 mL'
      );
      expect(el.querySelector('[data-testid="producto-nutriscore-valor"]')?.textContent?.trim()).toBe('E');
      expect(el.querySelector('[data-testid="producto-nutriscore-desc"]')?.textContent).toContain(
        '::ProductDetail:NutriScore:E'
      );
      expect(el.querySelector('[data-testid="producto-nova-valor"]')?.textContent?.trim()).toBe('4');
      expect(el.querySelector('[data-testid="producto-nova-desc"]')?.textContent).toContain(
        '::ProductDetail:Nova:4'
      );
      expect(el.querySelector('[data-testid="producto-categorias"]')?.textContent).toContain(
        'Bebidas'
      );
      expect(el.querySelector('[data-testid="producto-ingredientes"]')?.textContent).toContain(
        'Agua carbonatada'
      );
      expect(el.querySelector('[data-testid="producto-alergenos"]')?.textContent).toContain(
        'Sulfitos'
      );
      expect(el.querySelector('[data-testid="btn-guardar-producto"]')).toBeTruthy();
    });

    it('debe cargar producto guardado internamente por id y mostrar badge interno', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      expect(mockProductoService.get).toHaveBeenCalledWith(productoGuardadoDto.id, {
        skipHandleError: true,
      });
      expect(component.producto?.origen).toBe('interno');

      const el: HTMLElement = fixture.nativeElement;
      const origenBadge = el.querySelector('[data-testid="origen-badge"]');
      expect(origenBadge?.textContent).toContain('::ProductDetail:Origin:Internal');
      expect(origenBadge?.querySelector('.fa-hdd')).toBeTruthy();
      expect(el.querySelector('[data-testid="origen-tooltip"]')?.textContent).toContain(
        '::ProductDetail:Origin:InternalHint'
      );
      expect(el.querySelector('[data-testid="btn-actualizar-producto"]')).toBeTruthy();
      expect(el.querySelector('[data-testid="btn-guardar-producto"]')).toBeFalsy();
    });

    it('debe reutilizar productoExterno desde history.state cuando ya incluye advertencia', () => {
      window.history.replaceState(
        {
          productoExterno: {
            ...productoExternoCompleto,
            advertencia: {
              estado: EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas,
              mostrarAlertas: true,
              debeMostrarAlerta: false,
              datosIncompletos: false,
              preferenciasConfiguradas: true,
              coincidencias: [],
            },
          },
        },
        ''
      );
      fixture.detectChanges();

      expect(mockProductoService.searchByBarcode).not.toHaveBeenCalled();
      expect(component.producto?.origen).toBe('proveedor');
      expect(component.producto?.codigoBarras).toBe('7790895000997');
      expect(component.producto?.compatibilidad?.estado).toBe('SinCoincidenciasDetectadas');
    });

    it('debe consultar searchByBarcode cuando history.state llega sin advertencia (ej. desde búsqueda por texto)', () => {
      window.history.replaceState({ productoExterno: productoExternoCompleto }, '');
      fixture.detectChanges();

      expect(mockProductoService.searchByBarcode).toHaveBeenCalledWith(
        { codigoBarras: '7790895000997' },
        { skipHandleError: true }
      );
    });

    it('debe resolver el nombre e ingredientes del producto según el idioma activo (es/en)', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoCompleto,
          ingredientesEn: 'Carbonated water, sugar, caramel color',
        })
      );
      mockLocalizationService.currentLang = 'en';
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="producto-nombre"]')?.textContent).toContain(
        'Cola Soda'
      );
      expect(el.querySelector('[data-testid="producto-ingredientes"]')?.textContent).toContain(
        'Carbonated water, sugar, caramel color'
      );
    });
  });

  // =========================================================================
  // 2. DATOS FALTANTES (NULL SIN INVENTAR)
  // =========================================================================
  describe('Datos faltantes', () => {
    it('debe mostrar etiquetas explícitas de no informado por el proveedor cuando los campos son null', () => {
      mockProductoService.searchByBarcode.mockReturnValue(of(productoExternoConFaltantes));
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="sin-imagen"]')).toBeTruthy();
      expect(el.querySelector('[data-testid="producto-nutriscore-valor"]')?.textContent?.trim()).toBe('?');
      expect(el.querySelector('[data-testid="producto-nova-valor"]')?.textContent?.trim()).toBe('?');

      const faltantes = el.querySelectorAll('[data-testid="dato-faltante"]');
      // marca, cantidad, categorias, ingredientes, alergenos = 5 campos de texto null (nutriScore y nova muestran '?')
      expect(faltantes.length).toBe(5);
      faltantes.forEach(nodo => {
        expect(nodo.textContent).toContain('::ProductDetail:NoReportedByProvider');
      });
    });

    it('debe mostrar etiqueta NotRecorded cuando faltan datos en un producto guardado internamente', () => {
      mockProductoService.get.mockReturnValue(
        of({
          id: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb',
          codigoBarras: '0000111122223',
          nombreEs: 'Producto Guardado Incompleto',
          nombreEn: null,
          marca: null,
          cantidad: null,
          imagenUrl: null,
          categorias: null,
          ingredientes: null,
          alergenos: null,
          nutriScore: null,
          nova: null,
        } as ProductoDto)
      );
      paramMap$.next(convertToParamMap({ id: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb' }));
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="producto-nutriscore-valor"]')?.textContent?.trim()).toBe('?');
      expect(el.querySelector('[data-testid="producto-nova-valor"]')?.textContent?.trim()).toBe('?');
      const faltantes = el.querySelectorAll('[data-testid="dato-faltante"]');
      expect(faltantes.length).toBe(5);
      faltantes.forEach(nodo => {
        expect(nodo.textContent).toContain('::ProductDetail:NotRecorded');
      });
    });
  });

  // =========================================================================
  // 3. ERROR DE CARGA Y REINTENTO
  // =========================================================================
  describe('Error de carga', () => {
    it('debe mostrar error controlado y permitir reintentar', () => {
      mockProductoService.searchByBarcode.mockReturnValueOnce(
        throwError(() => ({ error: { error: { message: 'Proveedor no disponible' } } }))
      );
      fixture.detectChanges();

      expect(component.errorMensaje).toBe('Proveedor no disponible');
      expect(component.producto).toBeNull();

      mockProductoService.searchByBarcode.mockReturnValueOnce(of(productoExternoCompleto));
      component.reintentarCarga();

      expect(component.errorMensaje).toBeNull();
      expect(component.producto?.codigoBarras).toBe('7790895000997');
    });
  });

  // =========================================================================
  // 4. GUARDAR PRODUCTO (IDEMPOTENTE Y ERROR AL GUARDAR)
  // =========================================================================
  describe('Guardar producto', () => {
    it('debe guardar producto externo y transicionar el origen a interno sin duplicar', () => {
      fixture.detectChanges();

      component.onGuardarProducto();

      expect(mockProductoService.saveFromExternal).toHaveBeenCalledWith(
        { codigoBarras: '7790895000997' },
        { skipHandleError: true }
      );
      expect(component.producto?.origen).toBe('interno');
      expect(component.producto?.productoId).toBe(productoGuardadoDto.id);
      expect(mockToasterService.success).toHaveBeenCalledWith(
        '::ProductDetail:SaveSuccessMessage'
      );

      // Una segunda invocación cuando ya está guardado no vuelve a llamar al proxy
      mockProductoService.saveFromExternal.mockClear();
      component.onGuardarProducto();
      expect(mockProductoService.saveFromExternal).not.toHaveBeenCalled();
    });

    it('debe manejar error al guardar producto mostrando toaster y manteniendo el estado proveedor', () => {
      fixture.detectChanges();
      mockProductoService.saveFromExternal.mockReturnValue(
        throwError(() => new Error('Error de red'))
      );

      component.onGuardarProducto();

      expect(component.guardandoProducto).toBe(false);
      expect(component.producto?.origen).toBe('proveedor');
      expect(mockToasterService.error).toHaveBeenCalled();
    });
  });

  // =========================================================================
  // 5. AGREGAR A MI DESPENSA (1 UNIDAD, LOTE COMÚN, LOTE INDIVIDUAL Y ERRORES)
  // =========================================================================
  describe('Agregar a Mi Despensa', () => {
    it('debe guardar primero el producto si es externo y luego crear el ítem en despensa', () => {
      fixture.detectChanges();
      component.formularioDespensa.patchValue({
        cantidadUnidades: 1,
        fechaVencimientoComun: '2027-06-15',
      });

      component.onAgregarADespensa();

      expect(mockProductoService.saveFromExternal).toHaveBeenCalledTimes(1);
      expect(mockDespensaService.create).toHaveBeenCalledWith(
        { productoId: productoGuardadoDto.id, fechaVencimiento: '2027-06-15' },
        { skipHandleError: true }
      );
      expect(mockToasterService.success).toHaveBeenCalledWith(
        '::ProductDetail:AddToPantrySuccessOne'
      );
    });

    it('debe agregar un lote de 3 unidades con la misma fecha de vencimiento común', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      component.formularioDespensa.patchValue({
        cantidadUnidades: 3,
        usarFechasIndividuales: false,
        fechaVencimientoComun: '2027-08-01',
      });

      component.onAgregarADespensa();

      expect(mockDespensaService.create).toHaveBeenCalledTimes(3);
      expect(mockDespensaService.create).toHaveBeenNthCalledWith(
        1,
        { productoId: productoGuardadoDto.id, fechaVencimiento: '2027-08-01' },
        { skipHandleError: true }
      );
      expect(mockDespensaService.create).toHaveBeenNthCalledWith(
        3,
        { productoId: productoGuardadoDto.id, fechaVencimiento: '2027-08-01' },
        { skipHandleError: true }
      );
      expect(mockToasterService.success).toHaveBeenCalledWith(
        '::ProductDetail:AddToPantrySuccessMore:3'
      );
    });

    it('debe permitir definir fechas de vencimiento individuales por unidad en un lote', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      component.formularioDespensa.patchValue({
        cantidadUnidades: 2,
        usarFechasIndividuales: true,
      });
      component.fechasIndividualesArray.at(0).setValue('2027-05-01');
      component.fechasIndividualesArray.at(1).setValue('2027-09-20');

      component.onAgregarADespensa();

      expect(mockDespensaService.create).toHaveBeenCalledTimes(2);
      expect(mockDespensaService.create).toHaveBeenNthCalledWith(
        1,
        { productoId: productoGuardadoDto.id, fechaVencimiento: '2027-05-01' },
        { skipHandleError: true }
      );
      expect(mockDespensaService.create).toHaveBeenNthCalledWith(
        2,
        { productoId: productoGuardadoDto.id, fechaVencimiento: '2027-09-20' },
        { skipHandleError: true }
      );
    });

    it('debe conservar lo ingresado en el formulario si falla al guardar en despensa', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      mockDespensaService.create.mockReturnValue(throwError(() => new Error('Fallo backend')));
      component.formularioDespensa.patchValue({
        cantidadUnidades: 2,
        usarFechasIndividuales: true,
      });
      component.fechasIndividualesArray.at(0).setValue('2027-05-01');
      component.fechasIndividualesArray.at(1).setValue('2027-09-20');

      component.onAgregarADespensa();

      expect(component.agregandoDespensa).toBe(false);
      expect(mockToasterService.error).toHaveBeenCalled();
      expect(component.formularioDespensa.get('cantidadUnidades')?.value).toBe(2);
      expect(component.formularioDespensa.get('usarFechasIndividuales')?.value).toBe(true);
      expect(component.fechasIndividualesArray.at(0).value).toBe('2027-05-01');
      expect(component.fechasIndividualesArray.at(1).value).toBe('2027-09-20');
    });

    it('debe conservar solo las unidades pendientes si falla a mitad de un lote (1 creada)', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      mockDespensaService.create
        .mockReturnValueOnce(of({ id: 'item-1' }))
        .mockReturnValueOnce(throwError(() => new Error('Timeout')));

      component.formularioDespensa.patchValue({
        cantidadUnidades: 3,
        usarFechasIndividuales: true,
      });
      component.fechasIndividualesArray.at(0).setValue('2027-01-10');
      component.fechasIndividualesArray.at(1).setValue('2027-02-20');
      component.fechasIndividualesArray.at(2).setValue('2027-03-30');

      component.onAgregarADespensa();

      expect(mockToasterService.warn).toHaveBeenCalledWith(
        '::ProductDetail:AddToPantryPartialErrorOne:2'
      );
      expect(component.formularioDespensa.get('cantidadUnidades')?.value).toBe(2);
      expect(component.fechasIndividualesArray.length).toBe(2);
      expect(component.fechasIndividualesArray.at(0).value).toBe('2027-02-20');
      expect(component.fechasIndividualesArray.at(1).value).toBe('2027-03-30');
    });

    it('debe usar el mensaje plural si falló luego de agregar más de 1 unidad en un lote', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      mockDespensaService.create
        .mockReturnValueOnce(of({ id: 'item-1' }))
        .mockReturnValueOnce(of({ id: 'item-2' }))
        .mockReturnValueOnce(throwError(() => new Error('Timeout')));

      component.formularioDespensa.patchValue({
        cantidadUnidades: 3,
        usarFechasIndividuales: false,
        fechaVencimientoComun: '2027-05-10',
      });

      component.onAgregarADespensa();

      expect(mockToasterService.warn).toHaveBeenCalledWith(
        '::ProductDetail:AddToPantryPartialErrorMore:2,1'
      );
      expect(component.formularioDespensa.get('cantidadUnidades')?.value).toBe(1);
      expect(component.formularioDespensa.get('fechaVencimientoComun')?.value).toBe('2027-05-10');
    });

    it('no debe llamar al proxy si la cantidad o una fecha es inválida', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      component.formularioDespensa.patchValue({
        cantidadUnidades: 0,
        fechaVencimientoComun: '2027-02-30',
      });

      component.onAgregarADespensa();

      expect(component.formularioDespensa.invalid).toBe(true);
      expect(mockDespensaService.create).not.toHaveBeenCalled();
    });
  });

  // =========================================================================
  // 6. CARGA DE IMAGEN DEL PRODUCTO
  // =========================================================================
  describe('Carga de imagen del producto', () => {
    it('debe mostrar spinner mientras carga la imagen, ocultarlo al cargar y no re-activarlo al guardar con la misma URL', () => {
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      const img = el.querySelector('img.producto-imagen') as HTMLImageElement | null;
      expect(img).toBeTruthy();
      expect(el.querySelector('[data-testid="imagen-cargando"]')).toBeTruthy();

      img?.dispatchEvent(new Event('load'));
      fixture.detectChanges();
      expect(el.querySelector('[data-testid="imagen-cargando"]')).toBeFalsy();

      // Al guardar el producto con la misma imagenUrl, el spinner no debe quedar colgado
      component.onGuardarProducto();
      fixture.detectChanges();
      expect(el.querySelector('[data-testid="imagen-cargando"]')).toBeFalsy();
      expect(el.querySelector('img.producto-imagen')).toBeTruthy();
    });

    it('debe ocultar el spinner y mostrar el placeholder si falla la carga de la imagen', () => {
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      const img = el.querySelector('img.producto-imagen') as HTMLImageElement | null;
      expect(el.querySelector('[data-testid="imagen-cargando"]')).toBeTruthy();

      img?.dispatchEvent(new Event('error'));
      fixture.detectChanges();

      expect(el.querySelector('[data-testid="imagen-cargando"]')).toBeFalsy();
      expect(el.querySelector('[data-testid="sin-imagen"]')).toBeTruthy();
    });
  });

  // =========================================================================
  // 7. BANNER DE COMPATIBILIDAD ALIMENTARIA (#36)
  // =========================================================================
  describe('Banner de compatibilidad alimentaria (#36)', () => {
    it('debe agrupar coincidencias repetidas en chips compactos y desplegar el detalle completo al hacer clic', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoCompleto,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
            mostrarAlertas: true,
            debeMostrarAlerta: true,
            datosIncompletos: true,
            preferenciasConfiguradas: true,
            coincidencias: [
              {
                tipoVigilado: TipoDatoAlimentario.Alergeno,
                terminoVigilado: 'Maní',
                origenProducto: TipoDatoAlimentario.Ingrediente,
                terminoProducto: 'MANÍ TOSTADO',
              },
              {
                tipoVigilado: TipoDatoAlimentario.Alergeno,
                terminoVigilado: 'maní',
                origenProducto: TipoDatoAlimentario.Alergeno,
                terminoProducto: 'peanuts',
              },
              {
                tipoVigilado: TipoDatoAlimentario.Ingrediente,
                terminoVigilado: 'Azúcar',
                origenProducto: TipoDatoAlimentario.Ingrediente,
                terminoProducto: 'azúcar',
              },
            ],
          },
        })
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      const banner = el.querySelector('[data-testid="banner-compatibilidad"]');
      expect(banner).toBeTruthy();
      expect(banner?.textContent).toContain('::ProductDetail:Compatibility:WarningsTitle');

      // Debe agrupar las 2 detecciones de "Maní" en 1 solo chip (+ 1 chip para "Azúcar"), mostrando solo el nombre
      const chips = el.querySelectorAll('[data-testid="chip-coincidencia"]');
      expect(chips.length).toBe(2);
      expect(chips[0].textContent?.trim()).toBe('Maní');
      expect(chips[0].classList.contains('bg-warning-subtle')).toBe(true);
      expect(chips[1].textContent?.trim()).toBe('Azúcar');
      expect(chips[1].classList.contains('bg-secondary-subtle')).toBe(true);

      // El detalle empieza colapsado para mantener el banner compacto
      expect(el.querySelector('[data-testid="lista-coincidencias"]')).toBeFalsy();
      expect(el.querySelector('[data-testid="nota-datos-incompletos"]')?.textContent).toContain(
        '::ProductDetail:Compatibility:IncompleteDataNote'
      );
      expect(el.querySelector('[data-testid="aviso-no-medico"]')?.textContent).toContain(
        '::MedicalDisclaimer'
      );

      // Al hacer clic en cualquier parte del banner, despliega las detecciones agrupadas
      (banner as HTMLElement).click();
      fixture.detectChanges();

      const lista = el.querySelector('[data-testid="lista-coincidencias"]')?.textContent ?? '';
      expect(lista).toContain('::ProductDetail:Compatibility:TypeAllergen');
      expect(lista).toContain('::ProductDetail:Compatibility:DetectedInIngredients:MANÍ TOSTADO');
      expect(lista).toContain('::ProductDetail:Compatibility:DetectedInAllergens:peanuts');
      expect(lista).toContain('::ProductDetail:Compatibility:TypeIngredient');
      expect(lista).toContain('::ProductDetail:Compatibility:DetectedInIngredients:azúcar');

      // Al hacer clic en el botón "Ocultar detalle", colapsa sin doble disparo
      const toggleBtn = el.querySelector(
        '[data-testid="btn-toggle-detalle-compatibilidad"]'
      ) as HTMLButtonElement | null;
      expect(toggleBtn).toBeTruthy();
      toggleBtn?.click();
      fixture.detectChanges();
      expect(el.querySelector('[data-testid="lista-coincidencias"]')).toBeFalsy();
    });

    it('no debe mostrar nota de datos incompletos cuando hay advertencias y los datos están completos', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoCompleto,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
            mostrarAlertas: true,
            debeMostrarAlerta: true,
            datosIncompletos: false,
            preferenciasConfiguradas: true,
            coincidencias: [
              {
                tipoVigilado: TipoDatoAlimentario.Alergeno,
                terminoVigilado: 'Sulfitos',
                origenProducto: TipoDatoAlimentario.Alergeno,
                terminoProducto: 'Sulfitos',
              },
            ],
          },
        })
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelectorAll('[data-testid="chip-coincidencia"]').length).toBe(1);
      expect(el.querySelector('[data-testid="nota-datos-incompletos"]')).toBeFalsy();
      expect(el.querySelector('[data-testid="aviso-no-medico"]')?.textContent).toContain(
        '::MedicalDisclaimer'
      );
    });

    it('debe mostrar estado No verificable por falta de datos junto al aviso no médico', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoConFaltantes,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.NoVerificable,
            mostrarAlertas: true,
            debeMostrarAlerta: false,
            datosIncompletos: true,
            preferenciasConfiguradas: true,
            coincidencias: [],
          },
        })
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      const banner = el.querySelector('[data-testid="banner-compatibilidad"]');
      expect(banner).toBeTruthy();
      expect(el.querySelector('[data-testid="estado-no-verificable"]')?.textContent).toContain(
        '::ProductDetail:Compatibility:UnverifiableTitle'
      );
      expect(banner?.textContent).toContain('::ProductDetail:Compatibility:UnverifiableDescription');
      expect(el.querySelector('[data-testid="estado-sin-coincidencias"]')).toBeFalsy();
      expect(el.querySelector('[data-testid="aviso-no-medico"]')?.textContent).toContain(
        '::MedicalDisclaimer'
      );
    });

    it('debe mostrar Sin coincidencias detectadas cuando hay preferencias configuradas y datos completos', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoCompleto,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas,
            mostrarAlertas: true,
            debeMostrarAlerta: false,
            datosIncompletos: false,
            preferenciasConfiguradas: true,
            coincidencias: [],
          },
        })
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="estado-sin-coincidencias"]')?.textContent).toContain(
        '::ProductDetail:Compatibility:NoMatchesTitle'
      );
      expect(el.querySelector('[data-testid="aviso-no-medico"]')?.textContent).toContain(
        '::MedicalDisclaimer'
      );
    });

    it('debe mostrar aviso neutro con enlace a preferencias cuando preferenciasConfiguradas es false', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoCompleto,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas,
            mostrarAlertas: true,
            debeMostrarAlerta: false,
            datosIncompletos: false,
            preferenciasConfiguradas: false,
            coincidencias: [],
          },
        })
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="estado-sin-preferencias"]')?.textContent).toContain(
        '::ProductDetail:Compatibility:NoPreferencesTitle'
      );
      expect(el.querySelector('[data-testid="link-configurar-preferencias"]')).toBeTruthy();
      expect(el.querySelector('[data-testid="aviso-no-medico"]')?.textContent).toContain(
        '::MedicalDisclaimer'
      );
    });

    it('debe ocultar el banner de compatibilidad cuando mostrarAlertas es false', () => {
      mockProductoService.searchByBarcode.mockReturnValue(
        of({
          ...productoExternoCompleto,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
            mostrarAlertas: false,
            debeMostrarAlerta: false,
            datosIncompletos: false,
            preferenciasConfiguradas: true,
            coincidencias: [],
          },
        })
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="banner-compatibilidad"]')).toBeFalsy();
    });

    it('debe mostrar también el banner de compatibilidad para productos guardados internamente (/products/:id)', () => {
      mockProductoService.get.mockReturnValue(
        of({
          ...productoGuardadoDto,
          advertencia: {
            estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
            mostrarAlertas: true,
            debeMostrarAlerta: true,
            datosIncompletos: false,
            preferenciasConfiguradas: true,
            coincidencias: [
              {
                tipoVigilado: TipoDatoAlimentario.Alergeno,
                terminoVigilado: 'Sulfitos',
                origenProducto: TipoDatoAlimentario.Alergeno,
                terminoProducto: 'Sulfitos',
              },
            ],
          },
        })
      );
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="banner-compatibilidad"]')).toBeTruthy();
      expect(el.querySelector('[data-testid="chips-coincidencias"]')?.textContent).toContain(
        'Sulfitos'
      );
      expect(el.querySelector('[data-testid="aviso-no-medico"]')?.textContent).toContain(
        '::MedicalDisclaimer'
      );
    });
  });

  // =========================================================================
  // 8. DETECCIÓN DE PRODUCTO GUARDADO Y ACTUALIZACIÓN DESDE OFF (Issue #64)
  // =========================================================================
  describe('Detección de producto guardado y actualización desde Open Food Facts (Issue #64)', () => {
    it('en vista externa cuando el producto NO existe internamente debe mantener Guardar producto sin banners de guardado', () => {
      mockProductoService.findByBarcode.mockReturnValue(of(null));
      fixture.detectChanges();

      expect(mockProductoService.findByBarcode).toHaveBeenCalledWith('7790895000997', {
        skipHandleError: true,
      });
      expect(component.estadoGuardado).toBe('no-existe');

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="banner-guardado-al-dia"]')).toBeFalsy();
      expect(el.querySelector('[data-testid="banner-guardado-desactualizado"]')).toBeFalsy();

      const btnGuardar = el.querySelector('[data-testid="btn-guardar-producto"]') as HTMLButtonElement;
      expect(btnGuardar).toBeTruthy();
      expect(btnGuardar.disabled).toBe(false);
    });

    it('en vista externa cuando ya existe y coincide debe mostrar banner al día con enlace y deshabilitar guardado', () => {
      mockProductoService.findByBarcode.mockReturnValue(of(productoGuardadoDto));
      fixture.detectChanges();

      expect(component.estadoGuardado).toBe('al-dia');

      const el: HTMLElement = fixture.nativeElement;
      const banner = el.querySelector('[data-testid="banner-guardado-al-dia"]');
      expect(banner).toBeTruthy();
      expect(el.querySelector('[data-testid="banner-guardado-desactualizado"]')).toBeFalsy();

      const link = banner?.querySelector(
        '[data-testid="link-ver-producto-guardado"]'
      ) as HTMLAnchorElement;
      expect(link).toBeTruthy();
      expect(link.getAttribute('href')).toContain(`/products/${productoGuardadoDto.id}`);

      const btnGuardar = el.querySelector('[data-testid="btn-guardar-producto"]') as HTMLButtonElement;
      expect(btnGuardar.disabled).toBe(true);
      expect(btnGuardar.textContent).toContain('::ProductDetail:AlreadySaved');
    });

    it('en vista externa cuando ya existe con diferencias debe permitir abrir el modal, cancelar o confirmar redirigiendo a /products/:id', () => {
      const productoDesactualizado: ProductoDto = {
        ...productoGuardadoDto,
        marca: null,
        cantidad: '300 mL',
      };
      const productoActualizado: ProductoDto = {
        ...productoGuardadoDto,
        marca: 'Coca-Cola',
        cantidad: '354 mL',
      };

      mockProductoService.findByBarcode.mockReturnValue(of(productoDesactualizado));
      mockProductoService.update.mockReturnValue(of(productoActualizado));
      const router = TestBed.inject(Router);
      const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

      fixture.detectChanges();

      expect(component.estadoGuardado).toBe('desactualizado');
      expect(component.diferenciasModal.map(d => d.clave)).toEqual(['marca', 'cantidad']);

      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('[data-testid="banner-guardado-desactualizado"]')).toBeTruthy();

      const btnRevisar = el.querySelector(
        '[data-testid="btn-revisar-actualizacion"]'
      ) as HTMLButtonElement;
      expect(btnRevisar).toBeTruthy();
      expect(btnRevisar.disabled).toBe(false);

      // Abrir modal y cancelar -> no llama a update
      btnRevisar.click();
      fixture.detectChanges();
      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeTruthy();

      (el.querySelector('[data-testid="btn-cancelar-actualizacion"]') as HTMLButtonElement).click();
      fixture.detectChanges();
      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeFalsy();
      expect(mockProductoService.update).not.toHaveBeenCalled();

      // Reabrir modal, destildar cantidad y confirmar -> solo aplica marca y redirige a /products/:id
      btnRevisar.click();
      fixture.detectChanges();
      (el.querySelector('[data-testid="checkbox-campo-cantidad"]') as HTMLInputElement).click();
      fixture.detectChanges();
      (
        el.querySelector('[data-testid="btn-confirmar-actualizacion"]') as HTMLButtonElement
      ).click();
      fixture.detectChanges();

      expect(mockProductoService.update).toHaveBeenCalledWith(
        productoGuardadoDto.id,
        expect.objectContaining({
          codigoBarras: '7790895000997',
          marca: 'Coca-Cola',
          cantidad: '300 mL',
        }),
        { skipHandleError: true }
      );
      expect(mockToasterService.success).toHaveBeenCalledWith(
        '::ProductDetail:UpdateSuccessMessage'
      );
      expect(navigateSpy).toHaveBeenCalledWith(['/products', productoGuardadoDto.id]);
    });

    it('en vista externa cuando ya existe guardado y se agrega a Mi Despensa debe usar el id existente sin llamar a saveFromExternal', () => {
      mockProductoService.findByBarcode.mockReturnValue(of(productoGuardadoDto));
      fixture.detectChanges();

      component.onAgregarADespensa();

      expect(mockProductoService.saveFromExternal).not.toHaveBeenCalled();
      expect(mockDespensaService.create).toHaveBeenCalledWith(
        { productoId: productoGuardadoDto.id, fechaVencimiento: null },
        { skipHandleError: true }
      );
    });

    it('en vista externa si falla findByBarcode debe degradar silenciosamente sin romper la vista', () => {
      mockProductoService.findByBarcode.mockReturnValue(throwError(() => new Error('500')));
      fixture.detectChanges();

      expect(component.estadoGuardado).toBe('no-verificado');
      expect(component.errorMensaje).toBeNull();
      const el: HTMLElement = fixture.nativeElement;
      const btnGuardar = el.querySelector('[data-testid="btn-guardar-producto"]') as HTMLButtonElement;
      expect(btnGuardar.disabled).toBe(false);
    });

    it('en vista interna (/products/:id) NO debe llamar a searchByBarcode al cargar', () => {
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      expect(mockProductoService.get).toHaveBeenCalledWith(productoGuardadoDto.id, {
        skipHandleError: true,
      });
      expect(mockProductoService.searchByBarcode).not.toHaveBeenCalled();
      expect(mockProductoService.findByBarcode).not.toHaveBeenCalled();
    });

    it('en vista interna al buscar actualizaciones sin diferencias debe informar que ya está al día sin abrir el modal', () => {
      mockProductoService.get.mockReturnValue(of(productoGuardadoDto));
      mockProductoService.searchByBarcode.mockReturnValue(of(productoExternoCompleto));
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      (el.querySelector('[data-testid="btn-actualizar-producto"]') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(mockProductoService.searchByBarcode).toHaveBeenCalledWith(
        { codigoBarras: productoGuardadoDto.codigoBarras },
        { skipHandleError: true }
      );
      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeFalsy();
      expect(mockToasterService.info).toHaveBeenCalledWith(
        '::ProductDetail:AlreadyUpToDateMessage'
      );
    });

    it('en vista interna al buscar actualizaciones con diferencias debe abrir modal, actualizar en BD y refrescar ficha y advertencias', () => {
      const guardadoViejo: ProductoDto = {
        ...productoGuardadoDto,
        marca: 'Marca Vieja',
        alergenos: null,
        advertencia: {
          estado: EstadoAdvertenciaAlimentaria.NoVerificable,
          mostrarAlertas: true,
          debeMostrarAlerta: false,
          datosIncompletos: true,
          preferenciasConfiguradas: true,
          coincidencias: [],
        },
      };
      const actualizadoConAdvertencia: ProductoDto = {
        ...productoGuardadoDto,
        marca: 'Coca-Cola',
        alergenos: 'Sulfitos',
        advertencia: {
          estado: EstadoAdvertenciaAlimentaria.ConAdvertencias,
          mostrarAlertas: true,
          debeMostrarAlerta: true,
          datosIncompletos: false,
          preferenciasConfiguradas: true,
          coincidencias: [
            {
              tipoVigilado: TipoDatoAlimentario.Alergeno,
              terminoVigilado: 'Sulfitos',
              origenProducto: TipoDatoAlimentario.Alergeno,
              terminoProducto: 'Sulfitos',
            },
          ],
        },
      };

      mockProductoService.get.mockReturnValue(of(guardadoViejo));
      mockProductoService.searchByBarcode.mockReturnValue(of(productoExternoCompleto));
      mockProductoService.update.mockReturnValue(of(actualizadoConAdvertencia));
      paramMap$.next(convertToParamMap({ id: guardadoViejo.id }));
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      (el.querySelector('[data-testid="btn-actualizar-producto"]') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeTruthy();

      (
        el.querySelector('[data-testid="btn-confirmar-actualizacion"]') as HTMLButtonElement
      ).click();
      fixture.detectChanges();

      expect(mockProductoService.update).toHaveBeenCalledWith(
        guardadoViejo.id,
        expect.objectContaining({
          marca: 'Coca-Cola',
          alergenos: 'Sulfitos',
        }),
        { skipHandleError: true }
      );
      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeFalsy();
      expect(component.producto?.marca).toBe('Coca-Cola');
      expect(component.producto?.compatibilidad?.debeMostrarAlerta).toBe(true);
      expect(mockToasterService.success).toHaveBeenCalledWith(
        '::ProductDetail:UpdateSuccessMessage'
      );
    });

    it('en vista interna si falla la consulta a Open Food Facts debe mostrar error y conservar datos locales', () => {
      mockProductoService.get.mockReturnValue(of(productoGuardadoDto));
      mockProductoService.searchByBarcode.mockReturnValue(
        throwError(() => ({
          error: { error: { message: 'Open Food Facts no disponible.' } },
        }))
      );
      paramMap$.next(convertToParamMap({ id: productoGuardadoDto.id }));
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      (el.querySelector('[data-testid="btn-actualizar-producto"]') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(component.buscandoActualizaciones).toBe(false);
      expect(component.producto?.marca).toBe('Coca-Cola');
      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeFalsy();
      expect(mockToasterService.error).toHaveBeenCalledWith(
        'Open Food Facts no disponible.',
        '::Pantry:Error:ConnectionTitle'
      );
    });

    it('si falla update al confirmar cambios debe mantener el modal abierto y mostrar toast de error', () => {
      const productoDesactualizado: ProductoDto = {
        ...productoGuardadoDto,
        marca: null,
      };
      mockProductoService.findByBarcode.mockReturnValue(of(productoDesactualizado));
      mockProductoService.update.mockReturnValue(
        throwError(() => ({ error: { error: { message: 'Error de validación en servidor.' } } }))
      );
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      (el.querySelector('[data-testid="btn-revisar-actualizacion"]') as HTMLButtonElement).click();
      fixture.detectChanges();

      (
        el.querySelector('[data-testid="btn-confirmar-actualizacion"]') as HTMLButtonElement
      ).click();
      fixture.detectChanges();

      expect(component.actualizandoProducto).toBe(false);
      expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeTruthy();
      expect(mockToasterService.error).toHaveBeenCalledWith(
        'Error de validación en servidor.',
        '::Pantry:Error:ConnectionTitle'
      );
    });
  });

  describe('extracción y localización de mensajes de error', () => {
    it('debe traducir por error.code cuando LocalizationService resuelve la clave', () => {
      mockLocalizationService.instant.mockImplementation((key: string) => {
        if (key === '::SmartPantry:CatalogoExternoTimeout') {
          return 'La consulta al catálogo externo excedió el tiempo de espera.';
        }
        return key;
      });
      mockProductoService.searchByBarcode.mockReturnValue(
        throwError(() => ({
          error: {
            error: {
              code: 'SmartPantry:CatalogoExternoTimeout',
              message: 'Mensaje crudo del backend',
            },
          },
        }))
      );

      fixture.detectChanges();

      expect(component.errorMensaje).toBe('La consulta al catálogo externo excedió el tiempo de espera.');
    });

    it('debe interpolar parámetros de data como {CodigoBarras} en la traducción por código', () => {
      mockLocalizationService.instant.mockImplementation((key: string) => {
        if (key === '::SmartPantry:ProductoNoEncontradoCatalogoExterno') {
          return "No se encontró ningún producto con el código de barras '{CodigoBarras}'.";
        }
        return key;
      });
      mockProductoService.searchByBarcode.mockReturnValue(
        throwError(() => ({
          error: {
            error: {
              code: 'SmartPantry:ProductoNoEncontradoCatalogoExterno',
              message: 'Fallback message',
              data: { CodigoBarras: '7790895000997' },
            },
          },
        }))
      );

      fixture.detectChanges();

      expect(component.errorMensaje).toBe(
        "No se encontró ningún producto con el código de barras '7790895000997'."
      );
    });

    it('debe hacer fallback a error.message cuando LocalizationService devuelve el código sin prefijo ::', () => {
      mockLocalizationService.instant.mockImplementation((key: string) =>
        key.startsWith('::') ? key.slice(2) : key
      );
      mockProductoService.searchByBarcode.mockReturnValue(
        throwError(() => ({
          error: {
            error: {
              code: 'Volo.Authorization:010001',
              message: 'No tiene permisos para realizar esta acción.',
            },
          },
        }))
      );

      fixture.detectChanges();

      expect(component.errorMensaje).toBe('No tiene permisos para realizar esta acción.');
    });

    it('debe hacer fallback a error.message si queda algún placeholder sin resolver tras interpolar', () => {
      mockLocalizationService.instant.mockImplementation((key: string) => {
        if (key === '::SmartPantry:ProductoNoEncontradoCatalogoExterno') {
          return "No se encontró ningún producto con el código de barras '{CodigoBarras}'.";
        }
        return key;
      });
      mockProductoService.searchByBarcode.mockReturnValue(
        throwError(() => ({
          error: {
            error: {
              code: 'SmartPantry:ProductoNoEncontradoCatalogoExterno',
              message: 'Mensaje ya interpolado por el backend.',
            },
          },
        }))
      );

      fixture.detectChanges();

      expect(component.errorMensaje).toBe('Mensaje ya interpolado por el backend.');
    });
  });
});
