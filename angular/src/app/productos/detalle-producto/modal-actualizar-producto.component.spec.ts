import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Pipe, PipeTransform, SimpleChange } from '@angular/core';
import { LocalizationPipe } from '@abp/ng.core';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';
import { ModalActualizarProductoComponent } from './modal-actualizar-producto.component';
import { compararProductoConExterno } from './comparador-producto';

@Pipe({
  name: 'abpLocalization',
  standalone: true,
})
class MockLocalizationPipe implements PipeTransform {
  transform(value: string, ...args: unknown[]): string {
    return args.length ? `${value}:${args.join(',')}` : value;
  }
}

describe('ModalActualizarProductoComponent', () => {
  let component: ModalActualizarProductoComponent;
  let fixture: ComponentFixture<ModalActualizarProductoComponent>;

  const productoGuardado: ProductoDto = {
    id: '22222222-2222-2222-2222-222222222222',
    codigoBarras: '7790895000997',
    nombreEs: 'Gaseosa Cola',
    nombreEn: null,
    marca: null,
    cantidad: '354 mL',
    imagenUrl: 'https://old.example/coca.jpg',
    categorias: 'Bebidas',
    ingredientes: 'Agua, azúcar',
    alergenos: 'Sulfitos',
    nutriScore: 'E',
    nova: 4,
  };

  const productoExterno: ExternalProductDto = {
    codigoBarras: '7790895000997',
    nombreEs: null, // eliminado en OFF
    nombre: null,
    marca: 'Coca-Cola', // nuevo en OFF
    cantidad: '500 mL', // modificado en OFF
    imagenUrl: 'https://new.example/coca.jpg', // modificado en OFF (imagen)
    categorias: 'Bebidas',
    ingredientes: null, // eliminado en OFF
    alergenos: 'Sulfitos',
    nutriScore: 'E',
    nova: 4,
  };

  function abrirModal(
    guardado: ProductoDto = productoGuardado,
    externo: ExternalProductDto = productoExterno
  ): void {
    const diferencias = compararProductoConExterno(guardado, externo);
    component.productoGuardado = guardado;
    component.productoExterno = externo;
    component.diferencias = diferencias;
    component.abierto = true;
    component.ngOnChanges({
      abierto: new SimpleChange(false, true, false),
      diferencias: new SimpleChange([], diferencias, false),
    });
    fixture.detectChanges();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ModalActualizarProductoComponent],
    })
      .overrideComponent(ModalActualizarProductoComponent, {
        remove: { imports: [LocalizationPipe] },
        add: { imports: [MockLocalizationPipe] },
      })
      .compileComponents();

    fixture = TestBed.createComponent(ModalActualizarProductoComponent);
    component = fixture.componentInstance;
  });

  it('no debe renderizar el modal cuando abierto es false', () => {
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-testid="modal-actualizar-producto"]')).toBeFalsy();
  });

  it('debe preseleccionar campos nuevos y modificados y dejar destildados los vacíos en OFF', () => {
    abrirModal();

    expect(component.estaSeleccionado('marca')).toBe(true);
    expect(component.estaSeleccionado('cantidad')).toBe(true);
    expect(component.estaSeleccionado('imagenUrl')).toBe(true);
    expect(component.estaSeleccionado('nombreEs')).toBe(false);
    expect(component.estaSeleccionado('ingredientes')).toBe(false);
    expect(component.cantidadSeleccionados).toBe(3);

    const el: HTMLElement = fixture.nativeElement;
    const btnConfirmar = el.querySelector(
      '[data-testid="btn-confirmar-actualizacion"]'
    ) as HTMLButtonElement;
    expect(btnConfirmar.disabled).toBe(false);
  });

  it('debe responder a los botones rápidos Todos, Ninguno y Recomendados', () => {
    abrirModal();
    const el: HTMLElement = fixture.nativeElement;

    (el.querySelector('[data-testid="btn-seleccionar-todos"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(component.cantidadSeleccionados).toBe(5);
    // Con todos seleccionados, nombreEs quedaría vacío y nombreEn ya es null -> advertencia visible
    expect(el.querySelector('[data-testid="alerta-nombre-requerido"]')).toBeTruthy();
    expect(
      (el.querySelector('[data-testid="btn-confirmar-actualizacion"]') as HTMLButtonElement)
        .disabled
    ).toBe(true);

    (el.querySelector('[data-testid="btn-seleccionar-ninguno"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(component.cantidadSeleccionados).toBe(0);
    expect(el.querySelector('[data-testid="hint-sin-seleccion"]')).toBeTruthy();
    expect(
      (el.querySelector('[data-testid="btn-confirmar-actualizacion"]') as HTMLButtonElement)
        .disabled
    ).toBe(true);

    (
      el.querySelector('[data-testid="btn-seleccionar-recomendados"]') as HTMLButtonElement
    ).click();
    fixture.detectChanges();
    expect(component.cantidadSeleccionados).toBe(3);
    expect(el.querySelector('[data-testid="alerta-nombre-requerido"]')).toBeFalsy();
    expect(
      (el.querySelector('[data-testid="btn-confirmar-actualizacion"]') as HTMLButtonElement)
        .disabled
    ).toBe(false);
  });

  it('debe permitir alternar checkboxes individuales y emitir las claves elegidas al confirmar', () => {
    abrirModal();
    const confirmarSpy = vi.spyOn(component.confirmar, 'emit');
    const el: HTMLElement = fixture.nativeElement;

    // Destildar cantidad y tildar ingredientes
    const chkCantidad = el.querySelector(
      '[data-testid="checkbox-campo-cantidad"]'
    ) as HTMLInputElement;
    chkCantidad.click();
    const chkIngredientes = el.querySelector(
      '[data-testid="checkbox-campo-ingredientes"]'
    ) as HTMLInputElement;
    chkIngredientes.click();
    fixture.detectChanges();

    const btnConfirmar = el.querySelector(
      '[data-testid="btn-confirmar-actualizacion"]'
    ) as HTMLButtonElement;
    btnConfirmar.click();

    expect(confirmarSpy).toHaveBeenCalledWith(['marca', 'imagenUrl', 'ingredientes']);
  });

  it('debe emitir cancelar al pulsar Cancelar o Escape, salvo cuando aplicando es true', () => {
    abrirModal();
    const cancelarSpy = vi.spyOn(component.cancelar, 'emit');
    const el: HTMLElement = fixture.nativeElement;

    (el.querySelector('[data-testid="btn-cancelar-actualizacion"]') as HTMLButtonElement).click();
    expect(cancelarSpy).toHaveBeenCalledTimes(1);

    component.onEscapeKey();
    expect(cancelarSpy).toHaveBeenCalledTimes(2);

    component.aplicando = true;
    fixture.detectChanges();
    component.onEscapeKey();
    component.onCancelarClick();
    expect(cancelarSpy).toHaveBeenCalledTimes(2);
  });

  it('debe mostrar miniaturas comparativas para imagenUrl y ocultar la imagen rota ante error', () => {
    abrirModal();
    const el: HTMLElement = fixture.nativeElement;
    const filaImagen = el.querySelector('[data-testid="fila-diferencia-imagenUrl"]') as HTMLElement;
    const imgs = filaImagen.querySelectorAll('img.miniatura-diff');
    expect(imgs.length).toBe(2);

    imgs[0].dispatchEvent(new Event('error'));
    fixture.detectChanges();

    expect(filaImagen.querySelectorAll('img.miniatura-diff').length).toBe(1);
  });
});
