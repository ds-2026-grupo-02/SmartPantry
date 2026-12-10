import {
  Component,
  EventEmitter,
  HostListener,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { LocalizationPipe } from '@abp/ng.core';
import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';
import {
  ClaveCampoProducto,
  DiferenciaCampoProducto,
  TipoDiferenciaCampo,
  resultadoConservaNombreValido,
} from './comparador-producto';

@Component({
  selector: 'app-modal-actualizar-producto',
  standalone: true,
  imports: [CommonModule, LocalizationPipe],
  templateUrl: './modal-actualizar-producto.component.html',
  styleUrls: ['./modal-actualizar-producto.component.scss'],
})
export class ModalActualizarProductoComponent implements OnChanges {
  @Input() abierto = false;
  @Input() diferencias: DiferenciaCampoProducto[] = [];
  @Input() productoGuardado: ProductoDto | null = null;
  @Input() productoExterno: ExternalProductDto | null = null;
  @Input() aplicando = false;

  @Output() cancelar = new EventEmitter<void>();
  @Output() confirmar = new EventEmitter<ClaveCampoProducto[]>();

  seleccionados = new Set<ClaveCampoProducto>();
  imagenesConError = new Set<string>();

  ngOnChanges(changes: SimpleChanges): void {
    const seAbrio = Boolean(changes['abierto']?.currentValue) && !changes['abierto']?.previousValue;
    if (seAbrio || (this.abierto && changes['diferencias'])) {
      this.inicializarSeleccionRecomendada();
      this.imagenesConError.clear();
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.abierto && !this.aplicando) {
      this.cancelar.emit();
    }
  }

  estaSeleccionado(clave: ClaveCampoProducto): boolean {
    return this.seleccionados.has(clave);
  }

  alternarCampo(clave: ClaveCampoProducto): void {
    if (this.aplicando) {
      return;
    }

    const siguiente = new Set(this.seleccionados);
    if (siguiente.has(clave)) {
      siguiente.delete(clave);
    } else {
      siguiente.add(clave);
    }
    this.seleccionados = siguiente;
  }

  seleccionarRecomendados(): void {
    if (this.aplicando) {
      return;
    }
    this.inicializarSeleccionRecomendada();
  }

  seleccionarTodos(): void {
    if (this.aplicando) {
      return;
    }
    this.seleccionados = new Set(this.diferencias.map(d => d.clave));
  }

  seleccionarNinguno(): void {
    if (this.aplicando) {
      return;
    }
    this.seleccionados = new Set<ClaveCampoProducto>();
  }

  get cantidadSeleccionados(): number {
    return this.seleccionados.size;
  }

  get conservaNombreValido(): boolean {
    if (!this.productoGuardado || !this.productoExterno) {
      return true;
    }
    return resultadoConservaNombreValido(
      this.productoGuardado,
      this.productoExterno,
      this.seleccionados
    );
  }

  get puedeConfirmar(): boolean {
    return !this.aplicando && this.cantidadSeleccionados > 0 && this.conservaNombreValido;
  }

  claveBadgeTipo(tipo: TipoDiferenciaCampo): string {
    switch (tipo) {
      case 'nuevo':
        return '::ProductDetail:UpdateModal:BadgeNew';
      case 'eliminado':
        return '::ProductDetail:UpdateModal:BadgeRemoved';
      default:
        return '::ProductDetail:UpdateModal:BadgeChanged';
    }
  }

  claseBadgeTipo(tipo: TipoDiferenciaCampo): string {
    switch (tipo) {
      case 'nuevo':
        return 'bg-success-subtle text-success-emphasis border-success-subtle';
      case 'eliminado':
        return 'bg-warning-subtle text-warning-emphasis border-warning-subtle';
      default:
        return 'bg-info-subtle text-info-emphasis border-info-subtle';
    }
  }

  mostrarMiniatura(valor: string | number | null, claveImagen: string): boolean {
    return typeof valor === 'string' && valor.length > 0 && !this.imagenesConError.has(claveImagen);
  }

  onErrorImagen(claveImagen: string): void {
    this.imagenesConError.add(claveImagen);
  }

  onBackdropClick(evento: MouseEvent): void {
    if (evento.target === evento.currentTarget && !this.aplicando) {
      this.cancelar.emit();
    }
  }

  onCancelarClick(): void {
    if (!this.aplicando) {
      this.cancelar.emit();
    }
  }

  onConfirmarClick(): void {
    if (!this.puedeConfirmar) {
      return;
    }
    const ordenados = this.diferencias
      .map(d => d.clave)
      .filter(clave => this.seleccionados.has(clave));
    this.confirmar.emit(ordenados);
  }

  private inicializarSeleccionRecomendada(): void {
    this.seleccionados = new Set(
      this.diferencias.filter(d => d.seleccionadoPorDefecto).map(d => d.clave)
    );
  }
}
