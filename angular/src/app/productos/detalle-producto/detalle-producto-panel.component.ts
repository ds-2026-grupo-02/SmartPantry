import {
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { LocalizationPipe, LocalizationService } from '@abp/ng.core';
import {
  CANTIDAD_UNIDADES_MAX,
  CANTIDAD_UNIDADES_MIN,
  DetalleProductoViewModel,
  EstadoProductoGuardado,
  ProgresoLoteDespensa,
  resolverIngredientesSegunIdioma,
  resolverNombreSegunIdioma,
} from './detalle-producto.models';

@Component({
  selector: 'app-detalle-producto-panel',
  standalone: true,
  imports: [CommonModule, RouterModule, ReactiveFormsModule, LocalizationPipe],
  templateUrl: './detalle-producto-panel.component.html',
  styleUrls: ['./detalle-producto-panel.component.scss'],
})
export class DetalleProductoPanelComponent implements OnChanges {
  private readonly localizationService = inject(LocalizationService);

  readonly minUnidades = CANTIDAD_UNIDADES_MIN;
  readonly maxUnidades = CANTIDAD_UNIDADES_MAX;

  @Input() producto: DetalleProductoViewModel | null = null;
  @Input() cargando = false;
  @Input() errorMensaje: string | null = null;
  @Input() guardandoProducto = false;
  @Input() agregandoDespensa = false;
  @Input() progresoLote: ProgresoLoteDespensa | null = null;
  @Input() mostrarBotonVolver = true;
  @Input() formularioDespensa!: FormGroup;
  @Input() fechaComunBadInput = false;
  @Input() fechasIndividualesBadInput: boolean[] = [];
  @Input() estadoGuardado: EstadoProductoGuardado = 'no-verificado';
  @Input() productoGuardadoId: string | null = null;
  @Input() cantidadDiferencias = 0;
  @Input() buscandoActualizaciones = false;
  @Input() actualizandoProducto = false;

  @Output() reintentar = new EventEmitter<void>();
  @Output() volver = new EventEmitter<void>();
  @Output() guardarProducto = new EventEmitter<void>();
  @Output() revisarActualizacion = new EventEmitter<void>();
  @Output() buscarActualizaciones = new EventEmitter<void>();
  @Output() enviarLoteDespensa = new EventEmitter<void>();
  @Output() fechaComunInputChange = new EventEmitter<Event>();
  @Output() fechaIndividualInputChange = new EventEmitter<{ indice: number; evento: Event }>();

  imagenCargando = false;
  imagenConError = false;
  detalleCompatibilidadAbierto = false;

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['producto']) {
      const prevUrl = changes['producto'].previousValue?.imagenUrl ?? null;
      const nextUrl = changes['producto'].currentValue?.imagenUrl ?? null;
      if (changes['producto'].firstChange || prevUrl !== nextUrl) {
        this.imagenConError = false;
        this.imagenCargando = Boolean(nextUrl);
      }

      const prevCodigo = changes['producto'].previousValue?.codigoBarras ?? null;
      const nextCodigo = changes['producto'].currentValue?.codigoBarras ?? null;
      const prevId = changes['producto'].previousValue?.productoId ?? null;
      const nextId = changes['producto'].currentValue?.productoId ?? null;
      if (prevCodigo !== nextCodigo || prevId !== nextId) {
        this.detalleCompatibilidadAbierto = false;
      }
    }
  }

  toggleDetalleCompatibilidad(): void {
    this.detalleCompatibilidadAbierto = !this.detalleCompatibilidadAbierto;
  }

  onBannerCompatibilidadClick(): void {
    const compat = this.producto?.compatibilidad;
    if (!compat?.debeMostrarAlerta || compat.coincidenciasAgrupadas.length === 0) {
      return;
    }
    this.toggleDetalleCompatibilidad();
  }

  get nombrePrincipal(): string | null {
    if (!this.producto) {
      return null;
    }
    return resolverNombreSegunIdioma(this.producto, this.localizationService.currentLang);
  }

  get ingredientesTexto(): string | null {
    if (!this.producto) {
      return null;
    }
    return resolverIngredientesSegunIdioma(this.producto, this.localizationService.currentLang);
  }

  get claveDatoFaltante(): string {
    return this.producto?.origen === 'interno'
      ? '::ProductDetail:NotRecorded'
      : '::ProductDetail:NoReportedByProvider';
  }

  get claveDescripcionNutriScore(): string | null {
    if (!this.producto?.nutriScore) {
      return null;
    }
    return `::ProductDetail:NutriScore:${this.producto.nutriScore}`;
  }

  get claveDescripcionNova(): string | null {
    if (this.producto?.nova === null || this.producto?.nova === undefined) {
      return null;
    }
    return `::ProductDetail:Nova:${this.producto.nova}`;
  }

  get mostrarImagen(): boolean {
    return Boolean(this.producto?.imagenUrl) && !this.imagenConError;
  }

  get esProveedor(): boolean {
    return this.producto?.origen === 'proveedor';
  }

  get debeMostrarBannerCompatibilidad(): boolean {
    return Boolean(this.producto?.compatibilidad?.mostrarAlertas);
  }

  get claseBannerCompatibilidad(): string {
    const compat = this.producto?.compatibilidad;
    if (!compat) {
      return 'alert-light border';
    }
    if (compat.debeMostrarAlerta) {
      return 'alert-warning border-warning';
    }
    if (compat.estado === 'NoVerificable') {
      return 'alert-secondary border-secondary';
    }
    if (compat.estado === 'SinCoincidenciasDetectadas' && compat.preferenciasConfiguradas) {
      return 'alert-success border-success';
    }
    return 'alert-light border';
  }

  get puedeGuardarProducto(): boolean {
    return (
      Boolean(this.producto) &&
      this.esProveedor &&
      Boolean(this.producto?.codigoBarras) &&
      this.estadoGuardado !== 'verificando' &&
      this.estadoGuardado !== 'al-dia' &&
      this.estadoGuardado !== 'desactualizado' &&
      !this.guardandoProducto &&
      !this.actualizandoProducto &&
      !this.agregandoDespensa
    );
  }

  get puedeRevisarActualizacion(): boolean {
    return (
      Boolean(this.producto) &&
      this.esProveedor &&
      this.estadoGuardado === 'desactualizado' &&
      Boolean(this.productoGuardadoId) &&
      !this.guardandoProducto &&
      !this.actualizandoProducto &&
      !this.agregandoDespensa
    );
  }

  get puedeBuscarActualizaciones(): boolean {
    return (
      Boolean(this.producto) &&
      !this.esProveedor &&
      Boolean(this.producto?.codigoBarras) &&
      !this.buscandoActualizaciones &&
      !this.actualizandoProducto &&
      !this.agregandoDespensa
    );
  }

  get puedeAgregarADespensa(): boolean {
    if (!this.producto || !this.formularioDespensa) {
      return false;
    }
    const tieneIdentificador = Boolean(this.producto.productoId || this.producto.codigoBarras);
    return (
      tieneIdentificador &&
      !this.guardandoProducto &&
      !this.buscandoActualizaciones &&
      !this.actualizandoProducto &&
      !this.agregandoDespensa &&
      !this.formularioDespensa.invalid &&
      !this.tieneAlgunBadInput
    );
  }

  get usarFechasIndividuales(): boolean {
    return Boolean(this.formularioDespensa?.get('usarFechasIndividuales')?.value);
  }

  get cantidadUnidadesActual(): number {
    const val = Number(this.formularioDespensa?.get('cantidadUnidades')?.value);
    return Number.isInteger(val) && val > 0 ? val : 1;
  }

  get fechasIndividualesControls(): FormControl<string | null>[] {
    const array = this.formularioDespensa?.get('fechasIndividuales') as FormArray<
      FormControl<string | null>
    > | null;
    return array ? array.controls : [];
  }

  get tieneAlgunBadInput(): boolean {
    if (this.usarFechasIndividuales) {
      return this.fechasIndividualesBadInput.some(Boolean);
    }
    return this.fechaComunBadInput;
  }

  get nutriScoreClase(): string {
    switch (this.producto?.nutriScore) {
      case 'A':
        return 'nutriscore-a';
      case 'B':
        return 'nutriscore-b';
      case 'C':
        return 'nutriscore-c';
      case 'D':
        return 'nutriscore-d';
      case 'E':
        return 'nutriscore-e';
      default:
        return 'indicador-sin-datos';
    }
  }

  get novaClase(): string {
    switch (this.producto?.nova) {
      case 1:
        return 'nova-1';
      case 2:
        return 'nova-2';
      case 3:
        return 'nova-3';
      case 4:
        return 'nova-4';
      default:
        return 'indicador-sin-datos';
    }
  }

  onImagenCargada(): void {
    this.imagenCargando = false;
  }

  onImagenError(): void {
    this.imagenCargando = false;
    this.imagenConError = true;
  }

  onSubmitDespensa(): void {
    this.enviarLoteDespensa.emit();
  }
}