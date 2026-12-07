import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { LocalizationService } from '@abp/ng.core';
import { Subject, of, throwError } from 'rxjs';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { ProductSearchComponent } from './product-search.component';
import { ProductoService } from '../proxy/productos/producto.service';
import {
  ExternalProductDto,
  ResultadoBusquedaCatalogoExternoDto,
} from '../proxy/productos/models';

describe('ProductSearchComponent', () => {
  let fixture: ComponentFixture<ProductSearchComponent>;
  let component: ProductSearchComponent;
  let productoServiceMock: {
    searchByText: ReturnType<typeof vi.fn>;
    searchByBarcode: ReturnType<typeof vi.fn>;
  };
  let routerMock: {
    navigate: ReturnType<typeof vi.fn>;
  };
  let localizationServiceMock: {
    currentLang: string;
    instant: ReturnType<typeof vi.fn>;
    get: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    productoServiceMock = {
      searchByText: vi.fn(),
      searchByBarcode: vi.fn(),
    };

    routerMock = {
      navigate: vi.fn(),
    };

    localizationServiceMock = {
      currentLang: 'es',
      instant: vi.fn((key: string) => key),
      get: vi.fn((key: string) => of(key)),
    };

    await TestBed.configureTestingModule({
      imports: [ProductSearchComponent],
      providers: [
        { provide: ProductoService, useValue: productoServiceMock },
        { provide: Router, useValue: routerMock },
        { provide: LocalizationService, useValue: localizationServiceMock },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(ProductSearchComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('debería validar entradas vacías, solo espacios y longitud máxima en ambos modos', () => {
    // Modo texto por defecto
    component.onSubmit();
    expect(component.form.controls['text'].invalid).toBe(true);
    expect(productoServiceMock.searchByText).not.toHaveBeenCalled();

    component.form.patchValue({ text: '   ' });
    component.onSubmit();
    expect(component.form.controls['text'].errors?.['soloEspacios']).toBe(true);
    expect(productoServiceMock.searchByText).not.toHaveBeenCalled();

    component.form.patchValue({ text: 'a'.repeat(201) });
    component.onSubmit();
    expect(component.form.controls['text'].errors?.['maxlength']).toBeTruthy();

    // Cambio a modo código de barras
    component.setMode('barcode');
    component.form.patchValue({ barcode: 'abc' });
    component.onSubmit();
    expect(component.form.controls['barcode'].errors?.['pattern']).toBeTruthy();
    expect(productoServiceMock.searchByBarcode).not.toHaveBeenCalled();
  });

  it('debería mostrar estado de carga mientras la búsqueda está en curso', () => {
    const response$ = new Subject<ResultadoBusquedaCatalogoExternoDto>();
    productoServiceMock.searchByText.mockReturnValue(response$.asObservable());

    component.form.patchValue({ text: 'nutella' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('loading');
    expect(fixture.nativeElement.querySelector('[data-testid="state-loading"]')).not.toBeNull();

    response$.next({
      items: [],
      totalResultados: 0,
      pagina: 1,
      tamanioPagina: 12,
      totalPaginas: 0,
    });
    response$.complete();
    fixture.detectChanges();

    expect(component.state).toBe('empty');
  });

  it('debería renderizar resultados paginados, cambiar de página y navegar al detalle', () => {
    const producto1: ExternalProductDto = {
      codigoBarras: '3017620422003',
      nombre: 'Nutella',
      nombreEs: 'Nutella Crema',
      marca: 'Ferrero',
      cantidad: '400 g',
      nutriScore: 'E',
      nova: 4,
    };

    productoServiceMock.searchByText
      .mockReturnValueOnce(
        of({
          items: [producto1],
          totalResultados: 24,
          pagina: 1,
          tamanioPagina: 12,
          totalPaginas: 2,
        })
      )
      .mockReturnValueOnce(
        of({
          items: [{ codigoBarras: '7622210449283', nombreEs: 'Oreo', marca: 'Mondelez' }],
          totalResultados: 24,
          pagina: 2,
          tamanioPagina: 12,
          totalPaginas: 2,
        })
      );

    component.form.patchValue({ text: 'galletitas' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('results');
    expect(component.results.length).toBe(1);
    expect(fixture.nativeElement.querySelector('[data-testid="pagination"]')).not.toBeNull();
    expect(
      fixture.nativeElement
        .querySelector('[data-testid="chip-nutriscore"]')
        ?.classList.contains('nutriscore-e')
    ).toBe(true);
    expect(
      fixture.nativeElement
        .querySelector('[data-testid="chip-nova"]')
        ?.classList.contains('nova-4')
    ).toBe(true);

    // Paginar a página 2
    component.goToPage(2);
    fixture.detectChanges();

    expect(productoServiceMock.searchByText).toHaveBeenCalledTimes(2);
    expect(component.paginaActual).toBe(2);
    expect(component.results[0].codigoBarras).toBe('7622210449283');

    // Navegar al detalle
    component.viewProductDetail(component.results[0]);
    expect(routerMock.navigate).toHaveBeenCalledWith(['/products/external', '7622210449283'], {
      state: { productoExterno: component.results[0] },
    });
  });

  it('debería navegar directamente al detalle cuando la búsqueda por código de barras encuentra un producto', () => {
    const producto: ExternalProductDto = {
      codigoBarras: '3017620422003',
      nombreEs: 'Nutella',
      marca: 'Ferrero',
    };

    productoServiceMock.searchByBarcode.mockReturnValue(of(producto));

    component.setMode('barcode');
    component.form.patchValue({ barcode: '3017620422003' });
    component.onSubmit();
    fixture.detectChanges();

    expect(productoServiceMock.searchByBarcode).toHaveBeenCalledWith(
      { codigoBarras: '3017620422003' },
      { skipHandleError: true }
    );
    expect(routerMock.navigate).toHaveBeenCalledWith(['/products/external', '3017620422003'], {
      state: { productoExterno: producto },
    });
  });

  it('debería mostrar estado vacío ("no encontrado") cuando no hay resultados', () => {
    productoServiceMock.searchByText.mockReturnValue(
      of({
        items: [],
        totalResultados: 0,
        pagina: 1,
        tamanioPagina: 12,
        totalPaginas: 0,
      })
    );

    component.form.patchValue({ text: 'producto_inexistente_xyz' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('empty');
    expect(fixture.nativeElement.querySelector('[data-testid="state-empty"]')).not.toBeNull();
  });

  it('debería mostrar error controlado y reintentar la última consulta al pulsar Reintentar', () => {
    productoServiceMock.searchByText
      .mockReturnValueOnce(
        throwError(() => ({
          error: {
            error: {
              code: 'SmartPantry:CatalogoExternoTimeout',
              message: 'Timeout simulado',
            },
          },
        }))
      )
      .mockReturnValueOnce(
        of({
          items: [{ codigoBarras: '3017620422003', nombreEs: 'Nutella' }],
          totalResultados: 1,
          pagina: 1,
          tamanioPagina: 12,
          totalPaginas: 1,
        })
      );

    component.form.patchValue({ text: 'nutella' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('error');
    const retryBtn: HTMLButtonElement | null = fixture.nativeElement.querySelector(
      '[data-testid="btn-retry"]'
    );
    expect(retryBtn).not.toBeNull();

    retryBtn!.click();
    fixture.detectChanges();

    expect(productoServiceMock.searchByText).toHaveBeenCalledTimes(2);
    expect(component.state).toBe('results');
  });

  it('debería manejar búsqueda por código de barras no encontrado (state === "empty")', () => {
    productoServiceMock.searchByBarcode.mockReturnValue(of(null));

    component.setMode('barcode');
    component.form.patchValue({ barcode: '3017620422003' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('empty');
  });

  it('debería limpiar el formulario y restablecer el estado al pulsar clear()', () => {
    component.form.patchValue({ text: 'nutella' });
    component.state = 'results';
    component.results = [{ codigoBarras: '123' }];

    component.clear();
    fixture.detectChanges();

    expect(component.form.get('text')?.value).toBe('');
    expect(component.state).toBe('idle');
    expect(component.results.length).toBe(0);
  });

  it('debería manejar error genérico sin código del backend', () => {
    productoServiceMock.searchByText.mockReturnValue(
      throwError(() => ({
        error: {
          error: {
            message: 'Error de servidor desconocido',
          },
        },
      }))
    );

    component.form.patchValue({ text: 'test' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('error');
    expect(component.errorMessage).toBe('Error de servidor desconocido');
  });

  it('debería seleccionar el nombre correcto según el idioma (inglés vs español)', () => {
    const prod: ExternalProductDto = {
      nombre: 'Nutella EN',
      nombreEs: 'Nutella ES',
      codigoBarras: '123',
    };

    localizationServiceMock.currentLang = 'en';
    expect(component.getProductName(prod)).toBe('Nutella EN');

    localizationServiceMock.currentLang = 'es';
    expect(component.getProductName(prod)).toBe('Nutella ES');
  });

  it('debería pasar a estado empty cuando el backend devuelve código SmartPantry:ProductoNoEncontradoCatalogoExterno', () => {
    productoServiceMock.searchByBarcode.mockReturnValue(
      throwError(() => ({
        error: {
          error: {
            code: 'SmartPantry:ProductoNoEncontradoCatalogoExterno',
            message: 'Not found',
          },
        },
      }))
    );

    component.setMode('barcode');
    component.form.patchValue({ barcode: '0000000000000' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('empty');
    expect(component.results).toEqual([]);
  });

  it('debería deshabilitar visualmente la tarjeta y no navegar si el producto no tiene código de barras', () => {
    productoServiceMock.searchByText.mockReturnValue(
      of({
        items: [{ nombreEs: 'Producto sin código', codigoBarras: undefined }],
        totalResultados: 1,
        pagina: 1,
        totalPaginas: 1,
      })
    );

    component.form.patchValue({ text: 'producto' });
    component.onSubmit();
    fixture.detectChanges();

    const card: HTMLElement | null = fixture.nativeElement.querySelector('[data-testid="result-card"]');
    const btnDetail: HTMLElement | null = fixture.nativeElement.querySelector('[data-testid="btn-view-detail"]');

    expect(card).not.toBeNull();
    expect(card?.classList.contains('opacity-50')).toBe(true);
    expect(card?.getAttribute('role')).toBeNull();
    expect(btnDetail?.textContent).toContain('::ProductSearch:NoBarcodeAvailable');

    card?.click();
    expect(routerMock.navigate).not.toHaveBeenCalled();
  });

  it('debería hacer fallback a error.message cuando LocalizationService devuelve el código sin prefijo ::', () => {
    localizationServiceMock.instant.mockImplementation((key: string) =>
      key.startsWith('::') ? key.slice(2) : key
    );
    productoServiceMock.searchByText.mockReturnValue(
      throwError(() => ({
        error: {
          error: {
            code: 'Volo.Authorization:010001',
            message: 'Acceso denegado por el servidor.',
          },
        },
      }))
    );

    component.form.patchValue({ text: 'cafe' });
    component.onSubmit();
    fixture.detectChanges();

    expect(component.state).toBe('error');
    expect(component.errorMessage).toBe('Acceso denegado por el servidor.');
  });

  it('debería tratar códigos de barras con solo espacios como ausentes', () => {
    expect(component.hasBarcode({ nombreEs: 'Sin código', codigoBarras: '   ' })).toBe(false);
    expect(component.hasBarcode({ nombreEs: 'Con código', codigoBarras: ' 779123 ' })).toBe(true);
  });

  it('debería mostrar spinner mientras carga la imagen y ocultarlo al cargar o fallar, diferenciando ausencia de imagen', () => {
    productoServiceMock.searchByText.mockReturnValue(
      of({
        items: [
          {
            nombreEs: 'Con imagen válida',
            codigoBarras: '11111111',
            imagenUrl: 'https://example.com/ok.jpg',
          },
          {
            nombreEs: 'Sin imagen',
            codigoBarras: '22222222',
            imagenUrl: undefined,
          },
        ],
        totalResultados: 2,
        pagina: 1,
        totalPaginas: 1,
      })
    );

    component.form.patchValue({ text: 'leche' });
    component.onSubmit();
    fixture.detectChanges();

    const cards = fixture.nativeElement.querySelectorAll('[data-testid="result-card"]');
    expect(cards.length).toBe(2);

    // Card 0: tiene imagenUrl -> spinner visible mientras carga
    expect(cards[0].querySelector('[data-testid="image-loading-spinner"]')).not.toBeNull();
    expect(cards[0].querySelector('[data-testid="image-fallback-icon"]')).toBeNull();

    // Card 1: sin imagenUrl -> ícono de ausencia inmediato sin spinner
    expect(cards[1].querySelector('[data-testid="image-loading-spinner"]')).toBeNull();
    expect(cards[1].querySelector('[data-testid="image-fallback-icon"]')).not.toBeNull();

    // Simular evento load en Card 0
    const img0: HTMLImageElement = cards[0].querySelector('img');
    img0.dispatchEvent(new Event('load'));
    fixture.detectChanges();

    expect(cards[0].querySelector('[data-testid="image-loading-spinner"]')).toBeNull();
    expect(img0.classList.contains('opacity-0')).toBe(false);

    // Simular evento error en una nueva búsqueda
    productoServiceMock.searchByText.mockReturnValue(
      of({
        items: [
          {
            nombreEs: 'Imagen rota',
            codigoBarras: '33333333',
            imagenUrl: 'https://example.com/broken.jpg',
          },
        ],
        totalResultados: 1,
        pagina: 1,
        totalPaginas: 1,
      })
    );

    component.onSubmit();
    fixture.detectChanges();

    const brokenCard = fixture.nativeElement.querySelector('[data-testid="result-card"]');
    const brokenImg: HTMLImageElement = brokenCard.querySelector('img');
    brokenImg.dispatchEvent(new Event('error'));
    fixture.detectChanges();

    expect(brokenCard.querySelector('[data-testid="image-loading-spinner"]')).toBeNull();
    expect(brokenCard.querySelector('[data-testid="image-fallback-icon"]')).not.toBeNull();
  });

  it('debería tratar imagenUrl con solo espacios como ausencia de imagen sin renderizar <img>', () => {
    productoServiceMock.searchByText.mockReturnValue(
      of({
        items: [
          {
            nombreEs: 'Imagen espacios',
            codigoBarras: '44444444',
            imagenUrl: '   ',
          },
        ],
        totalResultados: 1,
        pagina: 1,
        totalPaginas: 1,
      })
    );

    component.form.patchValue({ text: 'agua' });
    component.onSubmit();
    fixture.detectChanges();

    const card = fixture.nativeElement.querySelector('[data-testid="result-card"]');
    expect(card.querySelector('img')).toBeNull();
    expect(card.querySelector('[data-testid="image-loading-spinner"]')).toBeNull();
    expect(card.querySelector('[data-testid="image-fallback-icon"]')).not.toBeNull();
  });
});
